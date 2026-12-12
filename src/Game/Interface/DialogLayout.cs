using System;
using System.Linq;
using Godot;
using Wagang.Original;

namespace Wagang.Game;

// Win32 dialog units at 96 DPI for the shipped 9 pt Microsoft YaHei templates.
// Keep layout in logical pixels. The native window handles monitor scaling.
internal partial class DialogLayout : Control
{
    private const int TitleBarHeight = 24;
    private const int FrameBorder = 1;
    private const int FrameRadius = 7;
    private readonly DialogTemplate template;
    private readonly int cropTop;
    private readonly Vector2? unit;
    internal static readonly Vector2 Unit = new(7f/4,17f/8);
    internal static readonly Color DisabledText = new("a0a0a0");
    private Vector2 Pixels(int x,int y)
    {
        var pixels = new Vector2(x,y)*(unit ?? Unit);
        return unit.HasValue ? new(MathF.Round(pixels.X,MidpointRounding.AwayFromZero),
            MathF.Round(pixels.Y,MidpointRounding.AwayFromZero)) : pixels.Round();
    }
    internal DialogLayout(DialogTemplate template,bool decorate = true,int cropTop = 0,Vector2? unit = null)
    {
        this.template = template;
        this.cropTop = cropTop;
        this.unit = unit;
        Size = Pixels(template.Rect.Width,template.Rect.Height-cropTop);
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Ignore;
        if (decorate) AddTemplateDecoration();
    }

    internal void AddTemplateDecoration()
    {
        foreach (var item in template.Items.Where(i => i.Id is 65535 or -1))
        {
            if (cropTop > 0 && item.Rect.Y < cropTop) continue;
            if (item.Class == "#128" && (item.Style & 15) == 7) Frame(item.Rect,item.Caption);
            else if (item.Class == "#130" && (item.Style & 31) == 18) Frame(item.Rect);
            else if (item.Class == "#130" && item.Caption.Length > 0 && !item.Caption.StartsWith('#'))
                TextAt(item.Rect,item.Caption,align:(item.Style & 3) == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Left);
        }
    }

    internal DialogItem Item(int id) => template.Items.First(i => i.Id == id);
    internal DialogRect Bounds(int id) => Item(id).Rect;
    internal Rect2 PixelBounds(int id) => PixelBounds(Bounds(id));

    private Rect2 PixelBounds(DialogRect bounds)
    {
        int top = bounds.Y-cropTop;
        var position = Pixels(bounds.X,top);
        var size = unit.HasValue ? Pixels(bounds.Width,bounds.Height) : Pixels(bounds.X+bounds.Width,top+bounds.Height)-position;
        return new Rect2(position,size);
    }

    internal T Place<T>(DialogRect bounds,T child) where T : Control
    {
        AddChild(child);
        SetControlBounds(child,PixelBounds(bounds));
        if (child is Button button && child is not OptionButton) StyleButtonInk(button);
        if (child is CheckBox choice)
        {
            // The latched choice and the brief physical press are separate states.
            void ShadeMark(bool down)
            {
                foreach (string key in new[]{ "checkbox_checked_color","checkbox_unchecked_color" })
                    if (down) choice.AddThemeColorOverride(key,Color.Color8(207,207,207));
                    else choice.RemoveThemeColorOverride(key);
            }
            choice.ButtonDown += () => ShadeMark(true);
            choice.ButtonUp += () => ShadeMark(false);
        }
        return child;
    }

    internal static void SetControlBounds(Control control,Rect2 bounds)
    {
        control.Position = bounds.Position;
        control.Size = bounds.Size;
        // Detached labels can be clamped by the fallback font before inheriting the window theme.
        if (control is not Label label || label.IsInsideTree() || label.Size == bounds.Size) return;
        var clamped = label.Size;
        label.Ready += () =>
        {
            if (label.Size == clamped) label.Size = bounds.Size;
        };
    }

    internal Label TextAt(DialogRect r,string caption,bool wrap = false,HorizontalAlignment align = HorizontalAlignment.Left)
    {
        return Place(r,new Label { Text = caption, ClipText = true, HorizontalAlignment = align,
            VerticalAlignment = wrap ? VerticalAlignment.Top : VerticalAlignment.Center,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off });
    }

    internal Label Text(int id,string text,bool wrap = false,HorizontalAlignment align = HorizontalAlignment.Left) =>
        TextAt(Bounds(id),text,wrap,align);

    internal TextureRect Picture(int id,Texture2D? texture) =>
        Place(Bounds(id),new TextureRect { Texture = texture, MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepCentered });

