using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

// Modeless RT_DIALOG 166 and the four pages selected by the table at 0x487628.
internal partial class OfficerWindow : Window
{
    internal bool ShowFutureStrategies { get; set; }

    private CampaignSession battle = null!;
    private OfficerRecords records = null!;
    private BattleBoard board = null!;
    private BattleChromeArt chrome = null!;
    private OfficerReading officer = null!;
    private DialogLayout layout = null!, pageLayout = null!;
    private Button previous = null!, next = null!;
    private Control tabPanel = null!;
    private readonly Button[] tabs = new Button[4];
    private const int TabRowHeight = 21;
    private const int StrategyRowHeight = 17;
    private int page;
    private readonly Dictionary<(string,int),Texture2D?> art = [];
    private static readonly string[] Stats = ["攻击","防御","精神","反应","士气"];

    internal void Setup(CampaignSession session,OfficerRecords data,BattleBoard map,BattleChromeArt chrome,Theme theme)
    {
        (battle,records,board,this.chrome) = (session,data,map,chrome);
        layout = chrome.Layout(166);
        layout.SetUpWindow(this,theme);
        CloseRequested += Hide;
        WindowInput += input => { if (input.IsActionPressed("ui_cancel")) { SetInputAsHandled(); Hide(); } };
    }

    private Texture2D? Texture(string kind,int id,Func<Texture2D?> load)
    {
        if (!art.TryGetValue((kind,id),out var result)) art[(kind,id)] = result = load();
        return result;
    }

    private int[] Roster() => officer.Unit == null ? officer.World.PartyMembers().ToArray() :
        battle.Actors.Where(a => a.Active && (a.Data.Side >= 2) == (officer.Unit.Data.Side >= 2))
            .Select(a => a.Data.PersonId).Order().ToArray();

    private void Step(int delta)
    {
        var list = Roster();
        int index = Array.IndexOf(list,officer.Id)+delta;
        if ((uint)index >= list.Length) return;
        int id = list[index];
        Display(new OfficerReading(officer.World,id,officer.Unit == null ? null : battle.Actor(id)));
    }

    internal void Follow(BattleActor? actor)
    {
        if (Visible && actor != null && actor != officer.Unit) Display(actor);
    }

    internal void RefreshOfficer()
    {
        if (!Visible) return;
        if (officer.Unit is { Active:false }) Hide();
        else Display(officer);
    }

    internal void Display(BattleActor actor) => Display(new OfficerReading(battle.World,actor.Data.PersonId,actor));

