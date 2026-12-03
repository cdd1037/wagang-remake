using System;
using System.Runtime.InteropServices;
using Godot;

namespace Wagang.Desktop;

// Godot's Windows display driver gives every native window the application's icons.
// A Win32 dialog created from the game's RT_DIALOG uses the #32770 dialog class without those icons.
internal static class NativeDialogCaption
{
    internal static void Bind(Window window)
    {
        if (!OperatingSystem.IsWindows() || DisplayServer.GetName() != "Windows") return;
        window.VisibilityChanged += () =>
        {
            if (!window.Visible || window.GetWindowId() < 0) return;
            var hwnd = (nint)DisplayServer.WindowGetNativeHandle(DisplayServer.HandleType.WindowHandle,window.GetWindowId());
            if (hwnd == 0) return;
            const int extendedStyle = -20, dialogModalFrame = 1;
            SetWindowLongW(hwnd,extendedStyle,GetWindowLongW(hwnd,extendedStyle)|dialogModalFrame);
            // With a class fallback Windows still draws an icon after WM_SETICON(NULL).
            // Main and SmallMap use the explicit application icon installed by BindChrome.
            ClearClassIcon(hwnd,-14); // GCLP_HICON
            ClearClassIcon(hwnd,-34); // GCLP_HICONSM
            const uint setIcon = 0x80;
            SendMessageW(hwnd,setIcon,0,0); // ICON_SMALL
            SendMessageW(hwnd,setIcon,1,0); // ICON_BIG
            const uint frameChanged = 0x20, noSize = 1, noMove = 2, noZOrder = 4, noActivate = 0x10;
            SetWindowPos(hwnd,0,0,0,0,0,frameChanged|noSize|noMove|noZOrder|noActivate);
        };
    }

    private static void ClearClassIcon(nint hwnd,int index)
    {
        if (System.Environment.Is64BitProcess) SetClassLongPtrW(hwnd,index,0);
        else SetClassLongW(hwnd,index,0);
    }

    [DllImport("user32.dll",ExactSpelling = true)]
    private static extern uint SetClassLongW(nint hwnd,int index,int value);
    [DllImport("user32.dll",ExactSpelling = true)]
    private static extern nint SetClassLongPtrW(nint hwnd,int index,nint value);
    [DllImport("user32.dll",ExactSpelling = true)]
    private static extern int GetWindowLongW(nint hwnd,int index);
    [DllImport("user32.dll",ExactSpelling = true)]
    private static extern int SetWindowLongW(nint hwnd,int index,int value);
    [DllImport("user32.dll",ExactSpelling = true)]
    private static extern nint SendMessageW(nint hwnd,uint message,nuint wParam,nint lParam);
    [DllImport("user32.dll",ExactSpelling = true)]
    private static extern bool SetWindowPos(nint hwnd,nint after,int x,int y,int width,int height,uint flags);
}
