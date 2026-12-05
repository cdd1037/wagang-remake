using System;
using Godot;
using Wagang.Original;
using Cell = (int X,int Y);

namespace Wagang.Game;

internal sealed class BattleViewport : IDisposable
{
    private const int Tile = BattleMap.TileSize;
    private readonly ScrollContainer scroll;
    private readonly Control surface, board, toolbar;
    private readonly TextureRect image;
    private readonly ScrollBar horizontal, vertical;
    private float zoom = 1;
    private Vector2? cameraCenter;
    private Vector2 previousCameraSize;
    private bool updateQueued;
    private int layoutVersion;

    private bool mapVisible;
    internal event Action? CameraChanged;

    internal BattleViewport(ScrollContainer scroll,Control surface,TextureRect image,Control board,Control toolbar)
    {
        (this.scroll,this.surface,this.image,this.board,this.toolbar) = (scroll,surface,image,board,toolbar);
        horizontal = scroll.GetHScrollBar();
        vertical = scroll.GetVScrollBar();
        surface.Resized += LayoutSurface;
        scroll.SortChildren += QueueLayoutUpdate;
        horizontal.ValueChanged += ScrollChanged;
        vertical.ValueChanged += ScrollChanged;
    }

    internal Texture2D MapTexture { get => image.Texture; set => image.Texture = value; }

    internal Vector2I InitialClientSize(Vector2I limit,int headerHeight)
    {
        var map = (Vector2I)(MapTexture.GetSize()*zoom);
        int tile = Mathf.RoundToInt(Tile*zoom);
        var chrome = (Vector2I)scroll.GetThemeStylebox("panel").GetMinimumSize().Ceil()+new Vector2I(0,headerHeight);
        var available = (limit-chrome).Max(Vector2I.One);
        int barWidth = Mathf.CeilToInt(vertical.GetCombinedMinimumSize().X);
        int barHeight = Mathf.CeilToInt(horizontal.GetCombinedMinimumSize().Y);
        bool verticalBar = map.Y > available.Y;
        bool horizontalBar = map.X > available.X-(verticalBar ? barWidth : 0);
        verticalBar |= map.Y > available.Y-(horizontalBar ? barHeight : 0);
        var bars = new Vector2I(verticalBar ? barWidth : 0,horizontalBar ? barHeight : 0);
        var tiles = ((available-bars).Min(map)/tile).Max(Vector2I.One);
        return (tiles*tile+bars+chrome).Min(limit);
    }

    internal void SetZoom(float value)
    {
        if (zoom == value) return;
        if (mapVisible)
        {
            cameraCenter ??= Center;
            previousCameraSize = Vector2.Zero;
        }
        zoom = value;
        if (mapVisible) UpdateSurface();
    }

    internal void SetMapVisible(bool mapVisible, Vector2? center)
    {
        this.mapVisible = mapVisible;
        layoutVersion++;
        updateQueued = false;
        previousCameraSize = Vector2.Zero;
        cameraCenter = center;
        scroll.HorizontalScrollMode = scroll.VerticalScrollMode = mapVisible
            ? ScrollContainer.ScrollMode.Auto : ScrollContainer.ScrollMode.Disabled;
        image.Visible = mapVisible;
        UpdateSurface();
    }

    private void UpdateSurface()
    {
        surface.CustomMinimumSize = mapVisible ? MapTexture.GetSize()*zoom : Vector2.Zero;
        // Refresh the ScrollContainer's cached content extent before it lays out the scroll bars.
        scroll.GetCombinedMinimumSize();
        LayoutSurface();
        scroll.QueueSort();
    }

    // Camera positions, focus targets and the minimap use original map pixels. Scroll bars use zoomed pixels.
    internal Vector2 Center => (Vector2)ScrollOffset+CameraSize/2;

    internal Vector2I ScrollOffset
    {
        get => (Vector2I)(new Vector2(scroll.ScrollHorizontal,scroll.ScrollVertical)/zoom).Round();
        set
        {
            var offset = (Vector2I)((Vector2)value*zoom).Round();
            scroll.ScrollHorizontal = offset.X;
            scroll.ScrollVertical = offset.Y;
        }
    }