    internal void Display(OfficerReading actor)
    {
        officer = actor;
        var parent = layout.GetParent();
        parent.RemoveChild(layout);
        layout.QueueFree();
        layout = chrome.Layout(166);
        parent.AddChild(layout);
        previous = layout.Button(1027,() => Step(-1));
        next = layout.Button(1028,() => Step(1));
        layout.Button(2,Hide);
        int id = actor.Id;
        var roster = Roster();
        int index = Array.IndexOf(roster,id);
        previous.Disabled = index <= 0;
        next.Disabled = index < 0 || index+1 >= roster.Length;
        int face = actor.World.Portrait(id);
        layout.Picture(1076,Texture("face",face,() => OriginalArt.Bitmap(chrome.Portraits.Read(301+face))));
        layout.Text(1002,actor.Name);
        if (actor.Unit != null) layout.Text(1015,actor.Unit.Data.Side switch {0 => "[ 我军 ]",1 => "[ 友军 ]",_ => "[ 敌军 ]"});
        layout.Text(1016,records.ClassName(actor.ClassId));
        layout.Text(1017,actor.Level.ToString());
        layout.Meter(chrome,1381,actor.Experience,100,5);
        layout.Meter(chrome,1376,actor.HP,actor.MaxHP,(actor.Status & 16) != 0 ? 5 : 2);
        layout.Meter(chrome,1380,actor.MP,actor.MaxMP,(actor.Status & 4) != 0 ? 5 : 1);
        var status = BattleBoard.StatusNames.Where(pair => (actor.Status & pair.Bit) != 0).Select(pair => pair.Name).ToList();
        foreach (int i in new[]{0,2,1,3,4})
            if (actor.Buff(i) != 3) status.Add(Stats[i]+(actor.Buff(i)>3 ? "增加" : "减少"));
        if (actor.Unit is {} unit && actor.World.AssassinationTurns(unit.Data.Slot) > 0) status.Add("暗杀");
        if (status.Count == 0) status.Add("正常");
        if (actor.Acted) status.Add("行动完毕");
        layout.Frame(layout.Bounds(1443));
        layout.Text(1443,string.Join("　",status),true);
        if (id == 0)
        {
            layout.Frame(layout.Bounds(1323),"现金");
            layout.Text(1074,actor.World.Gold.ToString(),align:HorizontalAlignment.Right);
        }
        int[] statIds = [1018,1009,1377,1378,1379];
        for (int i=0;i<5;i++) layout.Text(statIds[i],actor.RawStat(i).ToString(),align:HorizontalAlignment.Right);
        layout.Frame(layout.Bounds(1446));
        if (id < 210)
            layout.Text(1446,records.Text(922+id),true);
        var skill = actor.World.OfficerSkill(id,records);
        layout.Frame(layout.Bounds(1444),skill.Name);
        layout.Text(1445,skill.Text,true);
        if (actor.World.Field(id,16) == 0)
            layout.Text(1486,$"出阵数  {actor.World.Field(id,14)}  撤退数  {actor.World.Field(id,15)}",align:HorizontalAlignment.Center);
        CreateTabs();
        pageLayout = null!;
        FillPage();
        if (!Visible) this.PopupCenteredOnOwner();
    }

