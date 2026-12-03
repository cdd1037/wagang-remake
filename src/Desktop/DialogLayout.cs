using System;
using System.Linq;
using System.Runtime.InteropServices;
using Godot;
using Wagang.Original;

namespace Wagang.Desktop;

// Win32 dialog units at 96 DPI for the shipped 9 pt Microsoft YaHei templates.
// Keep layout in logical pixels. The native window handles monitor scaling.
internal partial class DialogLayout : Control
{
    private readonly DialogTemplate template;
    internal static readonly Vector2 Unit = new(7f/4,17f/8);
    private static Vector2 Pixels(int x,int y) => (new Vector2(x,y)*Unit).Round();
    internal DialogLayout(DialogTemplate template,bool decorate = true)
    {
        this.template = template;
        Size = Pixels(template.Rect.Width,template.Rect.Height);
        TextureFilter = TextureFilterEnum.Nearest;
        MouseFilter = MouseFilterEnum.Ignore;
        if (!decorate) return;
        foreach (var item in template.Items.Where(i => i.Id is 65535 or -1))
        {
            if (item.Class == "#128" && (item.Style & 15) == 7) Frame(item.Rect,item.Caption);
            else if (item.Class == "#130" && (item.Style & 31) == 18) Frame(item.Rect);
            else if (item.Class == "#130" && item.Caption.Length > 0 && !item.Caption.StartsWith('#'))
                TextAt(item.Rect,item.Caption,align:(item.Style & 3) == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Left);
        }
    }

    internal DialogItem Item(int id) => template.Items.First(i => i.Id == id);
    internal DialogRect Bounds(int id) => Item(id).Rect;
    private static Rect2 PixelRect(DialogRect r) =>
        new(Pixels(r.X,r.Y),Pixels(r.X+r.Width,r.Y+r.Height)-Pixels(r.X,r.Y));

    internal T Place<T>(DialogRect bounds,T child) where T : Control
    {
        var r = PixelRect(bounds);
        AddChild(child);
        child.Position = r.Position;
        child.Size = r.Size;
        return child;
    }

    internal Label TextAt(DialogRect r,string caption,bool wrap = false,HorizontalAlignment align = HorizontalAlignment.Left)
    {
        return Place(r,new Label { Text = caption, ClipText = true, HorizontalAlignment = align,
            VerticalAlignment = wrap ? VerticalAlignment.Top : VerticalAlignment.Center,
            AutowrapMode = wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off });
    }

    internal Label Text(int id,string text,bool wrap = false,HorizontalAlignment align = HorizontalAlignment.Left) =>
        TextAt(Bounds(id),text,wrap,align);

    internal void Picture(int id,Texture2D? texture)
    {
        Place(Bounds(id),new TextureRect { Texture = texture, MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepCentered });
    }

    internal Button Button(int id,Action action,string? caption = null)
    {
        var item = template.Items.First(i => i.Id == id);
        var button = Place(item.Rect,new Button { Text = caption ?? item.Caption, ClipText = true });
        button.Pressed += action;
        return button;
    }

