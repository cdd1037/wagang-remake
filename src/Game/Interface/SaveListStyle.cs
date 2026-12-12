using Godot;
using Wagang.Original;

namespace Wagang.Game;

internal sealed partial class SaveListStyle : StyleBox
{
    private const string Save = "SaveList", Load = "LoadList";
    internal static readonly Color DisabledInk = new("909090");
    private static readonly Color ColumnShadow = new("c0c0c0");
    private readonly Texture2D? pattern;
    private readonly Color background;

    private SaveListStyle(StoryGraphics graphics,int skin,Color color)
    {
        background = color;
        if (graphics.DialogPattern(skin,[(byte)color.R8,(byte)color.G8,(byte)color.B8]) is not {} pixels) return;
        using var image = Image.CreateFromData(48,48,false,Image.Format.Rgb8,pixels);
        pattern = ImageTexture.CreateFromImage(image);
    }

    public override void _Draw(Rid toCanvasItem,Rect2 rect)
    {
        var list = (Tree)GetCurrentItemDrawn();
        if (pattern == null) RenderingServer.CanvasItemAddRect(toCanvasItem,rect,background);
        else
        {
            // The selection uses a separate canvas. Align both surfaces with the scrolling rows.
            RenderingServer.CanvasItemSetDefaultTextureRepeat(toCanvasItem,RenderingServer.CanvasItemTextureRepeat.Enabled);
            var source = new Rect2(list.Position + list.GetScroll() + rect.Position,rect.Size);
            pattern.DrawRectRegion(toCanvasItem,rect,source,Colors.White,false,false);
        }

        // 0x4646AF paints the vertical bevels across the selected row as well.
        float x = rect.Position.X;
        for (int i=0;i<list.Columns;i++)
        {
            RenderingServer.CanvasItemAddRect(toCanvasItem,new(x,rect.Position.Y,1,rect.Size.Y),Colors.White);
            x += list.GetColumnWidth(i);
            RenderingServer.CanvasItemAddRect(toCanvasItem,new(x-1,rect.Position.Y,1,rect.Size.Y),ColumnShadow);
        }
    }

    internal static void Configure(Theme theme,StoryGraphics graphics,int skin)
    {
        // 0x41C3F0 disables striping. 0x46EFDC changes only the selection color for saves.
        var paper = new SaveListStyle(graphics,skin,new Color("e0e0e0"));
        foreach (var (type,color) in new[]{ (Save,"a03020"), (Load,"106090") })
        {
            theme.SetTypeVariation(type,"Tree");
            theme.SetStylebox("panel",type,paper);
            theme.SetStylebox("focus",type,new StyleBoxEmpty());
            var selected = new SaveListStyle(graphics,skin,new Color(color));
            foreach (string key in new[]{ "selected","selected_focus","hovered_selected","hovered_selected_focus" })
                theme.SetStylebox(key,type,selected);
            theme.SetColor("font_color",type,new Color("202020"));
            theme.SetColor("font_hovered_color",type,new Color("202020"));
            theme.SetConstant("h_separation",type,3);
            theme.SetConstant("item_margin",type,3);
            theme.SetConstant("v_separation",type,2);
            theme.SetConstant("draw_guides",type,0);
        }
    }

    internal static void Apply(Control parent,Tree list,bool writing)
    {
        list.ThemeTypeVariation = writing ? Save : Load;
        // Draw outside the Tree's clip rect to keep all 20 rows visible.
        parent.Draw += () => DrawFrame(parent,list.GetRect());
    }

    private static void DrawFrame(Control parent,Rect2 bounds)
    {
        var frame = bounds.Grow(1);
        var shadow = new Color("808080");
        var light = new Color("d4d4d4");
        parent.DrawRect(new(frame.Position,new(frame.Size.X,1)),shadow);
        parent.DrawRect(new(frame.Position,new(1,frame.Size.Y)),shadow);
        parent.DrawRect(new(frame.Position.X+1,frame.End.Y-1,frame.Size.X-1,1),light);
        parent.DrawRect(new(frame.End.X-1,frame.Position.Y+1,1,frame.Size.Y-1),light);
    }
}
