using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;
using Cell = (int X, int Y);

namespace Wagang.Game;

public partial class GameShell : VBoxContainer
{
    private static readonly string Settings = UserData.GetPath("original.cfg");
    private static readonly string[] TerrainNames = "平原 草原 树林 荒地 山地 岩山 山崖 雪原 桥梁 浅滩 沼泽 池塘 小河 大河 栅栏 城墙 城内 城门 城池 关隘 鹿砦 村庄 兵营 民居 宝物库 云梯 火 船 祭坛 地下".Split(' ');
    private CampaignSession? game;
    private BattleBoard board = null!;
    private ScrollContainer scroll = null!;
    private Button end = null!;
    private bool busy, playingIntroduction, skipIntroduction;
    private bool pickingSiege;
    private OfficerWindow? officerWindow;
    private OfficerRecords? officerRecords;
    private OfficerRecords OfficerData => officerRecords ??= new(game!.Data, chromeArt!.Engine);
    private string directory = "";
    private ScriptMessageView messages = null!;
    private Image[] cursorFrames = [];
    private Image[]? scaledCursorFrames;
    private int scaledCursorSize;
    private Image? activeCursor;
    private bool pointerInWindow;
    private int messageSpeed;
    private bool waitForDialogue;

    public override void _Ready()
    {
        UserData.EnsureDirectory();
        LoadAssistanceSettings();
        board = GetNode<BattleBoard>("%Board");
        scroll = GetNode<ScrollContainer>("%Viewport");
        var window = GetWindow();
        window.MouseEntered += PointerEntered;
        window.MouseExited += PointerExited;
        window.FocusExited += ResetFieldCursor;
        windowSizing = new GameWindow(window, this);
        pointerInWindow = window.GuiGetHoveredControl() != null ||
            DisplayServer.GetWindowAtScreenPosition(DisplayServer.MouseGetPosition()) == window.GetWindowId();
        end = GetNode<Button>("%End");
        InitChrome();
        InitForecast();
        InitCommandButtons();
        InitViewLayout();
        InitDisplaySettings();
        messages = new ScriptMessageView { Field = board.MessageField, SpeakerPosition = board.SpeakerPosition,
            FastForwarding = () => board.SkipPresentation, Skip = () =>
        {
            if (playingIntroduction) skipIntroduction = true;
            if (storyScene != null) fastStory = true;
        } };
        GetNode<CanvasLayer>("CommandLayer").AddChild(messages);
        messages.VisibilityChanged += () =>
        {
            bool showing = messages.Visible;
            if (smallWindow.Unfocusable != showing)
            {
                // An already focused embedded minimap keeps the keyboard grab until it is hidden.
                bool reopen = showing && smallWindow.Visible && smallWindow.IsEmbedded() && smallWindow.HasFocus();
                if (reopen) smallWindow.Hide();
                smallWindow.Unfocusable = showing;
                if (reopen) smallWindow.Show();
            }
            if (showing) GetWindow().GrabFocus();
        };
        var folder = GetNode<FileDialog>("%Folder");
        GetNode<Button>("%ChooseDirectory").Pressed += () => folder.PopupCenteredRatio(0.7f);
        folder.DirSelected += selected => Run(async () =>
        {
            if (game == null || game.Stopped || await Dialog("重新开始", "载入所选目录并返回标题画面？", true))
                await OpenTitle(selected,rememberDirectory:true);
        });
        GetNode<Button>("%Goal").Pressed += () => Run(ShowConditions);
        end.Pressed += () => Run(EndOrRestart);
        GetNode<Button>("%ContinueStory").Pressed += () => Run(EndOrRestart);
        GetNode<Button>("%TownReturn").Pressed += () => townInput?.TrySetResult(LeaveTownView);
        GetNode<Button>("%TownSortie").Pressed += () => townInput?.TrySetResult(SortieAction);
        GetNode<Button>("%Undo").Pressed += () => Run(Cancel);
        GetNode<Button>("%Wait").Pressed += () => Run(CompleteAction);
        GetNode<Button>("%Attack").Pressed += () => Run(() =>
        {
            game!.PickAttack();
            return Task.CompletedTask;
        });
        board.CellPressed += (x,y,right) => Run(() => OnCell((x,y), right));
        board.CellHovered += (x,y) =>
        {
            var cell = GetNode<Label>("%Cell");
            forecastCell = (x,y);
            UpdateForecast();
            cell.Text = x < 0 || game == null ? "" : $"({x},{y}) {TerrainName((x,y))}";
            if (!busy && game is { Input: PlayerInput.SelectUnit or PlayerInput.Move or PlayerInput.PreviewRange } battle && x >= 0)
                officerWindow?.Follow(battle.At((x,y)));
        };
        var config = new ConfigFile();
        string project = UserData.IsEditor ? ProjectSettings.GlobalizePath("res://") : Path.GetDirectoryName(OS.GetExecutablePath())!;
        string path = Path.GetFullPath(Path.Combine(project, "..", "game"));
        if (!UserData.IsEditor && File.Exists(Path.Combine(project, "wagan.wa"))) path = project;
        if (config.Load(Settings) == Error.Ok && config.HasSectionKey("original","directory"))
            path = config.GetValue("original","directory").AsString();
        var arguments = OS.GetCmdlineUserArgs();
        bool directBattle = arguments.Contains("--skip-opening") || arguments.Contains("--battle-opening");
        playOpeningMovie = !directBattle && OperatingSystem.IsWindowsVersionAtLeast(6,1);
        if (Directory.Exists(path)) Run(() => directBattle ? LoadBattle(path) : OpenTitle(path));
        else
        {
            ShowView(GameView.Title);
            Callable.From(() => folder.PopupCenteredRatio(0.7f)).CallDeferred();
        }
        Refresh();
    }