    internal Vector2 CameraSize => new Vector2((float)horizontal.Page, (float)vertical.Page).Min(surface.CustomMinimumSize)/zoom;

    internal void FocusCell(Cell cell) =>
        FocusPoint(new Vector2((cell.X+0.5f)*Tile,(cell.Y+0.5f)*Tile), CameraSize);

    internal void FocusDialogue(Cell cell)
    {
        var tiles = (Vector2I)(CameraSize/Tile);
        ScrollOffset = (new Vector2I(cell.X, cell.Y)-tiles/2)*Tile;
    }

    internal void BringCellIntoView(Cell cell)
    {
        var size = CameraSize;
        int columns = Math.Max(1,(int)size.X/Tile), rows = Math.Max(1,(int)size.Y/Tile);
        var offset = ScrollOffset;
        ScrollOffset = new(
            Math.Clamp(offset.X,Tile*(cell.X-columns+1),Tile*cell.X),
            Math.Clamp(offset.Y,Tile*(cell.Y-rows+1),Tile*cell.Y));
    }

    internal Rect2 BattleClient => toolbar.GetGlobalRect().Merge(DrawableBounds);

    internal Rect2 DrawableBounds
    {
        get
        {
            var bounds = scroll.GetGlobalRect();
            if (vertical.Visible) bounds.Size -= new Vector2(vertical.Size.X,0);
            if (horizontal.Visible) bounds.Size -= new Vector2(0,horizontal.Size.Y);
            return bounds;
        }
    }

    internal Rect2 VisibleBoard
    {
        get
        {
            var bounds = board.GetGlobalTransform().AffineInverse()*DrawableBounds;
            return new Rect2(Vector2.Zero, board.Size).Intersection(bounds);
        }
    }

    internal Vector2I EdgeScrollDirection(Vector2 point)
    {
        var local = point-DrawableBounds.Position;
        float margin = Tile*zoom;
        int Axis(float point, ScrollBar bar)
        {
            if (point < margin && bar.Value > bar.MinValue) return -1;
            if (point >= bar.Page-margin && bar.Value < bar.MaxValue-bar.Page) return 1;
            return 0;
        }
        return new(Axis(local.X, horizontal), Axis(local.Y, vertical));
    }

    public void Dispose()
    {
        layoutVersion++;
        surface.Resized -= LayoutSurface;
        scroll.SortChildren -= QueueLayoutUpdate;
        horizontal.ValueChanged -= ScrollChanged;
        vertical.ValueChanged -= ScrollChanged;
    }

    private void ScrollChanged(double _)
    {
        if (mapVisible && !updateQueued && previousCameraSize != Vector2.Zero && CameraSize == previousCameraSize)
            cameraCenter = Center;
        CameraChanged?.Invoke();
    }

    private void LayoutSurface()
    {
        var size = mapVisible ? MapTexture.GetSize() : (Vector2)GameLayout.StorySize;
        var scale = mapVisible ? zoom : 1;
        board.Scale = image.Scale = Vector2.One*scale;
        board.Position = image.Position = ((surface.Size-size*scale).Max(Vector2.Zero)/2).Floor();
        image.Size = board.Size = size;
        board.QueueRedraw();
    }

    private void FocusPoint(Vector2 point,Vector2 size) => ScrollOffset = (Vector2I)(point-size/2).Round();

    private void QueueLayoutUpdate()
    {
        if (!mapVisible || updateQueued) return;
        updateQueued = true;
        int version = layoutVersion;
        // ScrollContainer updates its scroll bars during the deferred container layout.
        Callable.From(() =>
        {
            if (version != layoutVersion) return;
            updateQueued = false;
            var size = CameraSize;
            if (size.X <= 0 || size.Y <= 0) return;
            if (cameraCenter is { } center && size != previousCameraSize)
                FocusPoint(center,size);
            previousCameraSize = size;
            cameraCenter = (Vector2)ScrollOffset+size/2;
            board.QueueRedraw();
            CameraChanged?.Invoke();
        }).CallDeferred();
    }
}
