using Godot;
using Wagang.Original;

namespace Wagang.Game;

internal enum GameView { Title, Story, Battle }

internal readonly record struct GameLayout(bool Compact,Vector2I Canvas,int ToolbarHeight)
{
    public static readonly Vector2I StorySize = new(StoryGraphics.Width,StoryGraphics.Height);
    public static GameLayout For(GameView view,int menuHeight) => view == GameView.Battle
        ? new(false,Vector2I.Zero,56)
        : new(true,StorySize+new Vector2I(0,menuHeight+40),40);
}

public partial class GameShell
{
    private GameView currentView = GameView.Title;
    private static readonly int[] MapZoomLevels = [100,125,150,200];
    private MenuButton zoomMenu = null!;
    private GameWindow windowSizing = null!;
    private BattleViewport viewport = null!;

    private void InitViewLayout()
    {
        viewport = new BattleViewport(scroll,GetNode<Control>("%MapSurface"),GetNode<TextureRect>("%MapImage"),
            board,GetNode<Control>("Top"));
        InitZoomMenu();
        board.Camera = viewport;
        GetNode<Control>("MenuBar").MinimumSizeChanged += () =>
        {
            if (currentView != GameView.Battle && IsNodeReady()) ApplyWindowLayout();
        };
        viewport.CameraChanged += () =>
        {
            miniature.QueueRedraw();
            PositionCommandPanel();
            PositionForecast();
        };
    }

    private void InitZoomMenu()
    {
        zoomMenu = CreateMenu("地图倍率");
        zoomMenu.Hide();
        var popup = zoomMenu.GetPopup();
        using var settings = new ConfigFile();
        settings.Load(SettingsFile);
        int saved = settings.GetValue("display","map_zoom",100).AsInt32();
        int selected = System.Array.IndexOf(MapZoomLevels,saved);
        if (selected < 0) selected = 0;
        foreach (int percent in MapZoomLevels) popup.AddRadioCheckItem($"{percent}%",percent);
        popup.SetItemChecked(selected,true);
        viewport.SetZoom(MapZoomLevels[selected]/100f);
        popup.IdPressed += id =>
        {
            for (int i=0;i<popup.ItemCount;i++) popup.SetItemChecked(i,popup.GetItemId(i) == id);
            viewport.SetZoom(id/100f);
            using var config = new ConfigFile();
            config.Load(SettingsFile);
            config.SetValue("display","map_zoom",(int)id);
            if (config.Save(SettingsFile) != Error.Ok) GD.PushWarning("无法保存地图倍率。");
        };
    }

    private void ShowView(GameView view, bool fitBattleWindow = false, Vector2? cameraCenter = null)
    {
        currentView = view;
        bool battle = view == GameView.Battle;
        zoomMenu.Visible = battle;
        SetTownChrome(!battle);
        ApplyWindowLayout(fitBattleWindow);
        GetNode<TextureRect>("%TitlePicture").Visible = view == GameView.Title;
        scroll.Visible = board.Visible = view != GameView.Title;
        viewport.SetMapVisible(battle,cameraCenter);
    }

    private void ApplyWindowLayout(bool fitBattleWindow = false)
    {
        int menuHeight = Mathf.CeilToInt(GetNode<Control>("MenuBar").GetCombinedMinimumSize().Y);
        var layout = GameLayout.For(currentView,menuHeight);
        GetNode<Control>("Top").CustomMinimumSize = new(0,layout.ToolbarHeight);
        windowSizing.Apply(layout,fitBattleWindow,limit => viewport.FitClientSize(limit,menuHeight+layout.ToolbarHeight));
    }
}