    internal void Frame(DialogRect bounds,string title = "")
    {
        var frame = Place(bounds,new Control { MouseFilter = MouseFilterEnum.Ignore });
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
                var font = GetThemeDefaultFont();
                int size = GetThemeDefaultFontSize();
                frame.DrawString(font,new(8,font.GetAscent(size)),title,fontSize:size,modulate:Colors.Black);
                start = 10+font.GetStringSize(title,fontSize:size).X;
            }
            if (start < end.X) frame.DrawLine(new(start,top),new(end.X,top),color);
        };
    }

    internal void Meter(BattleChromeArt chrome,int id,int value,int maximum,int tile,int? baseline = null,bool showNumber = true)
    {
        var bounds = Bounds(id);
        var control = Place(bounds,new Control { MouseFilter = Control.MouseFilterEnum.Ignore });
        string caption = tile == 5 && value == 255 && id is 1381 or 1422 or 1423 ? "MAX" :
            baseline.HasValue ? $"{value}/{baseline}" : maximum == 800 ? value.ToString() : $"{value}/{maximum}";
        control.Draw += () =>
        {
            float Width(int v) => Mathf.Floor(control.Size.X*Math.Clamp(v,0,maximum)/Math.Max(1,maximum));
            control.DrawRect(new(Vector2.Zero,control.Size),new Color(1,1,1,0.55f));
            if (baseline is int other && other != value)
            {
                var secondary = chrome.Bars[value < other ? 0 : 4];
                control.DrawTextureRect(secondary,new(Vector2.Zero,new(Width(Math.Max(other,value)),control.Size.Y)),false);
            }
            float fill = Width(Math.Min(value,baseline ?? value));
            if (fill > 0) control.DrawTextureRect(chrome.Bars[tile],new(Vector2.Zero,new(fill,control.Size.Y)),false);
        };
        if (!showNumber) return;
        var number = Text(id,caption,align:HorizontalAlignment.Right);
        if (tile is 2 or 5 or 3)
        {
            // 0x46146F draws the same right-aligned number in contrasting ink inside the filled region.
            var clip = Place(bounds,new Control { ClipContents = true, MouseFilter = Control.MouseFilterEnum.Ignore });
            clip.Size = new(Mathf.Floor(control.Size.X*Math.Clamp(Math.Min(value,baseline ?? value),0,maximum)/Math.Max(1,maximum)),control.Size.Y);
            var lit = new Label { Text = caption, Size = number.Size, HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center, ClipText = true };
            lit.AddThemeColorOverride("font_color",Colors.White);
            clip.AddChild(lit);
        }
    }

    internal void SetUpWindow(Window window,Theme theme,string? title = null)
    {
        window.Title = title ?? template.Title;
        NativeDialogCaption.Bind(window);
        if (template.Font != "微软雅黑" || template.PointSize != 9)
        {
            theme = (Theme)theme.Duplicate(false);
            theme.DefaultFont = new SystemFont { FontNames = [template.Font,"Microsoft YaHei","Noto Sans CJK SC"] };
            theme.DefaultFontSize = Mathf.RoundToInt(template.PointSize*96f/72);
        }
        window.Theme = theme;
        window.ForceNative = true;
        window.Transient = true;
        window.Unresizable = true;
        window.ContentScaleMode = Window.ContentScaleModeEnum.CanvasItems;
        window.ContentScaleSize = (Vector2I)Size;
        var panel = new Panel();
        window.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        panel.AddChild(this);
        var parent = window.GetParent().GetWindow();
        FitWindow(window,Mathf.Max(1, OS.GetName() == "Windows" ? DisplayServer.ScreenGetDpi(parent.CurrentScreen)/96f :
            DisplayServer.ScreenGetScale(parent.CurrentScreen)),parent.CurrentScreen);
    }

    internal static void FitWindow(Window window,float dpi,int? screen = null)
    {
        Vector2 size = window.ContentScaleSize;
        var work = DisplayServer.ScreenGetUsableRect(screen ?? window.CurrentScreen).Size;
        float scale = Mathf.Min(dpi, Mathf.Min((work.X-12)/size.X,(work.Y-40)/size.Y));
        var target = (Vector2I)(size*Mathf.Max(0.1f,scale)).Round();
        if (window.Size != target) window.Size = target;
    }

    [DllImport("user32.dll",ExactSpelling = true)]
    private static extern uint GetSysColor(int index);

    private static Color SystemColor(int index,Color fallback)
    {
        if (!OperatingSystem.IsWindows()) return fallback;
        uint rgb = GetSysColor(index);
        return Color.Color8((byte)rgb,(byte)(rgb >> 8),(byte)(rgb >> 16));
    }

    internal static Theme PaperTheme(OfficerRecords records,int skin)
    {
        var theme = new Theme { DefaultFontSize = 12, DefaultFont = new SystemFont {
            FontNames = ["Microsoft YaHei","微软雅黑","Noto Sans CJK SC"] } };
        StyleBox surface = new StyleBoxFlat { BgColor = Color.Color8(240,240,240) };
        var selection = SystemColor(13,Color.Color8(0,120,215));
        theme.SetColor("selection","OfficerEquipment",selection);
        theme.SetColor("selection_text","OfficerEquipment",SystemColor(14,Colors.White));
        theme.SetColor("disabled_text","OfficerEquipment",SystemColor(16,Colors.Gray));
        theme.SetColor("disabled_shadow","OfficerEquipment",SystemColor(20,Colors.White));
        if (records.DialogPattern(skin,[(byte)selection.R8,(byte)selection.G8,(byte)selection.B8]) is {} selectedPattern)
        {
            using var image = Image.CreateFromData(48,48,false,Image.Format.Rgb8,selectedPattern);
            theme.SetIcon("selection_pattern","OfficerEquipment",ImageTexture.CreateFromImage(image));
        }
        if (records.DialogPattern(skin) is {} pattern)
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
        theme.SetColor("font_color","Label",Colors.Black);
        theme.SetColor("default_color","RichTextLabel",Colors.Black);
        theme.SetColor("font_color","Tree",Colors.Black);
        theme.SetColor("title_button_color","Tree",Colors.Black);
        theme.SetColor("font_selected_color","Tree",Colors.White);
        foreach (string type in new[]{"Button","CheckBox","CheckButton","OptionButton","TabBar","TabContainer"})
        {
            foreach (string state in new[]{"font_color","font_focus_color","font_hover_color","font_pressed_color","font_hover_pressed_color","font_selected_color","font_unselected_color","font_outline_color"})
                theme.SetColor(state,type,Colors.Black);
            theme.SetColor("font_disabled_color",type,Colors.Gray);
        }
        var raised = new StyleBoxFlat { BgColor = new Color(1,1,1,0.18f), BorderColor = Colors.Gray,
            BorderWidthBottom = 2, BorderWidthRight = 2, ContentMarginLeft = 2, ContentMarginTop = 0,
            ContentMarginRight = 2, ContentMarginBottom = 0 };
        var down = (StyleBoxFlat)raised.Duplicate();
        down.BorderWidthTop = down.BorderWidthLeft = 1;
        down.BorderWidthBottom = down.BorderWidthRight = 0;
        foreach (string state in new[]{"normal","hover","disabled","pressed","hover_pressed"})
            theme.SetStylebox(state,"Button",state.Contains("pressed") ? down : raised);
        foreach (string state in new[]{"tab_selected","tab_unselected","tab_hovered","tab_disabled"})
            theme.SetStylebox(state,"TabContainer",state == "tab_selected" ? down : raised);
        foreach (string state in new[]{"title_button_normal","title_button_hover","title_button_pressed"})
            theme.SetStylebox(state,"Tree",raised);
        foreach (string state in new[]{"normal","hover","pressed","hover_pressed","disabled"})
            theme.SetStylebox(state,"CheckBox",new StyleBoxEmpty());
        theme.SetConstant("v_separation","Tree",0);
        theme.SetConstant("line_spacing","Label",0);
        theme.SetConstant("scroll_border","Tree",0);
        return theme;
    }
}
