using System;
using Godot;

namespace Wagang.Game;

internal sealed class GameWindow : IDisposable
{
    private static readonly string SettingsFile = UserData.GetPath("window.cfg");
    private const int SettingsVersion = 1;
    private static readonly Vector2I MinimumClient = new(640,440);
    private readonly record struct Placement(Vector2I? FramePosition, Vector2I? LogicalClientSize);
    private readonly Window window;
    private readonly Timer? displayTimer;
    private readonly bool ownsPlacement;
    private readonly Placement savedPlacement;
    private readonly bool savedMaximized;
    private Vector2I battleMinimum = MinimumClient;
    private Placement normalPlacement;
    private GameLayout? activeLayout;
    private Window.ModeEnum battleMode;
    private bool updating;
    private float scale = 1;
    internal float DisplayScale => window.GetStretchTransform().Scale.X;

    internal GameWindow(Window window, Node host)
    {
        this.window = window;
        battleMode = window.Mode;
        if (DisplayServer.GetName() == "headless") return;
        ownsPlacement = !window.IsEmbedded() && !Engine.IsEmbeddedInEditor() &&
            !Array.Exists(System.Environment.GetCommandLineArgs(), arg => arg is "--wid" or "--resolution" or "--position");
        if (ownsPlacement)
        {
            using var config = new ConfigFile();
            if (config.Load(SettingsFile) == Error.Ok && config.GetValue("window","version",0).AsInt32() == SettingsVersion)
            {
                savedPlacement = normalPlacement = ReadPlacement(config);
                savedMaximized = config.GetValue("window","maximized",false).AsBool();
                if (savedMaximized && battleMode == Window.ModeEnum.Windowed) battleMode = Window.ModeEnum.Maximized;
            }
        }
        window.DpiChanged += RefreshDisplay;
        window.SizeChanged += RefreshDisplay;

        // Windows has no DPI signal and moving a window may leave its client size unchanged.
        displayTimer = new Timer { WaitTime = 0.5, Autostart = true, IgnoreTimeScale = true };
        displayTimer.Timeout += RefreshDisplay;
        host.AddChild(displayTimer);
    }

    internal void SetScale(float value)
    {
        if (scale == value) return;
        scale = value;
        RefreshDisplay();
    }

    // Hosted windows share the logical layout. Only standalone windows own their desktop placement.
    internal void Apply(GameLayout layout,bool fitBattleWindow,Func<Vector2I,Vector2I> fitClientSize)
    {
        bool sameLayout = activeLayout == layout;
        if (sameLayout && (!fitBattleWindow || layout.Compact || !ownsPlacement)) return;

        bool firstLayout = activeLayout == null;
        updating = true;
        try
        {
            var center = WindowLayout.Frame(window).GetCenter();
            if (activeLayout is { Compact:false })
            {
                battleMode = window.Mode;
                if (window.Mode == Window.ModeEnum.Windowed && ownsPlacement) CaptureNormalPlacement();
            }
            activeLayout = layout;
            window.ContentScaleMode = layout.Compact ? Window.ContentScaleModeEnum.CanvasItems : Window.ContentScaleModeEnum.Disabled;
            window.ContentScaleSize = layout.Canvas;
            window.ContentScaleFactor = layout.Compact ? 1 : BattleDisplayScale();
            window.ContentScaleAspect = layout.Compact && ownsPlacement
                ? Window.ContentScaleAspectEnum.Ignore : Window.ContentScaleAspectEnum.Expand;
            if (!ownsPlacement) return;

            int battleScreen = layout.Compact || sameLayout ? window.CurrentScreen : SavedScreen();
            window.Mode = Window.ModeEnum.Windowed;
            window.Unresizable = layout.Compact;
            if (layout.Compact)
            {
                if (firstLayout) window.CurrentScreen = SavedScreen();
                var workArea = WindowLayout.WorkArea(window);
                window.MinSize = Vector2I.Zero;
                ResizeCompact(workArea);
                if (firstLayout && workArea.HasArea()) center = workArea.GetCenter();
                WindowLayout.PlaceFrame(window,center-window.GetSizeWithDecorations()/2,workArea);
            }
            else
            {
                SizeBattleWindow(battleScreen,fitBattleWindow,fitClientSize);
                window.ContentScaleFactor = BattleDisplayScale();
                CaptureNormalPlacement();
                if (fitBattleWindow) battleMode = Window.ModeEnum.Windowed;
                window.Mode = battleMode;
            }
        }
        finally { updating = false; }
    }

    private float MonitorScale() => DisplayServer.GetName() == "headless" ? 1 : WindowLayout.MonitorScale(window.CurrentScreen);

    private float BattleDisplayScale()
    {
        float requested = MonitorScale()*scale;
        if (!ownsPlacement) return requested;
        var workArea = WindowLayout.WorkArea(window);
        if (!workArea.HasArea()) return requested;
        var limit = WindowLayout.ClientLimit(window,workArea);
        return Mathf.Min(requested,Mathf.Min((float)limit.X/MinimumClient.X,(float)limit.Y/MinimumClient.Y));
    }