    internal Button Button(int id,Action action,string? caption = null)
    {
        var item = template.Items.First(i => i.Id == id);
        var button = Place(item.Rect,new Button { Text = caption ?? item.Caption, ClipText = true });
        button.Pressed += action;
        return button;
    }

    internal static bool HighlightsText(Control control) => control.GetThemeConstant("highlight_text","DialogInk") != 0;

    internal static void StyleButtonInk(Button button)
    {
        button.ThemeTypeVariation = button is CheckBox ? "PaperCheckBox" : "PaperButton";
        button.Draw += () =>
        {
            if (button.Text.Length == 0 || (!button.Disabled && !HighlightsText(button))) return;
            string state = button.GetDrawMode() switch
            {
                BaseButton.DrawMode.Pressed => "pressed",
                BaseButton.DrawMode.Hover => "hover",
                BaseButton.DrawMode.HoverPressed => "hover_pressed",
                BaseButton.DrawMode.Disabled => "disabled",
                _ => "normal"
            };
            var style = button.GetThemeStylebox(state);
            var inset = style.GetOffset();
            var available = button.Size-style.GetMinimumSize();
            if (button is CheckBox)
            {
                // The original reserves 13 px for the choice mark and 5 px before the caption.
                inset.X += 18;
                available.X -= 18;
            }
            if (available.X < 1) return;
            var font = button.GetThemeFont("font");
            int size = button.GetThemeFontSize("font_size");
            using var text = new TextParagraph
            {
                Alignment = button.Alignment,
                Width = Mathf.Ceil(available.X),
                TextOverrunBehavior = button.ClipText ? TextServer.OverrunBehavior.TrimChar : button.TextOverrunBehavior,
                BreakFlags = TextServer.LineBreakFlag.Mandatory | (button.AutowrapMode switch
                {
                    TextServer.AutowrapMode.Arbitrary => TextServer.LineBreakFlag.GraphemeBound,
                    TextServer.AutowrapMode.Word => TextServer.LineBreakFlag.WordBound,
                    TextServer.AutowrapMode.WordSmart => TextServer.LineBreakFlag.WordBound | TextServer.LineBreakFlag.Adaptive,
                    _ => 0
                })
            };
            text.AddString(button.Text,font,size,button.Language);
            if (button.Alignment == HorizontalAlignment.Center) inset.X += (available.X-text.Width)/2;
            inset.Y += (available.Y-text.GetSize().Y)/2;
            var canvas = button.GetCanvasItem();
            text.Draw(canvas,inset+Vector2.One,Colors.White);
            text.Draw(canvas,inset,button.Disabled ? DisabledText : Colors.Black);
        };
    }

    internal void Frame(DialogRect bounds,string title = "") =>
        StyleFrame(Place(bounds,new Control { MouseFilter = MouseFilterEnum.Ignore }),title);

    internal static void StyleFrame(Control frame,string title)
    {
        frame.Draw += () =>
        {
            float top = title.Length == 0 ? 0 : 8;
            var end = frame.Size-Vector2.One;
            var color = Color.Color8(163,163,163);
            frame.DrawPolyline([new(0,top),new(0,end.Y),end,new(end.X,top)],color);
            float start = 0;
            if (title.Length > 0)
            {
                frame.DrawLine(new(0,top),new(6,top),color);
                var font = frame.GetThemeDefaultFont();
                int size = frame.GetThemeDefaultFontSize();
                frame.DrawString(font,new(8,font.GetAscent(size)),title,fontSize:size,modulate:Colors.Black);
                start = 10+font.GetStringSize(title,fontSize:size).X;
            }
            if (start < end.X) frame.DrawLine(new(start,top),new(end.X,top),color);
        };
    }

    internal Control MeterBar(BattleChromeArt chrome,int id,int maximum,int tile,Func<int> readValue,int? baseline,bool recessed = false)
        => Place(Bounds(id),CreateMeterBar(chrome,tile,() => (readValue(),maximum),baseline,recessed));

    private static float MeterFill(float width,int value,int maximum) =>
        Mathf.Floor(width*Math.Clamp(value,0,maximum)/Math.Max(1,maximum));

