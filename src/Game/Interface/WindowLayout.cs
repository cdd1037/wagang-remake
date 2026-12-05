using System;
using Godot;

namespace Wagang.Game;

internal static class WindowLayout
{
    internal static float MonitorScale(int screen) => Mathf.Max(1, OperatingSystem.IsWindows()
        ? DisplayServer.ScreenGetDpi(screen)/96f : DisplayServer.ScreenGetScale(screen));

    internal static Vector2I ScaleSize(Vector2I size, float scale) =>
        ((Vector2I)((Vector2)size*scale).Round()).Max(Vector2I.One);

    internal static Vector2I ScaledClientSize(Window window,Vector2I logicalSize,float scale,Rect2I workArea)
    {
        if (workArea.HasArea())
        {
            var limit = ClientLimit(window,workArea);
            scale = Mathf.Min(scale,Mathf.Min((float)limit.X/logicalSize.X,(float)limit.Y/logicalSize.Y));
        }
        return ScaleSize(logicalSize,scale);
    }

    internal static Rect2I WorkArea(Window window) => DisplayServer.ScreenGetUsableRect(window.CurrentScreen);

    internal static Rect2I Frame(Window window) => new(window.GetPositionWithDecorations(), window.GetSizeWithDecorations());

    internal static Vector2I ClientLimit(Window window, Rect2I workArea)
    {
        var border = (window.GetSizeWithDecorations()-window.Size).Max(Vector2I.Zero);
        return (workArea.Size-border).Max(Vector2I.One);
    }

    internal static void PlaceFrame(Window window, Vector2I position, Rect2I workArea)
    {
        var frame = Frame(window);
        if (workArea.HasArea()) position = position.Clamp(workArea.Position, (workArea.End-frame.Size).Max(workArea.Position));
        if (position != frame.Position) window.Position += position-frame.Position;
    }

    internal static void PopupCenteredOnOwner(this Window window, Vector2I? logicalSize = null)
    {
        var owner = window.GetParent().GetWindow();
        var workArea = WorkArea(owner);
        var size = ClientSize(window, owner, workArea, logicalSize);
        if (window.IsEmbedded())
        {
            window.PopupCentered(size);
            return;
        }

        window.Popup(new Rect2I(ClientCenter(owner)-size/2, size));
        LayoutNativeChild(window, owner, center: true, logicalSize);
    }

    internal static void FollowOwnerScale(this Window window, bool center)
    {
        var owner = window.GetParent().GetWindow();
        void Update()
        {
            if (window.Visible && !window.IsEmbedded()) LayoutNativeChild(window, owner, center);
        }
        owner.SizeChanged += Update;
        owner.DpiChanged += Update;
        window.TreeExiting += () =>
        {
            owner.SizeChanged -= Update;
            owner.DpiChanged -= Update;
        };
    }

    internal static void ShowAtTopRight(this Window window,Control area,Vector2 inset)
    {
        var owner = area.GetWindow();
        var workArea = WorkArea(owner);
        var transform = area.GetGlobalTransformWithCanvas();
        if (!window.IsEmbedded())
            transform = owner.GetFinalTransform()*transform;
        var origin = window.IsEmbedded() ? Vector2.Zero : (Vector2)owner.Position;
        var anchor = origin+transform*new Vector2(area.Size.X-inset.X,inset.Y);
        Vector2I Position(Vector2I size) => (Vector2I)new Vector2(
            Mathf.Max(origin.X+transform.Origin.X,anchor.X-size.X),anchor.Y).Round();

        window.Size = ClientSize(window,owner,workArea);
        window.Position = Position(window.Size);
        window.Show();
        if (window.IsEmbedded()) return;
        // Native decoration dimensions are available once the window is shown.
        window.Size = ClientSize(window,owner,workArea);
        var frameOffset = window.GetPositionWithDecorations()-window.Position;
        PlaceFrame(window,Position(window.Size)+frameOffset,workArea);
    }

    private static void LayoutNativeChild(Window window, Window owner, bool center, Vector2I? logicalSize = null)
    {
        var workArea = WorkArea(owner);
        var size = ClientSize(window, owner, workArea, logicalSize);
        if (window.Size != size) window.Size = size;
        if (!window.Visible) return;
        var frame = Frame(window);
        PlaceFrame(window, center ? ClientCenter(owner)-frame.Size/2 : frame.Position, workArea);
    }

    private static Vector2I ClientSize(Window window, Window owner, Rect2I workArea, Vector2I? requestedSize = null)
    {
        var logicalSize = requestedSize ?? window.ContentScaleSize;
        if (logicalSize.X <= 0 || logicalSize.Y <= 0) return window.Size;
        if (window.IsEmbedded()) return logicalSize;

        var stretch = owner.GetStretchTransform().Scale;
        return ScaledClientSize(window,logicalSize,Mathf.Min(stretch.X,stretch.Y),workArea);
    }

    private static Vector2I ClientCenter(Window window) => window.Position+window.Size/2;
}
