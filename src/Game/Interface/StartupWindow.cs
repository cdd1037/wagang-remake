using System.Runtime.InteropServices;
using Godot;

namespace Wagang.Game;

// The Windows project starts transparent so the first visible frame already has the chosen client size.
internal sealed class StartupWindow
{
    private const int DwmCloak = 13;
    private readonly Window window;
    private readonly nint cloakedWindow;
    private bool hidden;

    internal StartupWindow(Window window)
    {
        this.window = window;
        hidden = window.Transparent && window.Borderless && window.Unfocusable;
        if (hidden && DisplayServer.GetName() == "Windows" && !Engine.IsEmbeddedInEditor())
        {
            var handle = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle, window.GetWindowId());
            int cloak = 1;
            if (handle != 0 && DwmSetWindowAttribute(handle, DwmCloak, in cloak, sizeof(int)) == 0) cloakedWindow = handle;
        }
    }

    internal void RestoreDecorations()
    {
        if (hidden && window.Mode == Window.ModeEnum.Windowed) window.Borderless = false;
    }

    internal void Reveal(bool preserveClient = false)
    {
        if (!hidden) return;
        if (preserveClient && window.Borderless && window.Mode == Window.ModeEnum.Windowed)
        {
            var size = window.Size;
            var position = window.Position;
            RestoreDecorations();
            window.Size = size;
            window.Position = position;
        }
        hidden = false;
        window.TransparentBg = false;
        window.Transparent = false;
        window.Unfocusable = false;
        if (cloakedWindow != 0)
        {
            int cloak = 0;
            DwmSetWindowAttribute(cloakedWindow,DwmCloak,in cloak,sizeof(int));
        }
        window.GrabFocus();
    }

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(nint hwnd,int attribute,in int value,int size);
}