    private static Control CreateMeterBar(BattleChromeArt chrome,int tile,Func<(int Value,int Maximum)> read,
        int? baseline,bool recessed = false)
    {
        var control = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
        control.Draw += () =>
        {
            var (value,maximum) = read();
            var track = new Rect2(Vector2.Zero,control.Size);
            if (recessed)
            {
                var shadow = new Color("a0a0a0");
                var size = track.Size;
                control.DrawRect(new(0,0,size.X,1),shadow);
                control.DrawRect(new(0,0,1,size.Y),shadow);
                control.DrawRect(new(1,size.Y-1,size.X-1,1),Colors.White);
                control.DrawRect(new(size.X-1,1,1,size.Y-1),Colors.White);
                track = track.Grow(-1);
            }
            else control.DrawRect(track,new Color(1,1,1,0.55f));
            if (baseline is int other && other != value)
            {
                var secondary = chrome.Bars[value < other ? 0 : 4];
                float width = MeterFill(track.Size.X,Math.Max(other,value),maximum);
                control.DrawTextureRect(secondary,new(track.Position,new(width,track.Size.Y)),false);
            }
            float fill = MeterFill(track.Size.X,Math.Min(value,baseline ?? value),maximum);
            if (fill > 0) control.DrawTextureRect(chrome.Bars[tile],new(track.Position,new(fill,track.Size.Y)),false);
        };
        return control;
    }

    internal void Meter(BattleChromeArt chrome,int id,int value,int maximum,int tile,int? baseline = null,bool showNumber = true)
    {
        if (!showNumber)
        {
            MeterBar(chrome,id,maximum,tile,() => value,baseline);
            return;
        }
        Place(Bounds(id),CreateMeter(chrome,tile,out var update,baseline,experience:tile == 5 && id is 1381 or 1422 or 1423));
        update(value,maximum);
    }

    internal static Control CreateMeter(BattleChromeArt chrome,int tile,out Action<int,int> update,
        int? baseline = null,bool experience = false)
    {
        int value = 0, maximum = 100;
        var bar = CreateMeterBar(chrome,tile,() => (value,maximum),baseline);
        static Label Number() => new() { HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,ClipText = true,MouseFilter = MouseFilterEnum.Ignore };
        var number = Number();
        bar.AddChild(number);
        number.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        Label? lit = null;
        Control? clip = null;
        if (tile is 2 or 5 or 3)
        {
            // 0x46146F uses contrasting ink inside the filled region.
            clip = new Control { ClipContents = true,MouseFilter = Control.MouseFilterEnum.Ignore };
            lit = Number();
            lit.AddThemeColorOverride("font_color",Colors.White);
            bar.AddChild(clip);
            clip.AddChild(lit);
        }
        void SizeCaption()
        {
            if (clip == null || lit == null) return;
            float filled = MeterFill(bar.Size.X,Math.Min(value,baseline ?? value),maximum);
            clip.Size = new(filled,bar.Size.Y);
            lit.Size = bar.Size;
        }
        bar.Resized += SizeCaption;
        bar.Ready += SizeCaption;
        update = (current,limit) =>
        {
            (value,maximum) = (current,limit);
            number.Text = experience && value == 255 ? "MAX" : baseline.HasValue ? $"{value}/{baseline}" :
                maximum == 800 ? value.ToString() : $"{value}/{maximum}";
            if (lit != null) lit.Text = number.Text;
            SizeCaption();
            bar.QueueRedraw();
        };
        return bar;
    }

    internal static Control AddEquipmentTitleHighlight(Label title)
    {
        var highlight = new Control { Visible = false,ShowBehindParent = true,MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureRepeat = CanvasItem.TextureRepeatEnum.Enabled };
        title.AddChild(highlight);
        highlight.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        highlight.Draw += () =>
        {
            var rect = new Rect2(Vector2.Zero,highlight.Size);
            if (title.HasThemeIcon("selection_pattern","OfficerEquipment"))
                highlight.DrawTextureRectRegion(title.GetThemeIcon("selection_pattern","OfficerEquipment"),rect,
                    new Rect2(highlight.GlobalPosition,rect.Size),Colors.White,false,false);
            else
                highlight.DrawRect(rect,title.GetThemeColor("selection","OfficerEquipment"));
        };
        return highlight;
    }

    internal void SetUpWindow(Window window,Theme theme,string? title = null,bool useTemplateFont = true,
        Window? centerOnFrame = null,Action? populate = null,bool center = true)
    {
        window.Title = title ?? template.Title;
        if (useTemplateFont && (template.Font != "微软雅黑" || template.PointSize != 9))
        {
            theme = (Theme)theme.Duplicate(false);
            theme.DefaultFont = new SystemFont { FontNames = [template.Font,"Microsoft YaHei","Noto Sans CJK SC"] };
            theme.DefaultFontSize = Mathf.RoundToInt(template.PointSize*96f/72);
        }
        window.Theme = theme;
        var panel = new Panel { CustomMinimumSize = Size };
        FrameWindow(window,panel,center:center,centerOnFrame:centerOnFrame);
        panel.AddChild(this);
        populate?.Invoke();
        panel.CustomMinimumSize = Size;
        window.ContentScaleSize = (Vector2I)Size + new Vector2I(2*FrameBorder,TitleBarHeight+2*FrameBorder);
    }