    private void RefreshDisplay()
    {
        if (activeLayout == null || updating) return;
        updating = true;
        try
        {
            if (activeLayout is { Compact:false })
            {
                if (ownsPlacement && window.Mode != Window.ModeEnum.Minimized) battleMode = window.Mode;
                float displayScale = BattleDisplayScale();
                if (!Mathf.IsEqualApprox(window.ContentScaleFactor,displayScale)) window.ContentScaleFactor = displayScale;
            }
            if (!ownsPlacement || window.Mode != Window.ModeEnum.Windowed) return;
            var workArea = WindowLayout.WorkArea(window);
            if (activeLayout is { Compact:false })
            {
                SetBattleMinimum(workArea);
                CaptureNormalPlacement();
            }
            else if (ResizeCompact(workArea))
                WindowLayout.PlaceFrame(window, window.GetPositionWithDecorations(), workArea);
        }
        finally { updating = false; }
    }

    private bool ResizeCompact(Rect2I workArea)
    {
        var canvas = window.ContentScaleSize;
        var size = WindowLayout.ScaledClientSize(window,canvas,MonitorScale()*scale,workArea);
        if (window.Size == size) return false;
        window.Size = size;
        return true;
    }

    public void Dispose()
    {
        if (activeLayout is { Compact:false } && ownsPlacement)
        {
            if (window.Mode != Window.ModeEnum.Minimized) battleMode = window.Mode;
            if (window.Mode == Window.ModeEnum.Windowed) CaptureNormalPlacement();
        }
        if (displayTimer == null) return;
        displayTimer.Stop();
        window.DpiChanged -= RefreshDisplay;
        window.SizeChanged -= RefreshDisplay;
        bool maximized = battleMode == Window.ModeEnum.Maximized;
        if (!ownsPlacement || (savedPlacement == normalPlacement && savedMaximized == maximized)) return;
        using var config = new ConfigFile();
        config.SetValue("window", "version", SettingsVersion);
        config.SetValue("window", "maximized", maximized);
        if (normalPlacement.FramePosition is { } position) config.SetValue("window", "position", position);
        if (normalPlacement.LogicalClientSize is { } size) config.SetValue("window", "size", size);
        if (config.Save(SettingsFile) != Error.Ok)
            GD.PushWarning("无法保存游戏窗口的位置和大小。");
    }

    private static Placement ReadPlacement(ConfigFile config)
    {
        Vector2I? position = config.HasSectionKey("window","position")
            ? config.GetValue("window","position").AsVector2I() : null;
        var size = config.GetValue("window","size",Vector2I.Zero).AsVector2I();
        return new(position,size.X > 0 && size.Y > 0 ? size : null);
    }

    private void SizeBattleWindow(int screen,bool fitBattleWindow,Func<Vector2I,Vector2I> fitClientSize)
    {
        if (screen != window.CurrentScreen) window.CurrentScreen = screen;
        var workArea = WindowLayout.WorkArea(window);
        float displayScale = BattleDisplayScale();
        var limit = fitBattleWindow && workArea.HasArea() ? WindowLayout.ClientLimit(window,workArea)
            : PreferredClientLimit(workArea);
        var preferred = fitClientSize((Vector2I)((Vector2)limit/displayScale).Floor());
        battleMinimum = MinimumClient.Min(preferred);
        SetBattleMinimum(workArea);
        // Round a fresh grid outward so a fractional DPI cannot clip its last row or column.
        var size = !fitBattleWindow && normalPlacement.LogicalClientSize is { } logicalSize ? WindowLayout.ScaleSize(logicalSize,MonitorScale())
            : (Vector2I)((Vector2)preferred*displayScale).Ceil();
        size = size.Max(window.MinSize);
        if (workArea.HasArea()) size = size.Min(WindowLayout.ClientLimit(window, workArea));
        window.Size = size;
        if (workArea.HasArea()) WindowLayout.PlaceFrame(window,
            normalPlacement.FramePosition ?? workArea.GetCenter()-window.GetSizeWithDecorations()/2, workArea);
    }

    private int SavedScreen()
    {
        if (normalPlacement.FramePosition is { } position)
        {
            int screen = DisplayServer.GetScreenFromRect(new Rect2(position, Vector2.One));
            if (screen >= 0) return screen;
        }
        return window.CurrentScreen;
    }

    private Vector2I PreferredClientLimit(Rect2I workArea)
    {
        if (!workArea.HasArea()) return window.Size.Max(Vector2I.One);
        var budget = new Rect2I(workArea.Position,(Vector2I)((Vector2)workArea.Size*0.8f).Floor());
        return WindowLayout.ClientLimit(window,budget);
    }

    private void SetBattleMinimum(Rect2I workArea)
    {
        var minimum = WindowLayout.ScaleSize(battleMinimum,BattleDisplayScale());
        if (workArea.HasArea()) minimum = minimum.Min(WindowLayout.ClientLimit(window,workArea));
        if (window.MinSize != minimum) window.MinSize = minimum;
    }

    private void CaptureNormalPlacement() => normalPlacement = new(window.GetPositionWithDecorations(),
        WindowLayout.ScaleSize(window.Size, 1/MonitorScale()));
}
