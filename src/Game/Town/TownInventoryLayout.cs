using System;
using System.Linq;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private static readonly Color TownUnavailableInk = new("800000");

    private static (HBoxContainer Columns,VBoxContainer Goods) TownInventoryColumns(DialogLayout layout)
    {
        var body = new VBoxContainer { Position = new(12,10),Size = layout.Size-new Vector2(24,20) };
        layout.AddChild(body);
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation",14);
        body.AddChild(columns);
        var goods = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(goods);
        return (columns,goods);
    }

    private static HBoxContainer TownInventoryFooter(VBoxContainer parent)
    {
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation",8);
        parent.AddChild(footer);
        return footer;
    }

    private static string TownWarehouseCapacity(PartyInventory bag) => $"{bag.Equipment.Count()}/{PartyInventory.Capacity}";

    private static Button TownDialogButton(Container parent,string caption)
    {
        var button = new Button { Text = caption,CustomMinimumSize = new(68,27) };
        DialogLayout.StyleButtonInk(button);
        parent.AddChild(button);
        return button;
    }

    private static Label TownFooterNumber(HBoxContainer parent,string caption,int width)
    {
        parent.AddChild(new Label { Text = caption });
        var value = new Label { CustomMinimumSize = new(width,0),HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center };
        value.AddThemeStyleboxOverride("normal",new StyleBoxFlat { BgColor = new Color(1,1,1,0.35f),
            BorderColor = new Color("a5a5a5"),BorderWidthLeft = 1,BorderWidthTop = 1,
            ContentMarginLeft = 4,ContentMarginRight = 6 });
        parent.AddChild(value);
        return value;
    }

    private static VBoxContainer TownListGroup(VBoxContainer parent,string title)
    {
        var frame = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        frame.AddThemeStyleboxOverride("panel",new StyleBoxEmpty
        {
            ContentMarginLeft = 7,ContentMarginRight = 7,ContentMarginTop = 21,ContentMarginBottom = 7
        });
        parent.AddChild(frame);
        DialogLayout.StyleFrame(frame,title);
        var group = new VBoxContainer();
        frame.AddChild(group);
        return group;
    }

    private static HorizontalAlignment TownColumnAlignment(string column) => column switch
    {
        "名称" => HorizontalAlignment.Left,
        "属性" or "功效" or "装备" => HorizontalAlignment.Center,
        _ => HorizontalAlignment.Right
    };

    private Tree TownGoodsList(VBoxContainer parent,string[] headers,out Action sortRows)
    {
        // A plain Control receives its width from the list group and does not propagate
        // the Tree's column minimums back into that group.
        var bounds = new Control { SizeFlagsVertical = SizeFlags.ExpandFill,ClipContents = true };
        parent.AddChild(bounds);
        var list = new Tree { Columns = headers.Length,HideRoot = true,ColumnTitlesVisible = true,
            SelectMode = Tree.SelectModeEnum.Row,ScrollHorizontalEnabled = false };
        bounds.AddChild(list);
        list.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        list.VisibilityChanged += () => bounds.Visible = list.Visible;
        for (int i=0;i<headers.Length;i++)
        {
            list.SetColumnTitle(i,headers[i]);
            list.SetColumnTitleAlignment(i,TownColumnAlignment(headers[i]));
            list.SetColumnExpand(i,false);
            list.SetColumnClipContent(i,true);
        }
        var scroll = list.GetChildren(includeInternal:true).OfType<VScrollBar>().FirstOrDefault();
        void FitColumns()
        {
            int width = (int)bounds.Size.X-2-Mathf.CeilToInt(scroll?.GetCombinedMinimumSize().X ?? 0);
            if (width <= 0) return;
            // Measure each sample before distributing the group's available width.
            var font = list.GetThemeFont("font");
            int size = list.GetThemeFontSize("font_size");
            var weights = headers.Select(header =>
            {
                string sample = header switch { "名称" => "道具名文字数","功效" => "兵种上升","Exp" => "MAX","卖价" => "价格",_ => header };
                int padding = header switch { "名称" => 23,"Exp" => 10,_ => 12 };
                return Mathf.CeilToInt(font.GetStringSize(sample,fontSize:size).X)+padding;
            }).ToArray();
            int total = weights.Sum(), remaining = width;
            for (int i=weights.Length-1;i>=0;i--)
            {
                int next = i == 0 ? remaining : Mathf.RoundToInt(width*(float)weights[i]/total);
                list.SetColumnCustomMinimumWidth(i,next);
                remaining -= next;
            }
        }
        bounds.Resized += FitColumns;
        list.Ready += FitColumns;
        int sortColumn = -1;
        bool reverse = false;
        void SortRows()
        {
            if (sortColumn < 0 || list.GetRoot() is not {} root) return;
            // 0x4671A5 compares name/type/price upwards and numeric strength or stock downwards.
            bool descending = headers[sortColumn] is "Lv" or "Exp" or "效果" or "库存" or "总数" or "装备";
            int sign = descending != reverse ? -1 : 1;
            var rows = root.GetChildren().OrderBy(row => sign*row.GetMeta("town_sort").AsInt32Array()[sortColumn]).ToArray();
            for (int i=0;i<rows.Length;i++)
            {
                if (i > 0) rows[i].MoveAfter(rows[i-1]);
                for (int cell=0;cell<headers.Length;cell++)
                    if ((i & 1) == 1) rows[i].SetCustomBgColor(cell,DialogLayout.ReportRowShade);
                    else rows[i].ClearCustomBgColor(cell);
            }
        }
        sortRows = SortRows;
        list.ColumnTitleClicked += (column,button) =>
        {
            if (button != (long)MouseButton.Left) return;
            reverse = sortColumn == column && !reverse;
            sortColumn = (int)column;
            SortRows();
        };
        StyleReport(list);
        return list;
    }

    private TreeItem AddTownGoodsRow(TreeItem root,int id,string[] cells,Color? color,int[] sort)
    {
        var row = DialogLayout.AddReportRow(root);
        row.SetIcon(0,chromeArt!.EquipmentIcon(OfficerData,id));
        row.SetIconMaxWidth(0,16);
        row.SetMeta("town_sort",sort);
        for (int i=0;i<cells.Length;i++)
        {
            row.SetText(i,cells[i]);
            row.SetTextOverrunBehavior(i,TextServer.OverrunBehavior.TrimEllipsis);
            row.SetTextAlignment(i,TownColumnAlignment(root.GetTree().GetColumnTitle(i)));
            if (color.HasValue) row.SetCustomColor(i,color.Value);
        }
        return row;
    }

    private void TownItemDetails(Window owner,ScriptWorld world,StoredItem piece) =>
        BattleDetail.Item(owner,chromeArt!,OfficerData,piece.Id,
            world.ItemSlot(piece.Id) < 2 ? piece.Level : null,piece.Experience);
}