    internal static PanelContainer FrameWindow(Window window,Control content,bool center,bool clipTitle = true,
        Window? centerOnFrame = null)
    {
        window.ForceNative = true;
        window.Borderless = true;
        window.Transparent = true;
        window.TransparentBg = true;
        window.Transient = true;
        window.Unresizable = true;
        window.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        var frame = new PanelContainer { ClipChildren = ClipChildrenMode.AndDraw };
        var border = new StyleBoxFlat { BgColor = new Color("f4f4f4"), BorderColor = new Color("a0a0a0") };
        border.SetBorderWidthAll(FrameBorder);
        border.SetCornerRadiusAll(FrameRadius);
        foreach (Side side in Enum.GetValues<Side>()) border.SetContentMargin(side,FrameBorder);
        frame.AddThemeStyleboxOverride("panel",border);
        window.AddChild(frame);
        frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var contents = new VBoxContainer();
        contents.AddThemeConstantOverride("separation",0);
        frame.AddChild(contents);
        contents.AddChild(CreateTitleBar(window,clipTitle));
        content.SizeFlagsVertical = SizeFlags.ExpandFill;
        contents.AddChild(content);
        window.FollowOwnerScale(center,centerOnFrame);
        return frame;
    }

    private static Control CreateTitleBar(Window window,bool clipTitle)
    {
        var titleBar = new MarginContainer { Name = "TitleBar", CustomMinimumSize = new(0,TitleBarHeight),
            MouseFilter = MouseFilterEnum.Stop };
        titleBar.AddThemeConstantOverride("margin_left",3);
        titleBar.GuiInput += input =>
        {
            if (input is not InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true }) return;
            titleBar.AcceptEvent();
            window.StartDrag();
        };
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        titleBar.AddChild(row);
        var label = new Label { Text = window.Title, ClipText = clipTitle,
            TextOverrunBehavior = clipTitle ? TextServer.OverrunBehavior.TrimEllipsis : TextServer.OverrunBehavior.NoTrimming,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center, MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(label);
        label.AddThemeColorOverride("font_color",Colors.DimGray);
        window.FocusEntered += () => label.AddThemeColorOverride("font_color",Colors.Black);
        window.FocusExited += () => label.AddThemeColorOverride("font_color",Colors.DimGray);

        var close = new Button { Name = "CloseButton", Text = "×", AccessibilityName = "关闭",
            FocusMode = FocusModeEnum.None, CustomMinimumSize = new(38,0) };
        close.AddThemeFontSizeOverride("font_size",16);
        close.AddThemeStyleboxOverride("normal",new StyleBoxEmpty());
        close.AddThemeStyleboxOverride("hover",new StyleBoxFlat { BgColor = new Color("c42b1c") });
        var pressed = new StyleBoxFlat { BgColor = new Color("a52317") };
        close.AddThemeStyleboxOverride("pressed",pressed);
        close.AddThemeStyleboxOverride("hover_pressed",pressed);
        close.AddThemeColorOverride("font_hover_color",Colors.White);
        close.AddThemeColorOverride("font_pressed_color",Colors.White);
        close.AddThemeColorOverride("font_hover_pressed_color",Colors.White);
        close.Pressed += () => window.EmitSignal(Window.SignalName.CloseRequested);
        row.AddChild(close);
        return titleBar;
    }

    // Template buttons reserve 13 pixels for the mark and start the caption at pixel 18 (0x4719B4).
    private static Texture2D ChoiceMark(bool radio,bool check,bool disabled)
    {
        using var mark = Image.CreateEmpty(13,13,false,Image.Format.Rgba8);
        var ink = disabled ? Color.Color8(143,143,143) : Color.Color8(28,28,28);
        var face = disabled ? Color.Color8(238,238,236) : Colors.White;
        for (int y=0;y<13;y++)
        for (int x=0;x<13;x++)
        {
            var p = new Vector2(x-6,y-6);
            float distance = radio ? p.Length() : Mathf.Max(Mathf.Abs(p.X),Mathf.Abs(p.Y));
            var rim = x+y < 12 ? Color.Color8(116,116,116) : Color.Color8(180,180,180);
            var color = face.Lerp(rim,Mathf.Clamp(distance-4.7f,0,1));
            if (check)
            {
                float coverage;
                if (radio) coverage = Mathf.Clamp(3.4f-distance,0,1);
                else
                {
                    var a = Geometry2D.GetClosestPointToSegment(p,new(-3,0),new(-1,2));
                    var b = Geometry2D.GetClosestPointToSegment(p,new(-1,2),new(3,-3));
                    coverage = Mathf.Clamp(1.35f-Mathf.Min(p.DistanceTo(a),p.DistanceTo(b)),0,1);
                }
                color = color.Lerp(ink,coverage);
            }
            color.A = Mathf.Clamp(6.45f-distance,0,1);
            mark.SetPixel(x,y,color);
        }
        return ImageTexture.CreateFromImage(mark);
    }

