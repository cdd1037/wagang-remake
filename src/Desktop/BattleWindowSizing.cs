using Godot;

namespace Wagang.Desktop;

public partial class Battlefield
{
    private Vector2I mapClientLimit;
    private float desktopScale = 1;

    private static float MonitorScale(int screen) => Mathf.Max(1, OS.GetName() == "Windows"
        ? DisplayServer.ScreenGetDpi(screen) / 96f : DisplayServer.ScreenGetScale(screen));

    private static Vector2I PhysicalSize(Vector2 logical, float scale) => (Vector2I)(logical * scale).Round();

    private void InitWindowSizing()
    {
        var window = GetWindow();
        var work = DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
        desktopScale = MonitorScale(window.CurrentScreen);
        window.ContentScaleFactor = desktopScale;
        if (window.Mode == Window.ModeEnum.Windowed && desktopScale != 1)
        {
            var decoration = window.GetSizeWithDecorations() - window.Size;
            window.Size = PhysicalSize(window.Size,desktopScale).Min((work.Size - decoration).Max(Vector2I.One));
            window.MoveToCenter();
        }
        window.SizeChanged += FitBattleCanvas;
    }

    private void SetBattleExtent(Vector2I map)
    {
        var bars = GetNode<Control>("MenuBar").GetCombinedMinimumSize().Y
            + GetNode<Control>("Top").GetCombinedMinimumSize().Y;
        mapClientLimit = map + new Vector2I(0,Mathf.CeilToInt(bars));
        ApplyWindowLimit();
    }

    private void ApplyWindowLimit()
    {
        var window = GetWindow();
        if (mapClientLimit != Vector2I.Zero)
        {
            window.MaxSize = PhysicalSize(mapClientLimit,desktopScale);
            if (window.Mode == Window.ModeEnum.Windowed && window.Size != window.Size.Min(window.MaxSize))
                window.Size = window.Size.Min(window.MaxSize);
        }
        FitBattleCanvas();
    }

    private void FitBattleCanvas()
    {
        var window = GetWindow();
        float scale = desktopScale;
        // A host or fullscreen window can supply a client area larger than MaxSize.
        if (mapClientLimit != Vector2I.Zero)
            scale = Mathf.Max(scale, Mathf.Max((float)window.Size.X / mapClientLimit.X,
                (float)window.Size.Y / mapClientLimit.Y));
        if (!Mathf.IsEqualApprox(window.ContentScaleFactor,scale))
            window.ContentScaleFactor = scale;
    }

    private void SyncWindowDpi()
    {
        // Also handles Windows display changes while the client size stays the same.
        float scale = MonitorScale(GetWindow().CurrentScreen);
        if (!Mathf.IsEqualApprox(scale,desktopScale))
        {
            desktopScale = scale;
            ApplyWindowLimit();
        }
        if (smallWindow.Visible)
            ScaleNativeWindow(smallWindow,MonitorScale(smallWindow.CurrentScreen),miniature.CustomMinimumSize);
        if (officerWindow is { Visible: true } officer)
            DialogLayout.FitWindow(officer,MonitorScale(officer.CurrentScreen));
    }

    private static void ScaleNativeWindow(Window window, float scale, Vector2? logicalSize = null)
    {
        if (logicalSize == null && Mathf.IsEqualApprox(window.ContentScaleFactor,scale)) return;
        var size = PhysicalSize(logicalSize ?? (Vector2)window.Size / window.ContentScaleFactor,scale);
        if (!Mathf.IsEqualApprox(window.ContentScaleFactor,scale)) window.ContentScaleFactor = scale;
        if (size != window.Size) window.Size = size;
    }
}
