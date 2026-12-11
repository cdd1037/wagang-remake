using System;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

internal partial class BattleMiniature : Control
{
    private const int MapPixelsPerMiniaturePixel = 8;
    private const int MiniatureTile = BattleMap.TileSize/MapPixelsPerMiniaturePixel;
    private BattleChromeArt art = null!;
    private CampaignSession battle = null!;
    private BattleViewport camera = null!;
    private Func<BattleActor,(int X,int Y)?> presentedPosition = null!;
    private Func<BattleActor,bool> presentedActed = null!;
    private Func<bool> canDrag = null!;
    private bool dragging;
    private Vector2I press;
    private Rect2I initial, preview;

    internal void Bind(BattleChromeArt art, CampaignSession battle, BattleViewport camera,
        Func<BattleActor,(int X,int Y)?> presentedPosition, Func<BattleActor,bool> presentedActed, Func<bool> canDrag)
    {
        this.art = art;
        this.battle = battle;
        this.camera = camera;
        this.canDrag = canDrag;
        this.presentedPosition = presentedPosition;
        this.presentedActed = presentedActed;
        dragging = false;
        CustomMinimumSize = art.Miniature.GetSize();
        TextureFilter = TextureFilterEnum.Nearest;
        QueueRedraw();
    }

    private Rect2I ViewFrame()
    {
        var limits = (Vector2I)art.Miniature.GetSize();
        var size = ((Vector2I)(camera.CameraSize/MapPixelsPerMiniaturePixel)).Clamp(Vector2I.One, limits);
        var start = camera.ScrollOffset/MapPixelsPerMiniaturePixel;
        return new Rect2I(start.Clamp(Vector2I.Zero, limits-size),size);
    }

    public override void _Draw()
    {
        if (art == null) return;
        DrawTexture(art.Miniature,Vector2.Zero);
        foreach (var actor in battle.Actors)
        {
            if (presentedPosition(actor) is not {} cell) continue;
            var point = new Vector2(cell.X,cell.Y)*MiniatureTile;
            var index = BattleChromeArt.FactionColorIndex(actor.Data.Side);
            DrawRect(new Rect2(point,new Vector2(5,5)),art.PaletteColor(index));
            if (presentedActed(actor) && (actor.Data.Side == 0 || actor.Data.Side == 1 && battle.AcceptsPlayerOrders(actor)))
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
        var start = initial.Position + delta/MiniatureTile*MiniatureTile;
        preview = new Rect2I(start.Clamp(Vector2I.Zero,bounds.Size-initial.Size),initial.Size);
        if (input is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: false })
        {
            camera.ScrollOffset = preview.Position*MapPixelsPerMiniaturePixel;
            dragging = false;
        }
        AcceptEvent();
        QueueRedraw();
    }
}