    internal static readonly Color ReportRowShade = new(0,0,0,0.16f);
    internal static readonly Color ReportDarkRed = new("800000");

    internal static void FitReportColumns(Tree tree,float width,int[] weights)
    {
        // Keep a scrollbar gutter when the list switches between short and long sets of rows.
        var scroll = tree.GetChildren(includeInternal:true).OfType<VScrollBar>().FirstOrDefault();
        int available = (int)width-2-Mathf.CeilToInt(scroll?.GetCombinedMinimumSize().X ?? 0);
        if (available <= 0) return;
        int total = weights.Sum(), remaining = available;
        for (int i=weights.Length-1;i>=0;i--)
        {
            int next = i == 0 ? remaining : Mathf.RoundToInt(available*(float)weights[i]/total);
            tree.SetColumnCustomMinimumWidth(i,next);
            remaining -= next;
        }
    }

    internal static void StyleReport(Tree tree,bool trackPointer = true)
    {
        if (trackPointer) TrackReportPointer(tree);
        else tree.AutoTooltip = false;
        tree.AddThemeStyleboxOverride("panel",new StyleBoxEmpty());
        tree.AddThemeConstantOverride("h_separation",3);
        tree.AddThemeConstantOverride("item_margin",3);
        tree.AddThemeConstantOverride("v_separation",1);
        tree.Draw += () =>
        {
            float x = -tree.GetScroll().X;
            for (int i=0;i<tree.Columns;i++)
            {
                x += tree.GetColumnWidth(i);
                tree.DrawLine(new(x-1,0),new(x-1,tree.Size.Y),new Color(0.3f,0.3f,0.3f,0.4f));
            }
            tree.DrawRect(new(Vector2.Zero,tree.Size),Colors.DarkGray,false);
        };
    }

    internal static TreeItem AddReportRow(TreeItem parent,int? stripeIndex = null)
    {
        var row = parent.CreateChild();
        var tree = parent.GetTree();
        bool shaded = ((stripeIndex ?? row.GetIndex()) & 1) != 0;
        for (int column=0;column<tree.Columns;column++)
        {
            if (shaded) row.SetCustomBgColor(column,ReportRowShade);
            StyleListCellInk(tree,row,column);
        }
        return row;
    }

    internal static void SetReportSortKeys(TreeItem row,params int[] keys) => row.SetMeta("report_sort_keys",keys);

    // Keys increase in the column's natural order. The native header reverses only consecutive clicks.
    internal static Action BindReportSort(Tree tree,int lastColumn = -1)
    {
        int sortColumn = -1;
        bool reverse = false;
        void SortRows()
        {
            if (sortColumn < 0 || tree.GetRoot() is not {} root) return;
            int Key(TreeItem row) => row.GetMeta("report_sort_keys").AsInt32Array()[sortColumn];
            var children = root.GetChildren();
            var rows = (reverse ? children.OrderByDescending(Key) : children.OrderBy(Key)).ToArray();
            for (int i=0;i<rows.Length;i++)
            {
                if (i > 0) rows[i].MoveAfter(rows[i-1]);
                for (int cell=0;cell<tree.Columns;cell++)
                    if ((i & 1) != 0) rows[i].SetCustomBgColor(cell,ReportRowShade);
                    else rows[i].ClearCustomBgColor(cell);
            }
        }
        tree.ColumnTitleClicked += (column,button) =>
        {
            if (button != (long)MouseButton.Left) return;
            sortColumn = (int)column;
            reverse = sortColumn == lastColumn;
            lastColumn = reverse ? -1 : sortColumn;
            SortRows();
        };
        return SortRows;
    }

