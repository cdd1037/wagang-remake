using System;
using System.Linq;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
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
        "属性" or "功效" or "装备" or "持有者" or "特殊效果" => HorizontalAlignment.Center,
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
        void FitColumns()
        {
            // Measure each sample before distributing the group's available width.
            var font = list.GetThemeFont("font");
            int size = list.GetThemeFontSize("font_size");
            var weights = headers.Select(header =>
            {
                string sample = header switch { "名称" => "道具名文字数","功效" => "兵种上升","Exp" => "MAX","卖价" => "价格",_ => header };
                int padding = header switch { "名称" => 23,"Exp" => 10,_ => 12 };
                return Mathf.CeilToInt(font.GetStringSize(sample,fontSize:size).X)+padding;
            }).ToArray();
            DialogLayout.FitReportColumns(list,bounds.Size.X,weights);
        }
        bounds.Resized += FitColumns;
        list.Ready += FitColumns;
        sortRows = DialogLayout.BindReportSort(list);
        StyleReport(list);
        return list;
    }

    private TreeItem AddTownGoodsRow(TreeItem root,int id,string[] cells,Color? color,params int[] sortKeys)
    {
        var row = DialogLayout.AddReportRow(root);
        row.SetIcon(0,chromeArt!.SmallItemIcon(OfficerData,id));
        DialogLayout.SetReportSortKeys(row,sortKeys);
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