    private static SystemRecordFile OpenSystemRecord() => new(ProjectSettings.GlobalizePath(UserData.GetPath("Niuniu.wa")));

    public override void _Process(double delta)
    {
        var window = GetWindow();
        var hovered = window.GuiGetHoveredControl();
        // An embedded popup can cover the board while the root viewport still reports the board underneath.
        if (!pointerInWindow || !window.HasFocus() || game == null || cursorFrames.Length == 0 ||
            (hovered != board && hovered != messages) || MainMenuOpen || !board.InVisibleMap(GetGlobalMousePosition()))
        {
            ResetFieldCursor();
            return;
        }
        bool townHand = townInput != null && !townReport && storyScene!.World.TownInteractionEnabled &&
            hovered == board && board.TownFigureAt(board.GetLocalMousePosition()) is > 0;
        int narrationFrame = board.NarrationCursorFrame;
        int cursorFrame = narrationFrame == 0 ? messages.CursorFrame : narrationFrame;
        ApplyFieldCursor(CursorImage(townHand ? 3 : cursorFrame));
    }

    private Image CursorImage(int frame)
    {
        Image original = cursorFrames[frame];
        // Windows takes a physical-pixel bitmap. macOS and Wayland scale logical cursor sizes.
        if (!OperatingSystem.IsWindows()) return original;

        int originalSize = original.GetWidth();
        int size = Math.Min(256, Mathf.RoundToInt(originalSize * windowSizing.DisplayScale));
        if (size == originalSize) return original;
        if (scaledCursorFrames == null || scaledCursorSize != size)
        {
            scaledCursorFrames = cursorFrames.Select(image =>
            {
                var scaled = (Image)image.Duplicate();
                scaled.Resize(size, size, Image.Interpolation.Nearest);
                return scaled;
            }).ToArray();
            scaledCursorSize = size;
        }
        return scaledCursorFrames[frame];
    }

    private void PointerEntered() => pointerInWindow = true;

    private void PointerExited()
    {
        pointerInWindow = false;
        ResetFieldCursor();
    }

    private void ResetFieldCursor() => ApplyFieldCursor(null);

    private void ApplyFieldCursor(Image? cursor)
    {
        if (activeCursor == cursor) return;
        Input.SetCustomMouseCursor(cursor, Input.CursorShape.Arrow, Vector2.Zero);
        activeCursor = cursor;
    }

