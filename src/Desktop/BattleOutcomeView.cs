using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using Godot;
using Wagang.Rules;

namespace Wagang.Desktop;

public partial class BattleBoard
{
    private sealed record Gauge(BattleActor Unit, Rect2 Bounds, CombatReading Reading);
    private Gauge? gauge;
    private Texture2D[] gaugeIcons = [], gaugeFills = [], equipmentIcons = [];

    private BattleSpoils? spoils;
    private float wipe, battleFade;
    private bool showFee, showLoot;
    private int revealedItems;
    private TaskCompletionSource? rewardWait;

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
        if (session.Aftermath.Scene > 0)
        {
            DrawCaption(session.Aftermath.ScriptNumber == 2 ? "盟定贾家楼" : "战后剧情",pos,32,Colors.Gold);
            pos.Y += 36;
            DrawCaption($"战后剧情　{session.Aftermath.Scene} / {session.Aftermath.SceneCount}",pos,19,Colors.White);
            return;
        }
        DrawCaption($"{session.BattleLabel}　胜利",pos,32,Colors.Gold);
        foreach (var line in lines)
        {
            pos.Y += 32;
            DrawCaption(line,pos,20,Colors.White);
        }
    }

    private Rect2 VisibleField => scroll == null ? new Rect2(Vector2.Zero,Size) :
        new Rect2(scroll.ScrollHorizontal,scroll.ScrollVertical,(float)scroll.GetHScrollBar().Page,
            (float)scroll.GetVScrollBar().Page);

    private void BindGaugeArt(byte[] atlas, byte[] palette)
    {
        gaugeIcons = [AtlasTile(atlas,palette,0x180,24), AtlasTile(atlas,palette,0x3c0,24),
            AtlasTile(atlas,palette,0x600,24)];
        gaugeFills = [AtlasTile(atlas,palette,0x80,8), AtlasTile(atlas,palette,0x40,8),
            AtlasTile(atlas,palette,0x140,8)];
        equipmentIcons = [AtlasTile(atlas,palette,0x1a9c0,16), AtlasTile(atlas,palette,0x1aac0,16)];
    }

    private void DrawPanel(Rect2 rect)
    {
        DrawRect(rect,Color.Color8(28,43,57,245));
        DrawRect(rect,Color.Color8(176,172,143),false,2);
    }

    internal Texture2D ResourceIcon(int row) => gaugeIcons[row];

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

    private void DrawHitBar(BattleActor unit,CombatReading reading)
    {
        var origin = Pixel(PresentedPosition(unit))+new Vector2(1,Tile-13);
        var rect = new Rect2(origin,new Vector2(Tile-2,13));
        DrawRect(rect,Colors.Black);
        float fill = (Tile-4)*reading.HP/(float)reading.MaxHP;
        if (fill > 0) DrawRect(new Rect2(origin+Vector2.One,new Vector2(fill,11)),Color.Color8(64,125,63));
        DrawString(ThemeDB.FallbackFont,origin+new Vector2(0,11),reading.HP.ToString(),
            HorizontalAlignment.Center,Tile-2,11,Colors.White);
    }

    internal async Task ShowGrowth(IReadOnlyList<GrowthChange> changes,BattleActor other)
    {
        foreach (var change in changes)
        {
            var unit = session!.Actor(change.Person);
            var before = change.Before;
            var after = change.After;
            await ShowGauge(unit,other,before,after);
            await ShowLevelUps(unit,before.Level,after.Level);
            for (int level = before.WeaponLevel; level < after.WeaponLevel; level++)
                await ShowEquipmentLevelUp(unit,true);
            for (int level = before.ArmorLevel; level < after.ArmorLevel; level++)
                await ShowEquipmentLevelUp(unit,false);
        }
    }

    internal Func<BattleActor,int,Task>? LevelReport { get; set; }

    internal async Task ShowLevelUps(BattleActor unit,int before,int after)
    {
        for (int level = before; level < after; level++)
        {
            await ScriptAction(unit,11,false,false);
            PlaySound(11);
            await Hold(0.5);
            EndPose(unit);
            if (LevelReport != null) await LevelReport(unit,level+1);
        }
    }

    private async Task ShowEquipmentLevelUp(BattleActor unit,bool weapon)
    {
        await ScriptAction(unit,12,false,false);
        if (weapon) await ScriptAction(unit,7,false,false);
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
        await Hold(0.5);
        EndPose(unit);
    }

    private Task ShowGauge(BattleActor unit,BattleActor other,int hp,int mp,int nextHP,int nextMP)
    {
        var current = unit.Reading;
        return ShowGauge(unit,other,current with { HP = hp, MP = mp },current with { HP = nextHP, MP = nextMP });
    }

    private async Task ShowGauge(BattleActor unit,BattleActor other,CombatReading before,CombatReading after)
    {
        if (before == after) return;
        var bounds = UnitPanelBounds(unit,other,unit.Data.Side == 0 ? 3 : 2);
        try
        {
            for (int tick = 0; tick < 4; tick++)
            {
                int Blend(int start,int end) => start+(end-start)*tick/4;
                // Level changes can reset an experience counter or replace it with the MAX sentinel.
                var reading = before with
                {
                    HP = Blend(before.HP,after.HP), MP = Blend(before.MP,after.MP),
                    Experience = Blend(before.Experience,before.Level == after.Level ? after.Experience : 100),
                    WeaponExperience = before.WeaponLevel == after.WeaponLevel
                        ? Blend(before.WeaponExperience,after.WeaponExperience) : before.WeaponExperience,
                    ArmorExperience = before.ArmorLevel == after.ArmorLevel
                        ? Blend(before.ArmorExperience,after.ArmorExperience) : before.ArmorExperience
                };
                gauge = new(unit,bounds,reading);
                await Hold(0.05);
            }
            gauge = new(unit,bounds,after);
            await Hold(unit.Data.Side == 0 ? 0.2 : 0.1);
        }
        finally { gauge = null; QueueRedraw(); }
    }

    private void DrawGauge(Gauge box)
    {
        DrawPanel(box.Bounds);
        var unit = box.Unit;
        var reading = box.Reading;
        var pos = box.Bounds.Position + new Vector2(8,8);
        var font = ThemeDB.FallbackFont;
        var color = unit.Data.Side switch { 0 => Colors.Gold, 1 => Colors.LightGreen, _ => Colors.LightSalmon };
        DrawString(font,pos+new Vector2(0,14),unit.Data.Name,width:71,fontSize:14,modulate:color);
        DrawString(font,pos+new Vector2(72,14),$"Lv{reading.Level,2}",fontSize:14);
        string cls = effects.Engine.TextAt(effects.Engine.IntAt(0x48bea8+4*unit.Data.ClassId));
        DrawString(font,pos+new Vector2(112,14),cls,width:65,fontSize:14);
        Bar(0,reading.HP,reading.MaxHP);
        Bar(1,reading.MP,reading.MaxMP);
        if (unit.Data.Side != 0) return;
        Bar(2,reading.Experience,100);
        for (int slot = 0; slot < 2; slot++)
        {
            if (unit.Equipment(slot) < 0) continue;
            var icon = pos + new Vector2(16+slot*88,112);
            DrawTexture(equipmentIcons[slot],icon);
            int level = slot == 0 ? reading.WeaponLevel : reading.ArmorLevel;
            int exp = slot == 0 ? reading.WeaponExperience : reading.ArmorExperience;
            DrawString(font,icon+new Vector2(19,13),exp == 255 ? "MAX" : $"L{level}  {exp}",fontSize:13);
        }

        void Bar(int row,int value,int max)
        {
            var origin = pos + new Vector2(8,32+row*24);
            DrawTexture(gaugeIcons[row],origin);
            var bar = new Rect2(origin+new Vector2(32,8),new Vector2(128,8));
            DrawRect(bar,Colors.Black);
            bool full = row == 2 && value == 255;
            int percent = full ? 100 : Math.Clamp(value*100/Math.Max(1,max),0,100);
            int fill = percent*128/100;
            if (fill > 0) DrawTextureRect(gaugeFills[row],new Rect2(bar.Position,new Vector2(fill,8)),true);
            DrawString(font,origin+new Vector2(56,7),full ? "MAX" : $"{value} / {max}",fontSize:11);
        }
    }

    internal bool SkipRewardWait(InputEvent input)
    {
        if (rewardWait == null) return false;
        if (input is InputEventMouseButton { Pressed:true, ButtonIndex:MouseButton.Left or MouseButton.Right }
            || input.IsActionPressed("ui_accept") || input.IsActionPressed("ui_cancel"))
        {
            rewardWait.TrySetResult();
            return true;
        }
        return false;
    }

    private async Task WaitRewardPage(double seconds = 3)
    {
        var wait = new TaskCompletionSource();
        var timer = GetTree().CreateTimer(seconds);
        void Finish() => wait.TrySetResult();
        timer.Timeout += Finish;
        rewardWait = wait;
        try { await wait.Task; }
        finally { rewardWait = null; timer.Timeout -= Finish; }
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
        float clientHeight = view.Size.Y+(scroll?.GlobalPosition.Y ?? 0);
        float middle = view.End.Y-clientHeight/2;
        if (!showLoot)
        {
            DrawHeading(Chrome.Engine.TextAt(0x48e19c),middle-size/2,size,0x18,0x15);
            if (showFee) DrawHeading(Chrome.Engine.TextAt(0x48e1bc).Replace("%5u",award.Gold.ToString().PadLeft(5)),
                middle+size*2-size/2,size,0xad,0x25,0x43);
            return;
        }
        DrawHeading(Chrome.Engine.TextAt(0x48e184),middle-size*2-size/2,size,0x3a,0x37);
        float top = middle-size+(award.Items.Length < 3 ? 96 : 0);
        for (int i=0;i<revealedItems;i++)
        {
            int id = award.Items[i].Id;
            var rect = new Rect2(center.X-120,top+i*96,240,48);
            Chrome.DrawTiledPanel(this,rect);
            DrawTexture(effects.Item(id),rect.Position+new Vector2(16,8));
            var font = GetThemeDefaultFont();
            DrawString(font,rect.Position+new Vector2(80,16+font.GetAscent(16)),session!.ItemName(id),fontSize:16,
                modulate:Chrome.PaletteColor(0xac));
        }
    }
}
