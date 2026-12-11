using Godot;
using Wagang.Original;

namespace Wagang.Game;

internal enum GameView { Title, OpeningMovie, Story, BattleLoading, Battle, Intermission, Credits, GameOver }

internal readonly record struct GameLayout(bool Compact,Vector2I Canvas,int ToolbarHeight)
{
    public static readonly Vector2I StorySize = new(StoryGraphics.Width,StoryGraphics.Height);
    public static GameLayout For(GameView view,int menuHeight)
    {
        bool compact = view is not (GameView.Battle or GameView.Intermission);
        int toolbarHeight = !compact || view == GameView.BattleLoading ? 56 : 40;
        // The loading card uses the battle toolbar inside the story-sized window.
        return new(compact,compact ? StorySize+new Vector2I(0,menuHeight+40) : Vector2I.Zero,toolbarHeight);
    }
}

public partial class GameShell
{
    private GameView currentView = GameView.Title;
    private GameWindow windowSizing = null!;
    private BattleViewport viewport = null!;

    private void InitViewLayout()
    {
        viewport = new BattleViewport(scroll,GetNode<Control>("%MapSurface"),GetNode<TextureRect>("%MapImage"),
            board,GetNode<Control>("Top"));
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

    private void ShowView(GameView view, bool fitBattleWindow = false, Vector2? cameraCenter = null)
    {
        currentView = view;
        bool battle = view == GameView.Battle;
        SetTownChrome(view is not (GameView.BattleLoading or GameView.Battle));
        ApplyWindowLayout(fitBattleWindow);
        GetNode<TextureRect>("%TitlePicture").Visible = view == GameView.Title;
        GetNode<ColorRect>("%Intermission").Visible = view == GameView.Intermission;
        scroll.Visible = board.Visible = view is not (GameView.Title or GameView.Intermission);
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
