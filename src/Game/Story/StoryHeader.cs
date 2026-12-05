using System;
using Godot;

namespace Wagang.Game;

internal readonly record struct StoryHeaderContent(string Title,string Place,int Alignment,int Arrow,Texture2D[] MeterTiles);

internal partial class StoryHeader : Control
{
    private Control actions = null!;
    private StoryHeaderContent? content;

    private BattleChromeArt? art;

    internal void BindArt(BattleChromeArt value)
    {
        art = value;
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
        if (art?.RouteLeft is {} left) DrawTexture(left,new(58,22));
        if (art?.RouteRight is {} right && 282+right.GetWidth() <= available) DrawTexture(right,new(282,22));
        int fill = 2*Math.Clamp(info.Alignment,0,100);
        if (fill > 0)
            DrawTextureRect(info.MeterTiles[info.Alignment < 16 ? 1 : 0],new Rect2(78,25,fill,8),true);
        if (fill < 200)
            DrawTextureRect(info.MeterTiles[info.Alignment < 85 ? 2 : 1],new Rect2(78+fill,25,200-fill,8),true);
        if (info.Arrow != 0)
            DrawString(GetThemeDefaultFont(),new(78+fill-5,24),info.Arrow > 0 ? "▲" : "▼",fontSize:12);

        void DrawSlot(Rect2 slot,string? text)
        {
            slot.Size = new(Math.Min(slot.Size.X,available-slot.Position.X),slot.Size.Y);
            if (slot.Size.X <= 0) return;
            DrawRecess(slot.Grow(1));
            if (content == null || art == null) return;
            DrawTextureRect(art.TitleBand,slot,true);
            if (!string.IsNullOrEmpty(text))
                DrawString(GetThemeDefaultFont(),slot.Position+new Vector2(0,14),text,
                    HorizontalAlignment.Center,slot.Size.X,14);
        }
    }

    private void DrawRecess(Rect2 rect)
    {
        DrawRect(rect,Colors.White,false);
        DrawLine(rect.Position,new(rect.End.X,rect.Position.Y),Colors.DarkGray);
        DrawLine(rect.Position,new(rect.Position.X,rect.End.Y),Colors.DarkGray);
    }
}