    public override void _ExitTree()
    {
        Engine.TimeScale = 1;
        var window = GetWindow();
        viewport?.Dispose();
        windowSizing?.Dispose();
        window.MouseEntered -= PointerEntered;
        window.MouseExited -= PointerExited;
        window.FocusExited -= ResetFieldCursor;
        ResetFieldCursor();
    }

    private async void Run(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        Refresh();
        try
        {
            await action();
            // The battle action and all script steps must finish before the session is replaced.
            while (game is { Outcome:BattleOutcome.Defeat })
            {
                if (!await ConfirmGameOver(() => board.SkipPresentation))
                {
                    GetTree().Quit();
                    break;
                }
                await OpenTitle(directory);
            }
        }
        finally { busy = false; Refresh(); }
    }

    private async Task ShowConditions()
    {
        string conditions = game!.Conditions.Length == 0 ? "当前尚未公布胜利条件。" : game.Conditions;
        await Dialog(game.VictoryText == null ? "胜利条件" : "战果",game.VictoryText ?? conditions);
        if (!game.Stopped && game.RepeatGoalFlash) await ShowGoalArea();
    }

    private async Task ShowGoalArea()
    {
        var cells = game!.ExitCells;
        if (cells.Count == 0) return;
        static int FocusAxis(int min, int max) => max - min < 3 ? min : (min + max + 1) / 2;
        viewport.FocusCellOnTileGrid((FocusAxis(cells.Min(c => c.X),cells.Max(c => c.X)),
                                      FocusAxis(cells.Min(c => c.Y),cells.Max(c => c.Y))));
        await board.FlashGoal();
    }

    private string TerrainName(Cell pos)
    {
        int id = game!.Terrain(pos);
        return id < TerrainNames.Length ? game.World.Tables.TerrainName(id,TerrainNames[id]) : $"地形 {id}";
    }

    private void Inspect(OfficerReading officer)
    {
        if (officerWindow == null)
        {
            var records = OfficerData;
            officerWindow = new OfficerWindow { Visible = false, ForceNative = true };
            AddChild(officerWindow);
            officerWindow.Setup(game!,records,board,chromeArt!,Theme);
        }
        officerWindow.Display(officer);
    }

    private string PhaseName() => game?.Phase switch { BattlePhase.Friend => "友军", BattlePhase.Enemy => "敌军", _ => "我军" };

    private void RefreshMapInput()
    {
        bool menuOpen = MainMenuOpen;
        if (menuOpen) ResetFieldCursor();
        // The native player input loop (0x44E1F4) resumes only after the entire action or script returns.
        board.SetMapInputEnabled(!busy && !menuOpen && game is { Stopped:false, Phase:BattlePhase.Player });
    }

    private void Refresh()
    {
        if (board == null) return;
        RefreshMapInput();
        board.QueueRedraw();
        GetNode<Button>("%ChooseDirectory").Disabled = busy;
        GetNode<Button>("%Goal").Disabled = busy || game == null;
        end.Disabled = busy || game == null || game.Input != PlayerInput.SelectUnit;
        end.Text = game?.CanEnterBattle == true ? "进入下一战" : game?.CanContinueStory == true ? "继续剧情" : game?.Stopped == true ? "重新开始" : "结束回合";
        var proceed = GetNode<Button>("%ContinueStory");
        proceed.Visible = !busy && game != null && (game.CanContinueStory || game.CanEnterBattle);
        proceed.Text = end.Text;
        var commands = GetNode<Control>("%Commands");
        commands.Visible = !busy && game?.Input == PlayerInput.Command;
        if (commands.Visible) GetNode<Button>("%Attack").Disabled = !game!.Actors.Any(a => game.CanAttack(game.Selected!,a));
        GetNode<Label>("%Round").Text = game == null ? "" : $"{PhaseName()}　{game.Turn}/{game.TurnLimit}";
        RefreshCommandButtons();
        RefreshChrome();
        UpdateForecast();
        if (!busy) officerWindow?.RefreshOfficer();
    }

