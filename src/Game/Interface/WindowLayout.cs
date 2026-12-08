using System;
using System.Runtime.InteropServices;
using Godot;

namespace Wagang.Game;

internal static class WindowLayout
{
    private const int GwlpHwndParent = -8;

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern nint SetWindowLongPtrW(nint window,int index,nint value);

    [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
    private static extern int SetWindowLongW(nint window,int index,int value);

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

    internal static void PopupCenteredOnOwner(this Window window, Vector2I? logicalSize = null, Window? centerOnFrame = null)
    {
        var owner = window.GetParent().GetWindow();
        var workArea = WorkArea(centerOnFrame ?? owner);
        var size = ClientSize(window, owner, workArea, logicalSize);
        if (window.IsEmbedded())
        {
            window.PopupCentered(size);
            return;
        }

        window.Popup(new Rect2I(PopupCenter(owner,centerOnFrame)-size/2, size));
        LayoutNativeChild(window,owner,center:true,logicalSize,centerOnFrame);
    }

    internal static void FollowOwnerScale(this Window window, bool center, Window? centerOnFrame = null)
    {
        var owner = window.GetParent().GetWindow();
        void Update()
        {
            if (window.Visible && !window.IsEmbedded()) LayoutNativeChild(window,owner,center,centerOnFrame:centerOnFrame);
        }
        owner.SizeChanged += Update;
        owner.DpiChanged += Update;
        window.TreeExiting += () =>
        {
            owner.SizeChanged -= Update;
            owner.DpiChanged -= Update;
        };
    }

    internal static void SetWindowsOwner(this Window window,Window owner)
    {
        if (!OperatingSystem.IsWindows() || window.IsEmbedded() || DisplayServer.GetName() == "headless") return;

        var handle = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle,window.GetWindowId());
        var ownerHandle = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle,owner.GetWindowId());
        if (handle == 0 || ownerHandle == 0) return;

        // Godot's Windows backend only assigns a Win32 owner to exclusive transient windows.
        nint previousOwner = IntPtr.Size == 8 ? SetWindowLongPtrW(handle,GwlpHwndParent,ownerHandle)
            : SetWindowLongW(handle,GwlpHwndParent,(int)ownerHandle);
        int error = Marshal.GetLastPInvokeError();
        if (previousOwner == 0 && error != 0) GD.PushWarning($"Could not assign the native window owner (Win32 error {error}).");
    }

    private static void LayoutNativeChild(Window window, Window owner, bool center, Vector2I? logicalSize = null,
        Window? centerOnFrame = null)
    {
        var workArea = WorkArea(centerOnFrame ?? owner);
        var size = ClientSize(window, owner, workArea, logicalSize);
        if (window.Size != size) window.Size = size;
        if (!center || !window.Visible) return;
        var frame = Frame(window);
        PlaceFrame(window,PopupCenter(owner,centerOnFrame)-frame.Size/2,workArea);
    }

    internal static Vector2I ClientSize(Window window, Window owner, Rect2I workArea, Vector2I? requestedSize = null)
    {
        var logicalSize = requestedSize ?? window.ContentScaleSize;
        if (logicalSize.X <= 0 || logicalSize.Y <= 0) return window.Size;
        if (window.IsEmbedded()) return logicalSize;

        var stretch = owner.GetStretchTransform().Scale;
        return ScaledClientSize(window,logicalSize,Mathf.Min(stretch.X,stretch.Y),workArea);
    }

    private static Vector2I PopupCenter(Window owner,Window? centerOnFrame) => centerOnFrame == null
        ? owner.Position+owner.Size/2 : Frame(centerOnFrame).GetCenter();
}
