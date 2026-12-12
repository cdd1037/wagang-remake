using System;
using Godot;

namespace Wagang.Game;

internal partial class TownOfficerSelector : Button
{
    private const string CannotSortieHint = "本关不可出战，仍可换装";
    private static readonly Color CannotSortieInk = new("687887");
    private static readonly int[] TextColumns = [1,3];
    private readonly HBoxContainer fields = new() { MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label officerName = new() { ClipText = true,HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,SizeFlagsHorizontal = SizeFlags.ExpandFill,
        SizeFlagsStretchRatio = 0.67f,MouseFilter = MouseFilterEnum.Ignore };
    private readonly Label officerClass = new() { ClipText = true,HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Center,SizeFlagsHorizontal = SizeFlags.ExpandFill,
        MouseFilter = MouseFilterEnum.Ignore };
    private readonly ColorRect divider = new() { Color = new Color("a5a5a5"),CustomMinimumSize = new(1,0),
        MouseFilter = MouseFilterEnum.Ignore };
    private readonly PopupPanel popup = new() { Visible = false,ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems };
    private readonly Button popupField = new() { ThemeTypeVariation = "DialogComboField",
        IconAlignment = HorizontalAlignment.Right,FocusMode = FocusModeEnum.None,AccessibilityName = "收起武将列表" };
    private readonly Tree list = new() { Columns = 5,HideRoot = true,HideFolding = true,ScrollHorizontalEnabled = false,
        SelectMode = Tree.SelectModeEnum.Row,SizeFlagsVertical = SizeFlags.ExpandFill };
    private readonly TreeItem root;
    private TreeItem? highlighted;
    private bool accepted;
    internal event Action? ItemSelected;
    internal event Action<int>? InspectRequested;
    internal event Action<int>? SoundRequested;
    internal int Selected { get; private set; } = -1;
    internal int ItemCount => root.GetChildCount();
    internal int SelectedId => Selected < 0 ? -1 : root.GetChild(Selected).GetMetadata(0).AsInt32();

    internal TownOfficerSelector()
    {
        ThemeTypeVariation = "DialogComboField";
        CustomMinimumSize = new(175,20);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        IconAlignment = HorizontalAlignment.Right;
        AddChild(fields);
        fields.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        fields.OffsetLeft = 3;
        fields.OffsetRight = -19;
        fields.AddChild(officerName);
        fields.AddChild(divider);
        fields.AddChild(officerClass);

        AddChild(popup);
        var contents = new VBoxContainer();
        contents.AddThemeConstantOverride("separation",0);
        popup.AddChild(contents);
        contents.AddChild(popupField);
        contents.AddChild(list);
        popupField.Pressed += popup.Hide;
        list.AddThemeConstantOverride("item_margin",0);
        list.AddThemeConstantOverride("h_separation",0);
        list.AddThemeConstantOverride("v_separation",1);
        list.AddThemeConstantOverride("draw_guides",0);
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
        list.ItemSelected += UpdateSelectionInk;
        list.GuiInput += input =>
        {
            if (input is InputEventMouseMotion) UpdateSelectionInk();
        };
        list.MouseExited += UpdateSelectionInk;
        DialogLayout.BindReportRows(list,(row,button) =>
        {
            accepted = true;
            popup.Hide();
            if (button == MouseButton.Right)
            {
                InspectRequested?.Invoke(row.GetMetadata(0).AsInt32());
                return;
            }
            int index = row.GetIndex();
            if (index == Selected) return;
            SoundRequested?.Invoke(0);
            Choose(index);
        });
        ButtonDown += () => UpdateArrow(pressed:true);
        ButtonUp += () => UpdateArrow(popup.Visible);
        Pressed += ToggleList;
        popup.VisibilityChanged += () => UpdateArrow(popup.Visible);
        popup.PopupHide += () =>
        {
            if (popupField.GetChildCount() == 0) return;
            var displayedFields = popupField.GetChild(0);
            popupField.RemoveChild(displayedFields);
            displayedFields.QueueFree();
            if (!accepted) SoundRequested?.Invoke(1);
            accepted = false;
        };
        popup.CloseRequested += popup.Hide;
        popup.WindowInput += input =>
        {
            if (!input.IsActionPressed("ui_cancel") && !IsListShortcut(input)) return;
            popup.SetInputAsHandled();
            popup.Hide();
        };
        GuiInput += input =>
        {
            if (IsListShortcut(input))
            {
                AcceptEvent();
                ToggleList();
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
        UpdateArrow(pressed:false);
        popup.Theme = (Theme)GetWindow().Theme.Duplicate();
        popupField.Icon = GetThemeIcon("arrow_pressed","DialogComboField");
        var surface = new StyleBoxFlat { BgColor = Colors.White,BorderColor = Colors.Gray,
            ContentMarginLeft = 0,ContentMarginRight = 0,ContentMarginTop = 0,ContentMarginBottom = 0 };
        surface.SetBorderWidthAll(1);
        popup.Theme.SetStylebox("panel","PopupPanel",new StyleBoxEmpty());
        list.AddThemeStyleboxOverride("panel",surface);
    }

    internal void AddOfficer(int id,string name,string className,bool cannotSortie)
    {
        var row = root.CreateChild();
        row.SetMetadata(0,id);
        row.SetMetadata(1,cannotSortie);
        foreach (int column in TextColumns)
        {
            row.SetText(column,column == 1 ? name : className);
            row.SetTextAlignment(column,HorizontalAlignment.Center);
            row.SetTextOverrunBehavior(column,TextServer.OverrunBehavior.TrimEllipsis);
            if (cannotSortie)
            {
                row.SetCustomColor(column,CannotSortieInk);
                row.SetTooltipText(column,CannotSortieHint);
            }
        }
        if (Selected < 0) Selected = 0;
    }

    private void UpdateSelectionInk()
    {
        var current = list.GetSelected();
        if (current == highlighted) return;
        // Use the theme's foreground on the blue highlight to keep the row legible.
        if (highlighted?.GetMetadata(1).AsBool() == true)
            foreach (int column in TextColumns) highlighted.SetCustomColor(column,CannotSortieInk);
        if (current?.GetMetadata(1).AsBool() == true)
            foreach (int column in TextColumns) current.ClearCustomColor(column);
        highlighted = current;
    }

    internal void ShowSelection(string name,string className,Color ink,bool cannotSortie)
    {
        officerName.Text = name;
        officerClass.Text = className;
        officerName.AddThemeColorOverride("font_color",cannotSortie ? CannotSortieInk : Colors.Black);
        officerClass.AddThemeColorOverride("font_color",cannotSortie ? CannotSortieInk : ink);
        TooltipText = cannotSortie ? CannotSortieHint : "";
        AccessibilityName = cannotSortie ? $"{name}　{className}　{CannotSortieHint}" : $"{name}　{className}";
    }

    internal void Choose(int index)
    {
        if ((uint)index >= ItemCount || Selected == index) return;
        Selected = index;
        ItemSelected?.Invoke();
    }

    private static bool IsListShortcut(InputEvent input) =>
        input is InputEventKey { Pressed:true,Echo:false } key &&
        (key.Keycode == Key.F4 || (key.Keycode == Key.Down && key.AltPressed));

    private void UpdateArrow(bool pressed) => Icon = GetThemeIcon(pressed ? "arrow_pressed" : "arrow","DialogComboField");

    private void ToggleList()
    {
        if (popup.Visible) { popup.Hide(); return; }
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
        // Keep the expanded field inside the popup so its click cannot reach the opener after dismissal.
        popupField.CustomMinimumSize = new(0,Size.Y);
        popupField.AddChild(fields.Duplicate(0));
        var logicalSize = new Vector2I((int)Size.X,(int)Size.Y+Math.Min(ItemCount,12)*rowHeight+2);
        popup.ContentScaleSize = logicalSize;
        var position = GetGlobalTransformWithCanvas().Origin;
        var size = (Vector2)logicalSize;
        if (!popup.IsEmbedded())
        {
            var stretch = GetWindow().GetStretchTransform();
            position = stretch*position;
            size *= stretch.Scale;
        }
        popup.PopupOnParent(new Rect2I((Vector2I)position.Round(),(Vector2I)size.Round()));
        root.GetChild(Selected).Select(1);
        UpdateSelectionInk();
        list.GrabFocus();
        list.EnsureCursorIsVisible();
        SoundRequested?.Invoke(0);
    }
}