    private void FocusAvailableUnit(CampaignSession battle)
    {
        var leader = battle.Actor(battle.Setup.LeaderId);
        var focus = leader.Active ? leader : battle.Actors.FirstOrDefault(a => a.Active && a.Data.Side < 2);
        if (focus != null) FocusCell(focus.Position);
    }

    private void FocusCell(Cell cell) => viewport.FocusCell(cell);

    private void BringCellIntoView(Cell cell) => viewport.BringCellIntoView(cell);

    private async Task<bool> Dialog(string title,string message,bool confirm = false,bool dismissOnFastForward = false)
    {
        bool skippable = dismissOnFastForward && !confirm;
        if (skippable && board.SkipPresentation) return true;
        // Before an original directory is available an error must still be readable.
        if (interfaceArt == null)
        {
            var fallback = new AcceptDialog { Title = title,DialogText = message,DialogAutowrap = true,Exclusive = true };
            var dismissed = new TaskCompletionSource<bool>();
            fallback.Confirmed += () => dismissed.TrySetResult(true);
            fallback.Canceled += () => dismissed.TrySetResult(false);
            AddChild(fallback);
            fallback.PopupCenteredOnOwner(new(420,160));
            try { return await dismissed.Task; }
            finally { fallback.Hide(); fallback.QueueFree(); }
        }
        var layout = interfaceArt.Layout(confirm ? 340 : 339);
        var answer = new TaskCompletionSource<bool>();
        var buttons = new List<Button> { layout.Button(confirm ? 6 : 1,() => answer.TrySetResult(true)) };
        if (confirm) buttons.Add(layout.Button(7,() => answer.TrySetResult(false)));
        if (SkipCaption.Length > 0 && !townReport)
        {
            var extra = layout.Place(layout.Bounds(confirm ? 6 : 1),new Button { Text = SkipCaption });
            extra.Pressed += () =>
            {
                skipIntroduction = true;
                answer.TrySetResult(true);
            };
            buttons.Add(extra);
        }
        var body = layout.Text(1332,message.Trim().Replace("\r",""),wrap:true);
        // 0x46F335 measures the text, grows the client and distributes the buttons in the remaining width.
        var font = Theme.DefaultFont;
        int size = Theme.DefaultFontSize;
        var measured = font.GetMultilineStringSize(body.Text,fontSize:size);
        float width = Math.Max(body.Size.X,Math.Min(560,Mathf.Ceil(measured.X)+2));
        float height = font.GetMultilineStringSize(body.Text,width:width,fontSize:size,
            brkFlags:TextServer.LineBreakFlag.Mandatory|TextServer.LineBreakFlag.Adaptive|TextServer.LineBreakFlag.WordBound).Y;
        var extraSize = new Vector2(width-body.Size.X,Math.Max(0,Mathf.Ceil(height)-body.Size.Y));
        body.Size += extraSize;
        body.VerticalAlignment = VerticalAlignment.Center;
        layout.Size += extraSize;
        float buttonWidth = buttons.Sum(button => button.Size.X);
        layout.Size = layout.Size with { X = Math.Max(layout.Size.X,buttonWidth+8*(buttons.Count+1)) };
        float space = (layout.Size.X-buttonWidth)/(buttons.Count+1);
        float x = space;
        foreach (var button in buttons)
        {
            button.Position = new(Mathf.Round(x),button.Position.Y+extraSize.Y);
            x += button.Size.X+space;
        }
        var dialog = new Window { Visible = false,Exclusive = true };
        AddChild(dialog);
        layout.SetUpWindow(dialog,Theme,title);
        dialog.CloseRequested += () => answer.TrySetResult(false);
        dialog.WindowInput += e =>
        {
            if (ChangeGameSpeed(e,dialog))
            {
                if (skippable && board.SkipPresentation) answer.TrySetResult(true);
                return;
            }
            if (e.IsActionPressed("ui_cancel")) { dialog.SetInputAsHandled(); answer.TrySetResult(false); }
        };
        dialog.PopupCenteredOnOwner();
        buttons[0].GrabFocus();
        try { return await answer.Task; }
        finally { dialog.Hide(); dialog.QueueFree(); }
    }
}