    internal static void StyleListCellInk(Tree tree,TreeItem row,int column,Color? unselectedInk = null,
        bool allowHighlight = true)
    {
        row.SetCellMode(column,TreeItem.TreeCellMode.Custom);
        // A TreeItem color override also applies while selected, so draw the foreground here when it depends on selection.
        if (unselectedInk.HasValue) row.SetCustomColor(column,Colors.Transparent);
        row.SetCustomDrawCallback(column,Callable.From<TreeItem,Rect2>((item,rect) =>
        {
            string caption = item.GetText(column);
            if (caption.Length == 0) return;
            bool selected = item.IsSelected(column);
            var ink = unselectedInk ?? item.GetCustomColor(column);
            if (selected && unselectedInk.HasValue) ink = tree.GetThemeColor("font_selected_color");
            bool highlight = allowHighlight && (ink == Colors.Gray || (unselectedInk.HasValue && !item.IsSelectable(column)) ||
                (HighlightsText(tree) && ink != Colors.White && (ink != Colors.Black || !selected)));
            if (!highlight && !unselectedInk.HasValue) return;

            float iconWidth = 0;
            if (item.GetIcon(column) is {} icon)
            {
                var region = item.GetIconRegion(column);
                int limit = item.GetIconMaxWidth(column);
                iconWidth = region.HasArea() ? region.Size.X : icon.GetWidth();
                if (limit > 0) iconWidth = Math.Min(iconWidth,limit);
                iconWidth += tree.GetThemeConstant("icon_h_separation");
            }
            if (iconWidth >= rect.Size.X) return;
            var font = item.GetCustomFont(column) ?? tree.GetThemeFont("font");
            int size = item.GetCustomFontSize(column);
            if (size <= 0) size = tree.GetThemeFontSize("font_size");
            using var text = new TextLine { Width = rect.Size.X-iconWidth,TextOverrunBehavior = item.GetTextOverrunBehavior(column) };
            text.AddString(caption,font,size);
            var textSize = text.GetSize();
            var emptyWidth = Math.Max(0,text.Width-textSize.X);
            float alignment = item.GetTextAlignment(column) switch
            {
                HorizontalAlignment.Center => Mathf.Floor(emptyWidth/2),
                HorizontalAlignment.Right => emptyWidth,
                _ => 0
            };
            var position = rect.Position+new Vector2(iconWidth+alignment,Mathf.Floor((rect.Size.Y-textSize.Y)/2));
            // Godot draws the normal foreground and icon after this callback.
            var canvas = tree.GetCustomDrawingCanvasItem();
            if (highlight) text.Draw(canvas,position+Vector2.One,Colors.White);
            if (unselectedInk.HasValue) text.Draw(canvas,position,ink);
        }));
    }

    internal static void TrackReportPointer(Tree list)
    {
        list.AutoTooltip = false;
        list.GuiInput += ev =>
        {
            if (ev is not InputEventMouseMotion motion) return;
            var row = list.GetItemAtPosition(motion.Position);
            if (row == null || !row.IsSelectable(0)) list.DeselectAll();
            else if (!row.IsSelected(0)) row.Select(0);
        };
        list.MouseExited += list.DeselectAll;
    }

    // A click activates the row under the release. Keyboard activation uses the focused row.
    internal static void BindReportRows(Tree list,Action<TreeItem,MouseButton> activate)
    {
        MouseButton held = MouseButton.None;
        list.GuiInput += ev =>
        {
            if (ev is not InputEventMouseButton click || click.ButtonIndex is not (MouseButton.Left or MouseButton.Right)) return;
            var item = list.GetItemAtPosition(click.Position);
            if (click.Pressed)
            {
                held = item != null && item.IsSelectable(0) ? click.ButtonIndex : MouseButton.None;
                return;
            }
            bool release = held == click.ButtonIndex;
            held = MouseButton.None;
            if (release && item != null && item.IsSelectable(0))
            {
                list.AcceptEvent();
                activate(item,click.ButtonIndex);
            }
        };
        list.FocusExited += () => held = MouseButton.None;
        list.ItemActivated += () =>
        {
            if (!Input.IsMouseButtonPressed(MouseButton.Left) && list.GetSelected() is {} item)
                activate(item,MouseButton.Left);
        };
    }

    internal static void StyleMenuPopup(PopupMenu popup)
    {
        popup.AddThemeStyleboxOverride("panel",new StyleBoxFlat { BgColor=Color.Color8(240,240,240), BorderColor=Colors.Gray,
            BorderWidthLeft=1, BorderWidthTop=1, BorderWidthBottom=1, BorderWidthRight=1,
            ContentMarginLeft=2,ContentMarginTop=2,ContentMarginBottom=2,ContentMarginRight=2 });
        popup.AddThemeColorOverride("font_color",Colors.Black);
        popup.AddThemeColorOverride("font_disabled_color",Colors.Gray);
        popup.AddThemeFontSizeOverride("font_size",14);
    }

