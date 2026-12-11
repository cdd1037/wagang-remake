using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private const int InitialAffection = 1050;
    private static readonly (int Variable,string Name)[] AffectionEntries =
    [
        (1001,"鲁明星"), (1002,"王君珂"), (1003,"鲁明月"), (1004,"金成"),
        (1005,"苏烈"), (1006,"秦琼"), (1007,"单雄信"), (1008,"谢映登"),
        (1009,"柴绍"), (1010,"李氏"), (1011,"尉迟恭"), (1012,"罗成"),
        (1013,"王伯当"), (1014,"魏征"), (1015,"瓦岗军民"), (1016,"裴元庆")
    ];

    private async Task ShowReport(DialogLayout layout,bool hasCloseButton = true,Button? closeButton = null)
    {
        var dialog = new Window { Visible = false, Exclusive = true };
        AddChild(dialog);
        layout.SetUpWindow(dialog,Theme);
        var done = new TaskCompletionSource();
        void Close() => done.TrySetResult();
        if (closeButton != null) closeButton.Pressed += Close;
        else if (hasCloseButton) layout.Button(2,Close);
        dialog.CloseRequested += Close;
        dialog.WindowInput += ev =>
        {
            if (!ev.IsActionPressed("ui_cancel")) return;
            dialog.SetInputAsHandled();
            Close();
        };
        dialog.PopupCenteredOnOwner();
        try { await done.Task; }
        finally { dialog.Hide(); dialog.QueueFree(); }
    }

    private async Task ShowAnecdotes()
    {
        var memory = (storyScene?.World ?? game!.World).Memory;
        var flags = storyScene?.Flags ?? game!.Flags;
        const int duelFlagBase = 1200;
        int duelExperience = Enumerable.Range(duelFlagBase+1,80).LastOrDefault(flags.Contains,duelFlagBase)-duelFlagBase;
        var dialog = new Window { Title = "异闻录", Visible = false, Exclusive = true,
            Theme = Theme, ContentScaleSize = new(380,430) };
        AddChild(dialog);
        var margins = new MarginContainer();
        foreach (Side side in Enum.GetValues<Side>())
            margins.AddThemeConstantOverride("margin_"+side.ToString().ToLowerInvariant(),8);
        var content = new VBoxContainer();
        margins.AddChild(content);
        var duelSummary = new HBoxContainer();
        duelSummary.AddThemeConstantOverride("separation",8);
        content.AddChild(duelSummary);
        duelSummary.AddChild(new Label { Text = "管毅　单挑经验" });
        duelSummary.AddChild(new Label { Text = duelExperience.ToString(), CustomMinimumSize = new(16,0),
            HorizontalAlignment = HorizontalAlignment.Right });
        content.AddChild(new Label { Text = "好感度" });
        var list = new Tree { Columns = 3, HideRoot = true, ColumnTitlesVisible = true,
            ScrollHorizontalEnabled = false, FocusMode = FocusModeEnum.None, SizeFlagsVertical = SizeFlags.ExpandFill };
        content.AddChild(list);
        DialogLayout.FrameWindow(dialog,margins,center:true);
        StyleReport(list,trackPointer:false);
        list.SetColumnTitle(0,"人物或群体");
        list.SetColumnTitle(1,"当前值");
        list.SetColumnTitle(2,"相对值");
        list.SetColumnExpandRatio(0,4);
        list.SetColumnExpandRatio(1,2);
        list.SetColumnExpandRatio(2,2);
        var root = list.CreateItem();
        foreach (var (variable,name) in AffectionEntries)
        {
            bool initialized = memory.TryGetVariable(variable,out int stored);
            uint value = (uint)stored;
            var row = DialogLayout.AddReportRow(root);
            row.SetText(0,name);
            row.SetText(1,initialized ? value.ToString() : "未初始化");
            row.SetText(2,initialized ? ((long)value-InitialAffection).ToString("+0;-0;0") : "—");
            for (int column=0;column<list.Columns;column++) row.SetSelectable(column,false);
            row.SetTextAlignment(1,HorizontalAlignment.Center);
            row.SetTextAlignment(2,HorizontalAlignment.Center);
        }

        var done = new TaskCompletionSource();
        dialog.CloseRequested += () => done.TrySetResult();
        dialog.WindowInput += input =>
        {
            if (!input.IsActionPressed("ui_cancel")) return;
            dialog.SetInputAsHandled();
            done.TrySetResult();
        };
        dialog.PopupCenteredOnOwner();
        try { await done.Task; }
        finally { dialog.Hide(); dialog.QueueFree(); }
    }

    private async Task ShowRoster()
    {
        var layout = chromeArt!.Layout(186);
        var dialog = new Window { Visible = false, Exclusive = true };
        AddChild(dialog);
        layout.SetUpWindow(dialog,Theme);
        var close = new TaskCompletionSource<bool>();
        dialog.CloseRequested += () => close.TrySetResult(true);
        dialog.WindowInput += ev => { if (ev.IsActionPressed("ui_cancel")) { dialog.SetInputAsHandled(); close.TrySetResult(true); } };
        layout.Button(2,() => close.TrySetResult(true));
        var group = new ButtonGroup();
        var own = layout.Place(layout.Bounds(1033),new CheckBox { Text = "我军",ButtonGroup = group,ButtonPressed = true });
        var enemy = layout.Place(layout.Bounds(1043),new CheckBox { Text = "敌军",ButtonGroup = group });
        var tree = layout.Place(layout.Bounds(1026),new Tree { Columns = 11, HideRoot = true, ColumnTitlesVisible = true,
            SelectMode = Tree.SelectModeEnum.Row, AllowRmbSelect = true, ScrollHorizontalEnabled = false });
        string[] headers = ["武将名","部队属性","Lv","Exp","HP","MP","攻击","防御","精神","反应","士气"];
        int[] weights = [95,80,32,51,76,76,49,49,49,49,49];
        for (int i=0;i<headers.Length;i++)
        {
            tree.SetColumnTitle(i,headers[i]);
            tree.SetColumnExpand(i,false);
            tree.SetColumnClipContent(i,true);
            tree.SetColumnTitleAlignment(i,i == 0 ? HorizontalAlignment.Left : i is 1 or 4 or 5 ? HorizontalAlignment.Center : HorizontalAlignment.Right);
        }
        StyleReport(tree);
        DialogLayout.FitReportColumns(tree,tree.Size.X,weights);
        int sortColumn = 0;
        int lastColumn = -1;
        bool reversed = false;
        int SortValue(OfficerReading a) => sortColumn switch
        {
            0 => a.Id,
            1 => -a.ClassSortWeight,
            2 => -a.Level, 3 => -a.Experience, 4 => -a.HP, 5 => -a.MP, _ => -a.Stat(sortColumn-6)
        };
        void Fill()
        {
            tree.Clear();
            var root = tree.CreateItem();
            var party = storyScene?.World;
            IEnumerable<OfficerReading> readings = party == null
                ? game!.Actors.Where(a => a.Active && (a.Data.Side >= 2) == enemy.ButtonPressed)
                    .Select(a => new OfficerReading(game.World,a.Data.PersonId,a))
                : party.PartyMembers().Select(id => new OfficerReading(party,id));
            var actors = readings.OrderBy(a => a.Id).OrderBy(a => reversed ? -SortValue(a) : SortValue(a)).ToArray();
            int count = 0;
            foreach (var actor in actors)
            {
                var row = DialogLayout.AddReportRow(root,count++);
                row.SetMetadata(0,actor.Id);
                row.SetText(0,actor.Name); row.SetText(1,OfficerData.ClassName(actor.ClassId));
                if (actor.ClassId < 39 && actor.ClassId%3 < 2 && actor.Level >= 20*(1+actor.ClassId%3))
                    DialogLayout.StyleListCellInk(tree,row,1,unselectedInk:DialogLayout.ReportDarkRed);
                row.SetText(2,actor.Level.ToString()); row.SetText(3,actor.Experience == 255 ? "MAX" : actor.Experience.ToString());
                row.SetText(4,$"{actor.HP}/{actor.MaxHP}"); row.SetText(5,$"{actor.MP}/{actor.MaxMP}");
                for (int i=0;i<5;i++)
                {
                    row.SetText(6+i,actor.Stat(i).ToString());
                    if (actor.Buff(i) != 3)
                        DialogLayout.StyleListCellInk(tree,row,6+i,unselectedInk:actor.Buff(i)<3 ? DialogLayout.ReportDarkRed : Colors.Blue);
                }
                if ((actor.Status & 16) != 0) DialogLayout.StyleListCellInk(tree,row,4,unselectedInk:DialogLayout.ReportDarkRed);
                if ((actor.Status & 4) != 0) DialogLayout.StyleListCellInk(tree,row,5,unselectedInk:DialogLayout.ReportDarkRed);
                for (int i=0;i<headers.Length;i++)
                {
                    row.SetTextOverrunBehavior(i,TextServer.OverrunBehavior.TrimEllipsis);
                    row.SetTextAlignment(i,tree.GetColumnTitleAlignment(i));
                }
            }
            // The native list paints the bands and column dividers below the final occupied row.
            while (count < 17)
            {
                var empty = DialogLayout.AddReportRow(root,count++);
                for (int i=0;i<11;i++) empty.SetSelectable(i,false);
            }
        }
        tree.ColumnTitleClicked += (column,button) =>
        {
            if (button != (long)MouseButton.Left) return;
            reversed = column == lastColumn;
            sortColumn = (int)column;
            lastColumn = reversed ? -1 : sortColumn;
            Fill();
        };
        own.Visible = enemy.Visible = storyScene == null;
        own.Pressed += Fill;
        enemy.Pressed += Fill;
        Fill();
        OfficerWindow? details = null;
        void InspectRow(TreeItem? row)
        {
            if (row == null || row.GetMetadata(0).VariantType == Variant.Type.Nil) return;
            int id = row.GetMetadata(0).AsInt32();
            var actor = storyScene == null ? game!.Actor(id) : null;
            if (actor != null) FocusCell(actor.Position);
            if (details == null)
            {
                details = new OfficerWindow { Visible = false, ForceNative = true };
                dialog.AddChild(details);
                details.Setup(game!,OfficerData,board,chromeArt,Theme);
            }
            details.Display(new OfficerReading(storyScene?.World ?? game!.World,id,actor));
        }
        DialogLayout.BindReportRows(tree,(row,_) => InspectRow(row));
        dialog.PopupCenteredOnOwner();
        try { await close.Task; }
        finally { dialog.Hide(); dialog.QueueFree(); }
    }

    private async Task ShowTerrainTables()
    {
        var art=chromeArt!;
        var tabs=new TabContainer();
        var families = game!.Data.Families;
        var terrainImages=new NativeResources(OriginalFiles.Resolve(directory,"Mapatr.dll"));
        int[] ids = [0,5,15,10];
        var elements = ids.Select(id => OriginalArt.Bitmap(OfficerData.StrategyIcons.Read(2,100+2*game!.strategies[id].Icon),keyIndexZero:true)).ToArray();
        var numberFont = new SystemFont { FontNames = ["Microsoft YaHei","微软雅黑","Noto Sans CJK SC"],FontWeight = 700 };
        foreach(bool costs in new[]{ false,true })
        {
            var tree=new Tree { Name=costs ? "消耗机动力":"地形效果", HideRoot=true,ColumnTitlesVisible=true,Columns=28 };
            StyleReport(tree);
            for(int i=0;i<28;i++)
            {
                tree.SetColumnTitle(i,art.Engine.TextAt(0x558100+i*5));
                tree.SetColumnExpand(i,false);
                tree.SetColumnCustomMinimumWidth(i,i==0 ? 124 : 36);
            }
            var root=tree.CreateItem();
            var order = Enumerable.Range(0,24).Where(t => art.Engine.ByteAt(0x4d5fbc+t)==1).ToArray();
            var rows = new Dictionary<int,TreeItem>();
            void ShadeFamilyCells(TreeItem row)
            {
                bool shaded = (row.GetIndex() & 1) != 0;
                for (int column=1;column<tree.Columns;column++)
                {
                    if (shaded) row.SetCustomBgColor(column,DialogLayout.ReportRowShade);
                    else row.ClearCustomBgColor(column);
                }
            }
            foreach (int terrain in order)
            {
                var row=tree.CreateItem(root);
                rows.Add(terrain,row);
                ShadeFamilyCells(row);
                row.CustomMinimumHeight = 48;
                var terrainImage = OriginalArt.Bitmap(terrainImages.Read(2,100+terrain));
                string name = game!.World.Tables.TerrainName(terrain,TerrainNames[terrain]);
                row.SetCellMode(0,TreeItem.TreeCellMode.Custom);
                row.SetCustomDrawCallback(0,Callable.From<TreeItem,Rect2>((item,rect) =>
                {
                    var canvas = tree.GetCustomDrawingCanvasItem();
                    // Godot anchors the first cell's native background to the left edge when scrolled.
                    if ((item.GetIndex() & 1) != 0)
                        RenderingServer.CanvasItemAddRect(canvas,tree.GetItemAreaRect(item,0),DialogLayout.ReportRowShade);
                    var origin = rect.Position;
                    terrainImage?.Draw(canvas,origin+Vector2.Right);
                    var font = tree.GetThemeDefaultFont();
                    var nameAt = origin+new Vector2(53,19);
                    if (DialogLayout.HighlightsText(tree))
                        font.DrawString(canvas,nameAt+Vector2.One,name,fontSize:12,modulate:Colors.White);
                    font.DrawString(canvas,nameAt,name,fontSize:12,modulate:Colors.Black);
                    var iconAt = origin+new Vector2(50,32);
                    for (int i=0;i<ids.Length;i++)
                    {
                        if (!game.TerrainAllowsStrategy(ids[i],(byte)terrain)) continue;
                        elements[i]?.Draw(canvas,iconAt);
                        iconAt.X += 17;
                    }
                }));
                for(int family=0;family<27;family++)
                {
                    int column = family+1;
                    DialogLayout.StyleListCellInk(tree,row,column);
                    var familyData = families[family];
                    int cost=familyData[terrain+30];
                    int effect=Math.Clamp((int)familyData[terrain],8,12);
                    bool unavailable=cost==255 || (!costs && familyData[terrain]==0);
                    row.SetText(column,unavailable ? "--" : (costs ? cost : effect).ToString());
                    row.SetCustomFont(column,numberFont);
                    row.SetCustomFontSize(column,14);
                    int index=unavailable ? 0x1e : costs ? cost switch
                        { 1=>0x3d, 2=>0x5b, 3=>0x26, _=>0x1e }
                        : effect switch { 12=>0x24, 11=>0x26, 10=>0x5b, 9=>0x3d, _=>0x75 };
                    row.SetCustomColor(column,art.PaletteColor(index));
                }
            }
            int lastColumn = 0;
            bool reverse = false;
            tree.ColumnTitleClicked += (column,button) =>
            {
                if (button != (long)MouseButton.Left) return;
                reverse = column == lastColumn && !reverse;
                lastColumn = (int)column;
                int Value(int terrain)
                {
                    if (column == 0) return terrain;
                    var familyData = families[(int)column-1];
                    return costs ? -familyData[terrain+30] : familyData[terrain+30] == 255 ? 0 : -familyData[terrain];
                }
                foreach (int terrain in order.OrderBy(t => reverse ? -Value(t) : Value(t)).Reverse())
                    if (rows[terrain] != root.GetFirstChild()) rows[terrain].MoveBefore(root.GetFirstChild());
                foreach (var row in rows.Values) ShadeFamilyCells(row);
            };
            tabs.AddChild(tree);
        }
        var layout = art.Layout(335);
        layout.Place(layout.Bounds(1029),tabs);
        await ShowReport(layout);
    }
}
