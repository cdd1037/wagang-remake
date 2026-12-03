using System;
using Godot;
using Wagang.Rules;

namespace Wagang.Desktop;

internal partial class BattleMiniature : Control
{
    private BattleChromeArt art = null!;
    private BattleSession battle = null!;
    private ScrollContainer scroll = null!;
    private Func<BattleActor,bool> onMap = null!;
    private Func<bool> canDrag = null!;
    private bool dragging;
    private Vector2I press;
    private Rect2I initial, preview;

    public void Bind(BattleChromeArt art, BattleSession battle, ScrollContainer scroll, Func<BattleActor,bool> onMap, Func<bool> canDrag)
    {
        this.art = art;
        this.battle = battle;
        this.scroll = scroll;
        this.canDrag = canDrag;
        this.onMap = onMap;
        dragging = false;
        CustomMinimumSize = art.Miniature.GetSize();
        TextureFilter = TextureFilterEnum.Nearest;
        QueueRedraw();
    }

    private Rect2I ViewFrame()
    {
        var limits = (Vector2I)art.Miniature.GetSize();
        // ScrollBar.Page is the drawable area after accounting for visible Godot scroll bars.
        int width = (int)scroll.GetHScrollBar().Page / 8;
        int height = (int)scroll.GetVScrollBar().Page / 8;
        var size = new Vector2I(Math.Clamp(width,1,limits.X),Math.Clamp(height,1,limits.Y));
        var start = new Vector2I(scroll.ScrollHorizontal/8,scroll.ScrollVertical/8);
        return new Rect2I(start.Clamp(Vector2I.Zero, limits-size),size);
    }

    public override void _Draw()
    {
        if (art == null) return;
        DrawTexture(art.Miniature,Vector2.Zero);
        foreach (var actor in battle.Actors)
        {
            if (!onMap(actor)) continue;
            var point = new Vector2(actor.Position.X*6,actor.Position.Y*6);
            var index = actor.Data.Side switch { 0 => 0x2a, 1 => 0xad, _ => 0xac };
            DrawRect(new Rect2(point,new Vector2(5,5)),art.PaletteColor(index));
            if (actor.Data.Side == 0 && actor.Acted)
                DrawRect(new Rect2(point+Vector2.One,new Vector2(3,3)),art.PaletteColor(0x2e));
        }
        var r=dragging ? preview : ViewFrame();
        var p=(Vector2)r.Position;
        DrawRect(new Rect2(p.X,p.Y,r.Size.X,1),Colors.White);
        DrawRect(new Rect2(p.X,r.End.Y-1,r.Size.X,1),Colors.White);
        DrawRect(new Rect2(p.X,p.Y,1,r.Size.Y),Colors.White);
        DrawRect(new Rect2(r.End.X-1,p.Y,1,r.Size.Y),Colors.White);
    }

    public override void _GuiInput(InputEvent input)
    {
        if (battle == null || !canDrag()) { dragging=false; return; }
        if (input is not InputEventMouse mouse) return;
        var position = (Vector2I)mouse.Position.Floor();
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
        {
            initial = ViewFrame();
            if (!initial.HasPoint(position)) return;
            dragging = true;
            preview = initial;
            press = position;
            AcceptEvent();
            return;
        }
        if (!dragging) return;
        var bounds = new Rect2I(Vector2I.Zero,(Vector2I)art.Miniature.GetSize());
        if (!bounds.HasPoint(position)) { dragging = false; QueueRedraw(); return; }
        var delta = position-press;
        var start = initial.Position + new Vector2I(delta.X/6*6,delta.Y/6*6);
        preview = new Rect2I(start.Clamp(Vector2I.Zero,bounds.Size-initial.Size),initial.Size);
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
        {
            scroll.ScrollHorizontal = preview.Position.X*8;
            scroll.ScrollVertical = preview.Position.Y*8;
            dragging = false;
        }
        AcceptEvent();
        QueueRedraw();
    }
}