    private void CreateTabs()
    {
        tabPanel = layout.Place(layout.Bounds(1029),new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        var highlight = Color.Color8(229,228,226);
        var bevel = Color.Color8(185,183,180);
        var shadow = Color.Color8(122,120,118);
        tabPanel.Draw += () =>
        {
            var selected = tabs[page];
            var end = tabPanel.Size-Vector2.One;
            const int top = TabRowHeight*2;
            tabPanel.DrawLine(new(0,top),new(0,end.Y),highlight);
            tabPanel.DrawPolyline([new(0,end.Y),end,new(end.X,top)],shadow);
            if (selected.Position.X > 0)
                tabPanel.DrawLine(new(0,top),new(selected.Position.X,top),highlight);
            if (selected.Position.X+selected.Size.X < end.X)
                tabPanel.DrawLine(new(selected.Position.X+selected.Size.X,top),new(end.X,top),highlight);

            foreach (var tab in tabs)
            {
                var start = tab.Position;
                var edge = start+tab.Size-Vector2.One;
                tabPanel.DrawPolyline([new(start.X,edge.Y),new(start.X,start.Y+1),
                    new(start.X+1,start.Y),new(edge.X-1,start.Y)],highlight);
                tabPanel.DrawLine(new(edge.X-1,start.Y+1),new(edge.X-1,edge.Y),bevel);
                tabPanel.DrawLine(new(edge.X,start.Y+1),edge,shadow);
                if (tab != selected)
                    tabPanel.DrawLine(new(start.X+1,edge.Y),new(edge.X-1,edge.Y),highlight);
            }
        };

        // Draw the edges on the panel so the paper pattern continues through each tab.
        var face = new StyleBoxEmpty();
        var focus = new StyleBoxFlat { DrawCenter = false, BorderWidthTop = 1, BorderColor = bevel };
        string[] names = ["能力","装备","策略","兵种"];
        for (int i=0;i<4;i++)
        {
            int index = i;
            var tab = tabs[i] = new Button { Text = names[i], ToggleMode = true };
            tab.AddThemeStyleboxOverride("normal",face);
            tab.AddThemeStyleboxOverride("hover",face);
            tab.AddThemeStyleboxOverride("pressed",face);
            tab.AddThemeStyleboxOverride("hover_pressed",face);
            tab.AddThemeStyleboxOverride("focus",focus);
            tabPanel.AddChild(tab);
            tab.Pressed += () =>
            {
                if (page == index) { tab.SetPressedNoSignal(true); return; }
                page = index;
                FillPage();
            };
        }
    }

    private void PositionTabs()
    {
        float midpoint = Mathf.Floor(tabPanel.Size.X/2);
        for (int i=0;i<tabs.Length;i++)
        {
            var tab = tabs[i];
            bool selected = i == page;
            int rowTop = i/2 == page/2 ? TabRowHeight : 0;
            float left = i%2 == 0 ? 0 : midpoint;
            float right = i%2 == 0 ? midpoint : tabPanel.Size.X;
            tab.Position = new(left,rowTop+(selected ? 0 : 1));
            tab.Size = new(right-left,TabRowHeight+(selected ? 1 : -1));
            tab.SetPressedNoSignal(selected);
        }
        tabPanel.QueueRedraw();
    }

    private void FillPage()
    {
        if (pageLayout != null) { layout.RemoveChild(pageLayout); pageLayout.QueueFree(); }
        int[] templates = [178,179,200,284];
        pageLayout = chrome.Layout(templates[page]);
        layout.Place(new(92,28,96,154),pageLayout);
        PositionTabs();
        int cls = officer.ClassId;
        switch (page)
        {
            case 0:
                int[] ids = [1382,1384,1383,1385,1386];
                for (int i=0;i<5;i++)
                    pageLayout.Meter(chrome,ids[i],officer.Stat(i),800,3,officer.Buff(i) == 3 ? null : officer.BaseStat(i));
                int bonus = Math.Sign(officer.Buff(5)-3)*2;
                pageLayout.Text(1008,Math.Clamp(officer.BaseMovement+bonus,0,255)+(bonus == 0 ? "" : $" ({bonus:+0;-0})"),align:HorizontalAlignment.Right);
                break;
            case 1:
                Equipment();
                break;
            case 2:
                Strategies();
                break;
            case 3:
                pageLayout.Picture(1018,chrome.UnitBackdrop);
                var (sprite, mirror) = board.OfficerSprite(officer);
                pageLayout.Picture(1018,sprite).FlipH = mirror;
                pageLayout.Text(1016,records.ClassName(cls));
                string[] kinds = ["近战系","突刺系","远射系","劈斫系","重击系","计略系","法术系"];
                int weapon = Enumerable.Range(0,7).FirstOrDefault(i => records.ClassValue(cls,9+i*2) != 0,-1);
                pageLayout.Text(1448,weapon < 0 ? "--" : kinds[weapon]);
                pageLayout.Text(1447,records.ClassValue(cls,23) != 0 ? "铠甲" : records.ClassValue(cls,25) != 0 ? "衣服" : "--");
                int[] grades = [1140,1009,1377,1378,1379];
                for (int i=0;i<5;i++) pageLayout.Text(grades[i],"EDCBASX"[Math.Min(6,records.ClassValue(cls,2+i))].ToString());
                pageLayout.Text(1380,records.ClassValue(cls,0).ToString());
                int shape = records.ClassValue(cls,1);
                pageLayout.Picture(1449,Texture("range",shape,() => chrome.DiagramTexture(records,"Jiqi.wa",shape)));
                pageLayout.Frame(pageLayout.Bounds(1446));
                pageLayout.Text(1446,records.Text(350+cls),true);
                break;
        }
    }

    private Tree CreateStrategyList(bool inBattle)
    {
        var bounds = pageLayout.Bounds(1313);
        if (inBattle) bounds = bounds with { X = 3, Width = 90 };
        var spells = pageLayout.Place(bounds,new Tree { Columns = inBattle ? 3 : 2, ColumnTitlesVisible = true,
            HideRoot = true, HideFolding = true, SelectMode = Tree.SelectModeEnum.Row, ScrollHorizontalEnabled = false });
        DialogLayout.StyleReport(spells);
        spells.SetColumnTitle(0,"策略名");
        spells.SetColumnTitle(1,"MP");
        spells.SetColumnTitleAlignment(0,HorizontalAlignment.Left);
        spells.SetColumnTitleAlignment(1,HorizontalAlignment.Right);
        if (inBattle)
        {
            spells.SetColumnTitle(2,"习得");
            spells.SetColumnTitleAlignment(2,HorizontalAlignment.Right);
            for (int i=0;i<spells.Columns;i++)
            {
                spells.SetColumnExpand(i,i == 0);
                spells.SetColumnClipContent(i,true);
            }
            DialogLayout.FitReportColumns(spells,spells.Size.X,[68,32,40]);
            return spells;
        }

        // 0x465453 measures sample text and 0x4641C4 allocates the available width proportionally.
        var font = spells.GetThemeDefaultFont();
        int fontSize = spells.GetThemeDefaultFontSize();
        float nameWidth = font.GetStringSize("策略名○",fontSize:fontSize).X+56;
        float mpWidth = font.GetStringSize("99",fontSize:fontSize).X+21;
        spells.SetColumnExpand(1,false);
        spells.SetColumnCustomMinimumWidth(1,Mathf.RoundToInt(spells.Size.X*mpWidth/(mpWidth+nameWidth)));
        return spells;
    }

    private void Strategies()
    {
        bool inBattle = officer.Unit != null;
        bool preview = inBattle && ShowFutureStrategies;
        int cls = officer.ClassId, level = officer.Level;
        var listed = battle.LearnedStrategies(cls,preview ? CombatEngine.MaxCharacterLevel : level);
        // Preserve the native order for known spells, then show upcoming spells by level.
        if (preview) listed = listed.OrderBy(s => Math.Max(level,s.LearningLevels[cls])).ToArray();

        var spells = CreateStrategyList(inBattle);
        var root = spells.CreateItem();
        DialogLayout.BindReportSort(spells);
        foreach (var strategy in listed)
        {
            var row = DialogLayout.AddReportRow(root);
            int cost = battle.BaseStrategyCost(strategy);
            int requiredLevel = strategy.LearningLevels[cls];
            row.CustomMinimumHeight = StrategyRowHeight;
            row.SetText(0,strategy.Name);
            row.SetText(1,cost.ToString());
            row.SetTextAlignment(1,HorizontalAlignment.Right);
            row.SetMetadata(0,strategy.Id);
            DialogLayout.SetReportSortKeys(row,strategy.Id,cost,requiredLevel);
            int icon = records.StrategyIcon(strategy.Id);
            row.SetIcon(0,Texture("spell",icon,() => OriginalArt.Bitmap(chrome.StrategyIcons.Read(2,100+2*icon))));
            if (!inBattle) continue;
            row.SetText(2,$"{requiredLevel}级");
            row.SetTextAlignment(2,HorizontalAlignment.Right);
            if (requiredLevel > level)
                DialogLayout.StyleListCellInk(spells,row,2,DialogLayout.ReportDarkRed,allowHighlight:false);
        }

        BindStrategyStripes(spells,root,listed.Count);
        DialogLayout.BindReportRows(spells,(row,_) =>
        {
            var strategy = battle.strategies[row.GetMetadata(0).AsInt32()];
            int requiredLevel = strategy.LearningLevels[cls];
            BattleDetail.Strategy(this,chrome,records,strategy,battle,requiredLevel > level ? requiredLevel : null);
        });
    }

    // 0x4649AF continues the bands below the last strategy without adding selectable rows.
    private static void BindStrategyStripes(Tree spells,TreeItem root,int count)
    {
        spells.Draw += () =>
        {
            var titleFont = spells.GetThemeFont("title_button_font");
            int titleSize = spells.GetThemeFontSize("title_button_font_size");
            float header = titleFont.GetHeight(titleSize)+spells.GetThemeStylebox("title_button_normal").GetMinimumSize().Y;
            int gap = spells.GetThemeConstant("v_separation");
            var last = count == 0 ? null : root.GetChild(count-1);
            var rowRect = last == null ? new Rect2(0,header,0,StrategyRowHeight) : spells.GetItemAreaRect(last,-1,-1);
            if (rowRect.Size.Y <= 0) return;
            float rowHeight = Math.Max(StrategyRowHeight,rowRect.Size.Y)+gap;
            float y = rowRect.Position.Y+(last == null ? 0 : rowHeight);
            if ((count & 1) == 0) y += rowHeight;
            float bottom = spells.Size.Y-1;
            for (;y<bottom;y+=2*rowHeight)
                spells.DrawRect(new Rect2(1,y,spells.Size.X-2,Math.Min(rowHeight,bottom-y)),DialogLayout.ReportRowShade);
        };
    }

    private void Equipment()
    {
        int[] titles = [1391,1394,1397], effects = [1401,1400,1402];
        string[] names = ["武器","护具","辅助"];
        for (int slot=0;slot<3;slot++)
        {
            int id = officer.Equipment(slot);
            bool present = id is >= 0 and < 255;
            var title = pageLayout.Text(titles[slot],names[slot]+"∶ "+(present ? records.ItemName(id) : "无"));
            if (present)
            {
                pageLayout.Picture(1410+slot,chrome.EquipmentIcon(records,id));
                int level = officer.EquipmentLevel(slot);
                if (slot < 2)
                {
                    pageLayout.Text(1418+slot*2,"Lv");
                    pageLayout.Text(1419+slot*2,"Exp");
                    pageLayout.Text(slot == 0 ? 1392 : 1395,level.ToString());
                    pageLayout.Meter(chrome,1422+slot,officer.EquipmentExperience(slot),officer.EquipmentNextLevel(slot),5);
                }
                pageLayout.Text(effects[slot],records.ItemPrimaryEffect(id,level));
            }
            BindEquipmentRow(title,pageLayout.Bounds(titles[slot]),pageLayout.Bounds(effects[slot]),slot,
                disabledTitle:slot == 2 && officer.Id == 11);
        }
    }

    private void BindEquipmentRow(Label title,DialogRect start,DialogRect end,int slot,bool disabledTitle)
    {
        var highlight = DialogLayout.AddEquipmentTitleHighlight(title);
        if (disabledTitle)
        {
            title.AddThemeColorOverride("font_color",title.GetThemeColor("disabled_text","OfficerEquipment"));
            title.AddThemeColorOverride("font_shadow_color",title.GetThemeColor("disabled_shadow","OfficerEquipment"));
            title.AddThemeConstantOverride("shadow_outline_size",0);
            title.AddThemeConstantOverride("shadow_offset_x",1);
            title.AddThemeConstantOverride("shadow_offset_y",1);
        }

        // 0x47733C spans the name's top left through the effect's bottom right, even for empty slots.
        var bounds = new DialogRect(start.X,start.Y,(short)(end.X+end.Width-start.X),(short)(end.Y+end.Height-start.Y));
        var hit = pageLayout.Place(bounds,new Control { MouseFilter = Control.MouseFilterEnum.Stop });
        hit.MouseEntered += () =>
        {
            highlight.Show();
            if (!disabledTitle) title.AddThemeColorOverride("font_color",title.GetThemeColor("selection_text","OfficerEquipment"));
        };
        hit.MouseExited += () =>
        {
            highlight.Hide();
            if (!disabledTitle) title.RemoveThemeColorOverride("font_color");
        };
        hit.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { Pressed:false, ButtonIndex:MouseButton.Left or MouseButton.Right } button
                || !new Rect2(Vector2.Zero,hit.Size).HasPoint(button.Position)) return;
            var piece = officer.World.WornItem(officer.Id,slot);
            if (piece.Id is < 0 or >= 255) return;
            hit.AcceptEvent();
            BattleDetail.Item(this,chrome,records,piece.Id,slot < 2 ? piece.Level : null,piece.Experience);
        };
    }
}
