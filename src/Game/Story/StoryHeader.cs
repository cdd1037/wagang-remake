using System;
using Godot;

namespace Wagang.Game;

internal enum RouteMeterFlash { None, Left, Right }

internal readonly record struct StoryHeaderContent(string Title,string Place,int Alignment,RouteMeterFlash Flash,Texture2D[] MeterTiles);

internal partial class StoryHeader : Control
{
    private Control actions = null!;
    private StoryHeaderContent? content;

    private BattleChromeArt? art;
    private Texture2D? leftFlash, rightFlash;

    internal void BindArt(BattleChromeArt value)
    {
        art = value;
        var face = ((StyleBoxFlat)GetParent<Panel>().GetThemeStylebox("panel")).BgColor;
        leftFlash = FlashIcon(value.RouteLeft,face);
        rightFlash = FlashIcon(value.RouteRight,face);
        TextureFilter = TextureFilterEnum.Nearest;
        QueueRedraw();
    }

    internal void BindActions(Control townActions)
    {
        actions = townActions;
        actions.VisibilityChanged += QueueRedraw;
        actions.Resized += QueueRedraw;
    }

    internal void SetContent(StoryHeaderContent? value)
    {
        content = value;
        QueueRedraw();
    }

    public override void _Draw()
    {
        // The header starts at toolbar x=264. Reserve the right edge for town commands.
        float available = Size.X-(actions.Visible ? actions.Size.X : 0);
        if (available <= 0) return;
        DrawSlot(new Rect2(6,2,160,17),content?.Title);
        DrawSlot(new Rect2(183,2,176,17),content?.Place);

        var meter = new Rect2(78,25,200,8);
        if (meter.End.X > available) return;
        if (content is not { } info)
        {
            DrawRecess(meter.Grow(1));
            return;
        }
        if ((info.Flash == RouteMeterFlash.Left ? leftFlash : art?.RouteLeft) is {} left)
            DrawTexture(left,new(58,22));
        if ((info.Flash == RouteMeterFlash.Right ? rightFlash : art?.RouteRight) is {} right && 282+right.GetWidth() <= available)
            DrawTexture(right,new(282,22));
        int fill = 2*Math.Clamp(info.Alignment,0,100);
        if (fill > 0)
            DrawTextureRect(info.MeterTiles[info.Alignment < 16 ? 1 : 0],new Rect2(78,25,fill,8),true);
        if (fill < 200)
            DrawTextureRect(info.MeterTiles[info.Alignment < 85 ? 2 : 1],new Rect2(78+fill,25,200-fill,8),true);

        void DrawSlot(Rect2 slot,string? text)
        {
            slot.Size = new(Math.Min(slot.Size.X,available-slot.Position.X),slot.Size.Y);
            if (slot.Size.X <= 0) return;
            DrawRecess(slot.Grow(1));
            if (content == null || art == null) return;
            DrawTextureRect(art.TitleBand,slot,true);
            if (!string.IsNullOrEmpty(text))
            {
                int width = (int)slot.Size.X/8*8;
                var shown = BattleChromeArt.FitText(text,width);
                int x = (width-BattleChromeArt.TextWidth(shown))/16*8;
                art.DrawSceneText(this,shown,slot.Position+new Vector2(x,1),BattleChromeArt.SceneWhite);
            }
        }
    }

    private static Texture2D? FlashIcon(Texture2D? texture,Color background)
    {
        if (texture == null) return null;
        using var image = texture.GetImage();
        // 0x463183 applies DSTINVERT, SRCAND, DSTINVERT, yielding destination | ~source.
        for (int y=0;y<image.GetHeight();y++)
        for (int x=0;x<image.GetWidth();x++)
        {
            Color source = image.GetPixel(x,y);
            Color destination = source.A == 0 ? background : source;
            image.SetPixel(x,y,Color.Color8((byte)(destination.R8 | ~source.R8),
                (byte)(destination.G8 | ~source.G8),(byte)(destination.B8 | ~source.B8)));
        }
        return ImageTexture.CreateFromImage(image);
    }

    private void DrawRecess(Rect2 rect)
    {
        DrawRect(rect,Colors.White,false);
        DrawLine(rect.Position,new(rect.End.X,rect.Position.Y),Colors.DarkGray);
        DrawLine(rect.Position,new(rect.Position.X,rect.End.Y),Colors.DarkGray);
    }
}
