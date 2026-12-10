using System;
using Godot;

namespace Wagang.Game;

internal partial class TownOfficerSelector : Button
{
    private readonly HBoxContainer fields = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label officerName = new() { ClipText = true,HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label officerClass = new() { ClipText = true,HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,SizeFlagsHorizontal = SizeFlags.ExpandFill,
        MouseFilter = MouseFilterEnum.Ignore };
    private readonly ColorRect divider = new() { Color = new Color("a5a5a5"),CustomMinimumSize = new(1,0),
        MouseFilter = MouseFilterEnum.Ignore };
    private readonly PopupPanel popup = new() { Visible = false,ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems };
    private readonly Tree list = new() { Columns = 5,HideRoot = true,HideFolding = true,ScrollHorizontalEnabled = false,
        SelectMode = Tree.SelectModeEnum.Row };
    private readonly TreeItem root;
    internal event Action? ItemSelected;
    internal int Selected { get; private set; } = -1;
    internal int ItemCount => root.GetChildCount();
    internal int SelectedId => Selected < 0 ? -1 : root.GetChild(Selected).GetMetadata(0).AsInt32();

    internal TownOfficerSelector()
    {
        ThemeTypeVariation = "DialogComboField";
        CustomMinimumSize = new(175,20);
        IconAlignment = HorizontalAlignment.Right;
        AddChild(fields);
        fields.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        fields.OffsetLeft = 3;
        fields.OffsetRight = -19;
        fields.AddChild(officerName);
        fields.AddChild(divider);
        fields.AddChild(officerClass);

        AddChild(popup);
        popup.AddChild(list);
        list.AddThemeConstantOverride("item_margin",0);
        list.AddThemeConstantOverride("h_separation",0);
        list.AddThemeConstantOverride("v_separation",1);
        list.AddThemeConstantOverride("draw_guides",0);
        list.AddThemeStyleboxOverride("panel",new StyleBoxEmpty());
        list.AddThemeStyleboxOverride("focus",new StyleBoxEmpty());
        for (int i=0;i<list.Columns;i++)
        {
            list.SetColumnExpand(i,false);
            list.SetColumnClipContent(i,true);
        }
        root = list.CreateItem();
        list.Draw += () =>
        {
            float x = fields.Position.X+divider.Position.X;
            list.DrawLine(new(x,0),new(x,list.Size.Y),divider.Color);
        };
        DialogLayout.TrackReportPointer(list);
        DialogLayout.BindReportRows(list,(row,button) =>
        {
            if (button != MouseButton.Left) return;
            popup.Hide();
            Choose(row.GetIndex());
        });
        Pressed += OpenList;
        popup.CloseRequested += popup.Hide;
        popup.WindowInput += input =>
        {
            if (!input.IsActionPressed("ui_cancel")) return;
            popup.SetInputAsHandled();
            popup.Hide();
        };
        GuiInput += input =>
        {
            if (input is InputEventKey { Pressed:true,Keycode:Key.F4 or Key.Down } key &&
                (key.Keycode == Key.F4 || key.AltPressed))
            {
                AcceptEvent();
                OpenList();
            }
            else if (input.IsActionPressed("ui_up") || input.IsActionPressed("ui_down"))
            {
                AcceptEvent();
                if (!Disabled) Choose(Selected+(input.IsActionPressed("ui_up") ? -1 : 1));
            }
        };
    }

    public override void _Ready()
    {
        var font = GetThemeDefaultFont();
        int size = GetThemeDefaultFontSize();
        officerName.CustomMinimumSize = new(Mathf.Ceil(font.GetStringSize("最多武将数",fontSize:size).X),0);
        Icon = GetThemeIcon("arrow","DialogComboField");
        popup.Theme = (Theme)GetWindow().Theme.Duplicate();
        var surface = new StyleBoxFlat { BgColor = Colors.White,BorderColor = Colors.Gray,
            ContentMarginLeft = 0,ContentMarginRight = 0,ContentMarginTop = 0,ContentMarginBottom = 0 };
        surface.SetBorderWidthAll(1);
        popup.Theme.SetStylebox("panel","PopupPanel",surface);
    }

    internal void AddOfficer(int id,string name,string className)
    {
        var row = root.CreateChild();
        row.SetMetadata(0,id);
        foreach (int column in new[]{1,3})
        {
            row.SetText(column,column == 1 ? name : className);
            row.SetTextAlignment(column,HorizontalAlignment.Center);
            row.SetTextOverrunBehavior(column,TextServer.OverrunBehavior.TrimEllipsis);
        }
        if (Selected < 0) Selected = 0;
    }

    internal void ShowSelection(string name,string className,Color ink)
    {
        officerName.Text = name;
        officerClass.Text = className;
        officerClass.AddThemeColorOverride("font_color",ink);
        AccessibilityName = $"{name}　{className}";
    }

    internal void Choose(int index)
    {
        if ((uint)index >= ItemCount || Selected == index) return;
        Selected = index;
        ItemSelected?.Invoke();
    }

    private void OpenList()
    {
        if (Disabled || ItemCount == 0) return;
        // Read the live field positions so the dropdown keeps the same two column centers at every scale.
        int first = (int)(fields.Position.X+officerName.Position.X);
        int second = (int)(fields.Position.X+officerClass.Position.X);
        int nameWidth = (int)officerName.Size.X;
        int classWidth = (int)officerClass.Size.X;
        list.SetColumnCustomMinimumWidth(0,first);
        list.SetColumnCustomMinimumWidth(1,nameWidth);
        list.SetColumnCustomMinimumWidth(2,second-first-nameWidth);
        list.SetColumnCustomMinimumWidth(3,classWidth);
        int rowHeight = Mathf.CeilToInt(GetThemeDefaultFont().GetHeight(GetThemeDefaultFontSize()))+2;
        var logicalSize = new Vector2I((int)Size.X,Math.Min(ItemCount,12)*rowHeight+2);
        popup.ContentScaleSize = logicalSize;
        var position = GetGlobalTransformWithCanvas()*new Vector2(0,Size.Y);
        var size = (Vector2)logicalSize;
        if (!popup.IsEmbedded())
        {
            var stretch = GetWindow().GetStretchTransform();
            position = stretch*position;
            size *= stretch.Scale;
        }
        popup.PopupOnParent(new Rect2I((Vector2I)position.Round(),(Vector2I)size.Round()));
        root.GetChild(Selected).Select(1);
        list.GrabFocus();
        list.EnsureCursorIsVisible();
    }
}
