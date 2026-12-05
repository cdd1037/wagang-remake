using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class BattleBoard
{
    private sealed record Gauge(BattleActor Unit, CombatReading Reading, int TargetHP);
    private Gauge? gauge;
    private ColorRect gaugePanel = null!;
    private Control gaugeInk = null!;
    private (BattleActor Unit,int Slot,int Level)? equipmentReport;
    internal Func<string,Task>? EquipmentNotice { get; set; }
    internal bool ShowUnitHealthBars { get; set; } = true;
    private Texture2D[] gaugeIcons = [], gaugeFills = [], equipmentIcons = [];

    private BattleSpoils? spoils;
    private float wipe, battleFade;
    private bool showFee, showLoot;
    private int revealedItems;
    private TaskCompletionSource<bool>? rewardWait;

    internal void SetBattleBlackout(bool black)
    {
        battleFade = black ? 1 : 0;
        QueueRedraw();
    }

    internal async Task FadeBattle(bool toBlack)
    {
        try
        {
            for (int frame = 1; frame <= 8; frame++)
            {
                battleFade = toBlack ? frame/8f : 1-frame/8f;
                await Hold(0.05);
            }
        }
        finally { battleFade = 0; }
    }

    private void DrawVictorySummary()
    {
        var field = VisibleField;
        DrawRect(field,Colors.Black);
        string[] lines = (session!.VictoryText ?? "").Split('\n',StringSplitOptions.RemoveEmptyEntries);
        var pos = field.GetCenter()+new Vector2(0,-16*lines.Length);
        if (session.Story.Scene > 0)
        {
            DrawCaption(session.Story.ScriptNumber == 2 ? "盟定贾家楼" : "战后剧情",pos,32,Colors.Gold);
            pos.Y += 36;
            DrawCaption($"战后剧情　{session.Story.Scene} / {session.Story.SceneCount}",pos,19,Colors.White);
            return;
        }
        DrawCaption($"{session.BattleLabel}　胜利",pos,32,Colors.Gold);
        foreach (var line in lines)
        {
            pos.Y += 32;
            DrawCaption(line,pos,20,Colors.White);
        }
    }

    private void BindGaugeArt(byte[] atlas, byte[] palette)
    {
        gaugeIcons = [AtlasTile(atlas,palette,0x180,24), AtlasTile(atlas,palette,0x3c0,24),
            AtlasTile(atlas,palette,0x600,24)];
        gaugeFills = [AtlasTile(atlas,palette,0x80,8), AtlasTile(atlas,palette,0x40,8),
            AtlasTile(atlas,palette,0x140,8)];
        equipmentIcons = [AtlasTile(atlas,palette,0x1a9c0,16), AtlasTile(atlas,palette,0x1aac0,16)];
    }

    private void BindGaugePanel()
    {
        if (gaugePanel == null)
        {
            gaugePanel = new ColorRect { Name = "BattleChangeGauge", MouseFilter = MouseFilterEnum.Ignore,
                Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Game/Battle/FieldPanel.gdshader") } };
            gaugeInk = new Control { MouseFilter = MouseFilterEnum.Ignore };
            AddChild(gaugePanel);
            gaugePanel.AddChild(gaugeInk);
            gaugeInk.Draw += () =>
            {
                if (gauge is not {} box) return;
                Chrome.DrawFieldBorder(gaugeInk,gaugePanel.Size);
                DrawGauge(box);
            };
        }
        ((ShaderMaterial)gaugePanel.Material).SetShaderParameter("palette_lookup",PaletteLookup);
        gaugePanel.Hide();
    }

    internal Texture2D ResourceIcon(int row) => gaugeIcons[row];

    private void DrawUnitHealthBar(BattleActor unit,Vector2 cellOrigin)
    {
        if (!ShowUnitHealthBars || unit.Presence != UnitPresence.OnMap || storyGraphics != null) return;

        var panel = gauge?.Unit == unit ? gauge : null;
        var (hp,maxHp) = panel != null ? (panel.TargetHP,panel.Reading.MaxHP) :
            strikeReadings.TryGetValue(unit,out var reading) ? (reading.HP,reading.MaxHP) : (unit.HP,unit.MaxHP);
        if (maxHp <= 0 || hp >= maxHp) return;

        const int width = 40, height = 4;
        const int innerWidth = width-2, innerHeight = height-2;
        int FillWidth(int health) => health > 0
            ? Math.Max(1,Mathf.RoundToInt(innerWidth*Math.Clamp(health/(float)maxHp,0,1))) : 0;
        int fill = FillWidth(hp);
        var origin = cellOrigin + new Vector2((Tile-width)/2,Tile-height-1);
        var inside = origin + Vector2.One;
        var faction = unit.Data.Side switch
        {
            0 => Color.Color8(248,44,29),
            1 => Color.Color8(250,170,90),
            _ => Color.Color8(88,253,253)
        };
        DrawRect(new Rect2(origin,new Vector2(width,height)),faction.Lerp(Color.Color8(208,208,208),0.8f));
        DrawRect(new Rect2(inside,new Vector2(innerWidth,innerHeight)),Color.Color8(30,30,30));
        if (!SkipPresentation && panel != null && panel.Reading.HP > hp)
        {
            int trail = FillWidth(panel.Reading.HP);
            if (trail > fill)
                DrawRect(new Rect2(inside+new Vector2(fill,0),new Vector2(trail-fill,innerHeight)),faction.Lerp(Colors.White,0.5f));
        }
        if (fill > 0) DrawRect(new Rect2(inside,new Vector2(fill,innerHeight)),faction);
    }

    // 0x44FC4B places the report in whole cells and keeps the acting unit visible.
    internal Rect2 UnitPanelBounds(BattleActor unit,BattleActor? source,int rows)
    {
        var view = VisibleField;
        int col = PresentedPosition(unit).X - (int)view.Position.X/Tile;
        int row = PresentedPosition(unit).Y - (int)view.Position.Y/Tile;
        int columns = (int)view.Size.X/Tile;
        bool left = col < columns/2, top = row < (int)view.Size.Y/(2*Tile);
        var pos = Pixel(PresentedPosition(unit)) + new Vector2(left ? Tile : -4*Tile,top ? 0 : (1-rows)*Tile);
        var size = new Vector2(4*Tile,rows*Tile);
        if (source != null && source != unit)
        {
            var actor = Pixel(PresentedPosition(source));
            bool CoversSource() => new Rect2(pos,size).HasPoint(actor);
            if (CoversSource() && (left ? col >= 4 : columns-col > 4))
                pos.X += (left ? -5 : 5)*Tile;
            while (CoversSource())
            {
                pos.Y += top ? Tile : -Tile;
                if (top ? pos.Y + size.Y >= (columns + (int)view.Position.Y/Tile)*Tile
                        : pos.Y <= (int)view.Position.Y/Tile*Tile) break;
            }
        }
        return new(pos.Clamp(view.Position,(view.End-size).Max(view.Position)),size);
    }

    internal async Task ShowGrowth(IReadOnlyList<GrowthChange> changes,BattleActor other)
    {
        foreach (var change in changes)
            await ShowGrowth(change,other,change.Before);
    }

    private async Task ShowGrowth(GrowthChange change,BattleActor other,CombatReading start)
    {
        var unit = session!.Actor(change.Person);
        var before = change.Before;
        var after = change.After;
        // The level-up restores some HP/MP after the panel closes.
        var resources = after.Level == before.Level ? after : before;
        int exp = before.Level == after.Level ? after.Experience-before.Experience : 100-before.Experience;
        await ShowGauge(unit,other,start,resources.HP,resources.MP,exp,change.WeaponGain,change.ArmorGain,true);
        if (strikeReadings.ContainsKey(unit)) strikeReadings[unit] = after;
        await ShowGrowthReports(unit,before,after);
    }

    internal async Task ShowGrowthReports(BattleActor unit,CombatReading before,CombatReading after)
    {
        await ShowLevelUps(unit,before.Level,after.Level);
        for (int level = before.WeaponLevel+1; level <= after.WeaponLevel; level++)
            await ShowEquipmentLevelUp(unit,0,level);
        for (int level = before.ArmorLevel+1; level <= after.ArmorLevel; level++)
            await ShowEquipmentLevelUp(unit,1,level);
    }

    internal Func<BattleActor,int,Task>? LevelReport { get; set; }

    internal async Task ShowLevelUps(BattleActor unit,int before,int after)
    {
        for (int level = before; level < after; level++)
        {
            await ScriptAction(unit,11,false,false);
            PlaySound(11);
            try { if (LevelReport != null) await LevelReport(unit,level+1); }
            finally { EndPose(unit); }
        }
    }

    private async Task ShowEquipmentLevelUp(BattleActor unit,int slot,int level)
    {
        await ScriptAction(unit,12,false,false);
        if (slot == 0) await ScriptAction(unit,7,false,false);
        else
        {
            await ScriptAction(unit,2,false,true);
            EndPose(unit);
            await Hold(0.1);
            await ScriptAction(unit,2,false,true);
            EndPose(unit);
        }
        await ScriptAction(unit,1,false,false);
        PlaySound(13);
        try
        {
            if (EquipmentNotice != null) await EquipmentNotice(slot == 0 ? "武器等级上升！" : "护具等级上升！");
            equipmentReport = (unit,slot,level);
            await Hold(0.5);
            await WaitRewardPage(4);
        }
        finally { equipmentReport = null; EndPose(unit); QueueRedraw(); }
    }

    private void DrawEquipmentReport(BattleActor unit,int slot,int level)
    {
        int id = unit.Equipment(slot);
        var rect = new Rect2((VisibleField.GetCenter()-new Vector2(120,48)).Floor(),new Vector2(240,96));
        Chrome.DrawTiledPanel(this,rect);
        DrawTexture(effects.Item(id),rect.Position+new Vector2(16,16));
        void Text(int x,int y,string value,int color = 0x1f) =>
            Chrome.DrawBattleText(this,value,rect.Position+new Vector2(x,y),color);
        Text(72,12,$"{session!.ItemName(id)}  Lv {level}");
        Text(72,36,unit.Data.Name,0x3a);
        Text(80+BattleChromeArt.TextWidth(unit.Data.Name),36,"装备中");
        int type = session.ItemType(id);
        Text(48,68,slot == 1 ? "防御" : type is >= 10 and <= 13 ? "精神" : "攻击");
        Text(112,68,$"+{session.EquipmentValue(id,level-1)} ->");
        Text(168,68,$"+{session.EquipmentValue(id,level)}",0x2a);
    }

    private Task ShowGauge(BattleActor unit,BattleActor other,int hp,int mp,int nextHP,int nextMP) =>
        ShowGauge(unit,other,unit.Reading with { HP = hp, MP = mp },nextHP,nextMP,longHold:true);

    internal Task ShowDuelExperience(BattleActor winner,BattleActor other,int points) =>
        ShowGauge(winner,other,winner.Reading,winner.HP,winner.MP,experience:points,longHold:true);

    private async Task ShowGauge(BattleActor unit,BattleActor other,CombatReading before,int hp,int mp,
        int experience = 0,int weapon = 0,int armor = 0,bool longHold = false)
    {
        bool player = unit.Data.Side == 0;
        int GearDelta(int slot,int value,int gain)
        {
            if (!player || unit.Equipment(slot) < 0 || value == 255) return 0;
            int cap = unit.EquipmentNextLevel(slot) == 100 ? 100 : 250;
            return Math.Clamp(gain,0,Math.Max(0,cap-value));
        }
        int exp = player && before.Experience != 255 ? Math.Clamp(experience,0,Math.Max(0,100-before.Experience)) : 0;
        weapon = GearDelta(0,before.WeaponExperience,weapon);
        armor = GearDelta(1,before.ArmorExperience,armor);
        if (before.HP == hp && before.MP == mp && exp == 0 && weapon == 0 && armor == 0) return;

        exposedStrikeUnits.Remove(unit);
        var bounds = UnitPanelBounds(unit,other,player ? 3 : 2);
        gaugePanel.Position = bounds.Position;
        gaugePanel.Size = gaugeInk.Size = bounds.Size;
        var reading = before;
        void DrawFrame()
        {
            gauge = new(unit,reading,hp);
            gaugeInk.QueueRedraw();
        }
        DrawFrame();
        gaugePanel.Show();
        try
        {
            if (before.HP != hp || before.MP != mp || exp != 0)
            {
                for (int k=4; k>=0; k--)
                {
                    await Hold(0.05);
                    reading = reading with { HP = hp-(hp-before.HP)/4*k, MP = mp-(mp-before.MP)/4*k,
                        Experience = before.Experience+exp-exp/4*k };
                    DrawFrame();
                }
                if (player) await Hold(0.1);
            }
            if (weapon != 0 || armor != 0)
                for (int k=3; k>=0; k--)
                {
                    await Hold(0.05);
                    reading = reading with { WeaponExperience = before.WeaponExperience+weapon-weapon/3*k,
                        ArmorExperience = before.ArmorExperience+armor-armor/3*k };
                    DrawFrame();
                }
            await Hold(longHold ? 0.3 : 0.1);
        }
        finally { gauge = null; gaugePanel.Hide(); QueueRedraw(); }
    }

    private void DrawGauge(Gauge box)
    {
        var unit = box.Unit;
        var reading = box.Reading;
        void Text(int x,int y,string value,int? edge = null) =>
            Chrome.DrawBattleText(gaugeInk,value,new(x,y),0x12,edge);

        Text(8,8,unit.Data.Name,BattleChromeArt.FactionColorIndex(unit.Data.Side));
        Text(80,8,$"Lv{reading.Level,2}");
        Text(120,8,effects.Engine.TextAt(effects.Engine.IntAt(0x48bea8+4*unit.Data.ClassId)));
        Bar(0,reading.HP,reading.MaxHP);
        Bar(1,reading.MP,reading.MaxMP);
        if (unit.Data.Side != 0) return;
        Bar(2,reading.Experience,100);
        for (int slot = 0; slot < 2; slot++)
        {
            if (unit.Equipment(slot) < 0) continue;
            gaugeInk.DrawTexture(equipmentIcons[slot],new(24+slot*88,120));
            int exp = slot == 0 ? reading.WeaponExperience : reading.ArmorExperience;
            Text(48+slot*88,120,exp == 255 ? "MAX" : $"{exp,3}");
        }

        void Bar(int row,int value,int max)
        {
            int y = 40+row*24;
            gaugeInk.DrawTexture(gaugeIcons[row],new(16,y));
            var bar = new Rect2(48,y+8,128,8);
            gaugeInk.DrawRect(bar,Chrome.PaletteColor(0x1f));
            bool full = row == 2 && value == 255;
            int percent = full ? 100 : Math.Clamp(value*100/Math.Max(1,max),0,100);
            int fill = percent*128/100;
            if (fill > 0) gaugeInk.DrawTextureRect(gaugeFills[row],new Rect2(bar.Position,new Vector2(fill,8)),true);
            Text(72,y,full ? "    MAX" : $"{value,4} /{max,4}",0x1f);
        }
    }

    internal bool SkipRewardWait(InputEvent input)
    {
        if (rewardWait == null) return false;
        if (input is InputEventMouseButton { Pressed:true, ButtonIndex:MouseButton.Left or MouseButton.Right }
            || input.IsActionPressed("ui_accept") || input.IsActionPressed("ui_cancel"))
        {
            rewardWait.TrySetResult(false);
            return true;
        }
        return false;
    }

    private async Task WaitRewardPage(double seconds = 3)
    {
        rewardWait = new();
        try { await WaitForPresentation(seconds,rewardWait); }
        finally { rewardWait = null; }
    }

    internal async Task ShowSpoils(BattleSpoils award)
    {
        presenting = true;
        spoils = award;
        wipe = 0;
        showFee = showLoot = false;
        revealedItems = 0;
        try
        {
            for (int i = 1; i <= 8; i++)
            {
                wipe = i/8f;
                await Hold(0.05);
            }
            PlayMusic(7); // Script id 7 selects original CD track 9.
            await Hold(1.0);
            showFee = true;
            await Hold(1.0);
            await WaitRewardPage();
            if (award.Items.Length == 0) return;
            showLoot = true;
            for (int i = 0; i < award.Items.Length; i++)
            {
                await Hold(1.0);
                revealedItems++;
            }
            await Hold(1.0);
            await WaitRewardPage();
        }
        finally { spoils = null; ClearPresentation(); }
    }

    private void DrawSpoils(BattleSpoils award)
    {
        var view = VisibleField;
        float width = view.Size.X*wipe/2;
        if (!showLoot)
        {
            var mask = Chrome.Dither(0x1f);
            DrawTextureRect(mask,new(view.Position,new Vector2(width,view.Size.Y)),true);
            DrawTextureRect(mask,new(view.End.X-width,view.Position.Y,width,view.Size.Y),true);
        }
        if (wipe < 1) return;
        var center = view.GetCenter();
        int size = view.Size.X < 720 ? 48 : 64;
        float clientHeight = view.Size.Y+(Camera?.DrawableBounds.Position.Y ?? 0)/Scale.Y;
        float middle = view.End.Y-clientHeight/2;
        if (!showLoot)
        {
            ShowBattleHeading(Chrome.Engine.TextAt(0x48e19c),middle-size/2,size,0x18,0x15);
            if (showFee) ShowBattleHeading(Chrome.Engine.TextAt(0x48e1bc).Replace("%5u",award.Gold.ToString().PadLeft(5)),
                middle+size*2-size/2,size,0xad,0x25,0x43);
            return;
        }
        ShowBattleHeading(Chrome.Engine.TextAt(0x48e184),middle-size*2-size/2,size,0x3a,0x37);
        float top = middle-size+(award.Items.Length < 3 ? 96 : 0);
        for (int i=0;i<revealedItems;i++)
        {
            int id = award.Items[i].Id;
            var rect = new Rect2(center.X-120,top+i*96,240,48);
            Chrome.DrawTiledPanel(this,rect);
            DrawTexture(effects.Item(id),rect.Position+new Vector2(16,8));
            Chrome.DrawSceneText(this,session!.ItemName(id),rect.Position+new Vector2(80,16),Chrome.PaletteColor(0xac));
        }
    }
}