    internal static Theme PaperTheme(StoryGraphics graphics,int skin)
    {
        var theme = new Theme { DefaultFontSize = 12, DefaultFont = new SystemFont {
            FontNames = ["Microsoft YaHei","微软雅黑","Noto Sans CJK SC"] } };
        var surfaceColor = new Color("f0f0f0");
        var selection = new Color("0078d7");
        var selectedText = Colors.White;
        StyleBox surface = new StyleBoxFlat { BgColor = surfaceColor };
        theme.SetColor("selection","OfficerEquipment",selection);
        theme.SetColor("selection_text","OfficerEquipment",selectedText);
        theme.SetColor("disabled_text","OfficerEquipment",DisabledText);
        theme.SetColor("disabled_shadow","OfficerEquipment",Colors.White);
        if (graphics.DialogPattern(skin,[(byte)selection.R8,(byte)selection.G8,(byte)selection.B8]) is {} selectedPattern)
        {
            using var image = Image.CreateFromData(48,48,false,Image.Format.Rgb8,selectedPattern);
            theme.SetIcon("selection_pattern","OfficerEquipment",ImageTexture.CreateFromImage(image));
        }
        if (graphics.DialogPattern(skin) is {} pattern)
        {
            using var image = Image.CreateFromData(48,48,false,Image.Format.L8,pattern);
            surface = new StyleBoxTexture { Texture = ImageTexture.CreateFromImage(image),
                AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Tile, AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Tile };
        }
        theme.SetStylebox("panel","Panel",surface);
        var dialogSurface = (StyleBox)surface.Duplicate();
        foreach (Side side in Enum.GetValues<Side>()) dialogSurface.SetContentMargin(side,7);
        theme.SetStylebox("panel","AcceptDialog",dialogSurface);
        theme.SetStylebox("panel","TabContainer",dialogSurface);
        theme.SetStylebox("normal","RichTextLabel",surface);
        theme.SetStylebox("panel","Tree",new StyleBoxEmpty());
        SaveListStyle.Configure(theme,graphics,skin);
        theme.SetColor("font_color","Label",Colors.Black);
        theme.SetColor("default_color","RichTextLabel",Colors.Black);
        theme.SetColor("font_color","Tree",Colors.Black);
        theme.SetColor("title_button_color","Tree",Colors.Black);
        var selectedRow = new StyleBoxFlat { BgColor = selection };
        foreach (string key in new[]{"selected","selected_focus","hovered_selected","hovered_selected_focus"})
            theme.SetStylebox(key,"Tree",selectedRow);
        theme.SetStylebox("hovered","Tree",new StyleBoxEmpty());
        theme.SetStylebox("hovered_dimmed","Tree",new StyleBoxEmpty());
        theme.SetColor("font_hovered_color","Tree",Colors.Black);
        theme.SetColor("font_hovered_dimmed_color","Tree",Colors.DimGray);
        theme.SetColor("font_selected_color","Tree",selectedText);
        theme.SetColor("font_hovered_selected_color","Tree",selectedText);

        var tip = new StyleBoxFlat { BgColor = new Color("ffffe1"),BorderColor = Colors.DimGray,
            ContentMarginLeft = 5,ContentMarginRight = 5,ContentMarginTop = 2,ContentMarginBottom = 2 };
        tip.SetBorderWidthAll(1);
        theme.SetStylebox("panel","TooltipPanel",tip);
        theme.SetColor("font_color","TooltipLabel",Colors.Black);
        theme.SetColor("font_shadow_color","TooltipLabel",Colors.Transparent);
        theme.SetConstant("outline_size","TooltipLabel",0);
        theme.SetFontSize("font_size","TooltipLabel",12);

        foreach (bool radio in new[]{false,true})
        foreach (bool check in new[]{false,true})
        foreach (bool disabled in new[]{false,true})
        {
            string icon = (radio ? "radio_" : "")+(check ? "checked" : "unchecked")+(disabled ? "_disabled" : "");
            theme.SetIcon(icon,"CheckBox",ChoiceMark(radio,check,disabled));
        }
        theme.SetConstant("h_separation","CheckBox",5);
        theme.SetColor("checkbox_checked_color","CheckBox",Colors.White);
        theme.SetColor("checkbox_unchecked_color","CheckBox",Colors.White);
        StyleBoxFlat VolumeTrack(string color)
        {
            var track = new StyleBoxFlat { BgColor = new Color(color),ContentMarginTop = 2,ContentMarginBottom = 2 };
            track.SetCornerRadiusAll(2);
            return track;
        }
        theme.SetStylebox("slider","HSlider",VolumeTrack("c1b5a9"));
        theme.SetStylebox("grabber_area","HSlider",VolumeTrack("884a32"));
        theme.SetStylebox("grabber_area_highlight","HSlider",VolumeTrack("b15a35"));
        theme.SetIcon("grabber","HSlider",theme.GetIcon("radio_checked","CheckBox"));
        theme.SetIcon("grabber_highlight","HSlider",theme.GetIcon("radio_checked","CheckBox"));
        foreach (string type in new[]{"Button","CheckBox","CheckButton","OptionButton","TabBar","TabContainer"})
        {
            foreach (string state in new[]{"font_color","font_focus_color","font_hover_color","font_pressed_color","font_hover_pressed_color","font_selected_color","font_unselected_color","font_outline_color"})
                theme.SetColor(state,type,Colors.Black);
            theme.SetColor("font_disabled_color",type,Colors.Gray);
        }
        theme.SetConstant("highlight_text","DialogInk",skin == 1 ? 1 : 0);
        foreach (var (variation,type) in new[]{ ("PaperButton","Button"), ("PaperCheckBox","CheckBox") })
        {
            theme.SetTypeVariation(variation,type);
            theme.SetColor("font_disabled_color",variation,Colors.Transparent);
            if (skin == 1)
                foreach (string key in new[]{ "font_color","font_focus_color","font_hover_color","font_pressed_color","font_hover_pressed_color" })
                    theme.SetColor(key,variation,Colors.Transparent);
        }
        theme.SetColor("font_hovered_color","TabBar",Colors.Black);
        theme.SetColor("font_hovered_color","TabContainer",Colors.Black);
        var raised = new StyleBoxFlat { BgColor = new Color(1,1,1,0.18f), BorderColor = Colors.Gray,
            BorderWidthBottom = 2, BorderWidthRight = 2, ContentMarginLeft = 2, ContentMarginTop = 0,
            ContentMarginRight = 2, ContentMarginBottom = 0 };
        var down = (StyleBoxFlat)raised.Duplicate();
        down.BorderWidthTop = down.BorderWidthLeft = 1;
        down.BorderWidthBottom = down.BorderWidthRight = 0;
        down.ContentMarginLeft = 3;
        down.ContentMarginRight = 1;
        down.ContentMarginTop = 2;
        down.ContentMarginBottom = 0;
        var hot = (StyleBoxFlat)raised.Duplicate();
        hot.BorderColor = Colors.DimGray;
        hot.BgColor = new Color(1,1,1,0.28f);
        foreach (string type in new[]{"Button","OptionButton"})
        {
            theme.SetStylebox("normal",type,raised);
            theme.SetStylebox("disabled",type,raised);
            theme.SetStylebox("hover",type,hot);
            theme.SetStylebox("pressed",type,down);
            theme.SetStylebox("hover_pressed",type,down);
        }
        var tabDown = (StyleBoxFlat)down.Duplicate();
        foreach (Side side in Enum.GetValues<Side>()) tabDown.SetContentMargin(side,raised.GetMargin(side));
        foreach (string state in new[]{"tab_selected","tab_unselected","tab_hovered","tab_disabled"})
            theme.SetStylebox(state,"TabContainer",state == "tab_selected" ? tabDown : raised);
        var focus = new StyleBoxFlat { DrawCenter = false,BorderColor = selection };
        focus.SetBorderWidthAll(1);
        foreach (string type in new[]{"Button","CheckBox","OptionButton","Tree","HSlider"})
            theme.SetStylebox("focus",type,focus);

        var menuPanel = new StyleBoxFlat { BgColor = surfaceColor,BorderColor = Colors.Gray,
            ContentMarginLeft = 2,ContentMarginRight = 2,ContentMarginTop = 2,ContentMarginBottom = 2 };
        menuPanel.SetBorderWidthAll(1);
        theme.SetStylebox("panel","PopupMenu",menuPanel);
        theme.SetStylebox("hover","PopupMenu",selectedRow);
        theme.SetColor("font_color","PopupMenu",Colors.Black);
        theme.SetColor("font_hover_color","PopupMenu",selectedText);
        theme.SetColor("font_disabled_color","PopupMenu",Colors.Gray);
        DialogComboBox.Style(theme,selection,selectedText);
        theme.SetStylebox("title_button_normal","Tree",raised);
        theme.SetStylebox("title_button_hover","Tree",hot);
        theme.SetStylebox("title_button_pressed","Tree",down);
        foreach (string state in new[]{"normal","hover","pressed","hover_pressed","disabled"})
            theme.SetStylebox(state,"CheckBox",new StyleBoxEmpty());
        theme.SetConstant("v_separation","Tree",0);
        theme.SetConstant("line_spacing","Label",0);
        theme.SetConstant("scroll_border","Tree",0);
        return theme;
    }
}
