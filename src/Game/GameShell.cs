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
    private bool busy, playingIntroduction, skipIntroduction;
    private bool pickingSiege;
    private OfficerWindow? officerWindow;
    private OfficerRecords? officerRecords;
    private OfficerRecords OfficerData => officerRecords ??= new(game!.Data);
    private string directory = "";
    private ScriptMessageView messages = null!;
    private int messageSpeed;
    private bool waitForDialogue;

    public override void _Ready()
    {
        UserData.EnsureDirectory();
        LoadAssistanceSettings();
        board = GetNode<BattleBoard>("%Board");
        scroll = GetNode<ScrollContainer>("%Viewport");
        var window = GetWindow();
        windowSizing = new GameWindow(window, this);
        AttachFieldCursor(window);
        InitChrome();
        InitForecast();
        InitCommandButtons();
        InitViewLayout();
        InitDisplaySettings();
        messages = new ScriptMessageView { Field = board.MessageField, SpeakerPosition = board.SpeakerPosition,
            FastForwarding = () => board.SkipPresentation, TrySkip = () =>
        {
            if (playingIntroduction) skipIntroduction = true;
            if (storyScene != null) fastStory = true;
            return playingIntroduction || storyScene != null;
        } };
        GetNode<CanvasLayer>("CommandLayer").AddChild(messages);
        messages.VisibilityChanged += OnDialogueVisibilityChanged;
        var folder = GetNode<FileDialog>("%Folder");
        folder.DirSelected += selected => Run(async () =>
        {
            if (game == null || game.Stopped || await Dialog("重新开始", "载入所选目录并返回标题画面？", true))
                await OpenOriginalDirectory(selected,rememberDirectory:true);
        });
        GetNode<Button>("%TownSortie").Pressed += () => townInput?.TrySetResult(new(SortieAction));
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
        playOpeningMovie = OperatingSystem.IsWindowsVersionAtLeast(6,1);
        if (Directory.Exists(path)) Run(() => OpenOriginalDirectory(path));
        else
        {
            ShowView(GameView.Title);
            Callable.From(() => folder.PopupCenteredRatio(0.7f)).CallDeferred();
        }
        Refresh();
    }

    private static SystemRecordFile OpenSystemRecord() => new(ProjectSettings.GlobalizePath(UserData.GetPath("Niuniu.wa")));

    private Task OpenOriginalDirectory(string path,bool rememberDirectory = false) => UserData.IsBattleTest
        ? StartBattleTest(path,rememberDirectory) : OpenTitle(path,rememberDirectory);

    private void RememberOriginalDirectory(string path)
    {
        using var config = new ConfigFile();
        config.SetValue("original","directory",path);
        if (config.Save(Settings) != Error.Ok) GD.PushWarning("无法保存原版目录设置。");
    }

    private void OnDialogueVisibilityChanged()
    {
        bool showing = messages.Visible;
        if (!showing) refreshHoverAfterDialogue = true;
        if (smallWindow.Unfocusable != showing)
        {
            // An already focused embedded minimap keeps the keyboard grab until it is hidden.
            bool reopen = showing && smallWindow.Visible && smallWindow.IsEmbedded() && smallWindow.HasFocus();
            if (reopen) smallWindow.Hide();
            smallWindow.Unfocusable = showing;
            if (reopen) smallWindow.Show();
        }
        if (showing) GetWindow().GrabFocus();
    }

    public override void _ExitTree()
    {
        Engine.TimeScale = 1;
        var window = GetWindow();
        viewport?.Dispose();
        windowSizing?.Dispose();
        DetachFieldCursor(window);
    }

    private async void Run(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        Refresh();
        try
        {
            await action();
            if (game is not { Stopped:true }) return;
            if (UserData.IsBattleTest) await FinishBattleTest();
            else await ApplyCampaignExit(await ContinueCampaign());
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

    private OfficerWindow CreateOfficerWindow(Node owner)
    {
        var window = new OfficerWindow { Visible = false, ForceNative = true, ShowFutureStrategies = showFutureStrategies };
        owner.AddChild(window);
        window.Setup(game!,OfficerData,board,chromeArt!,Theme);
        return window;
    }

    private void Inspect(OfficerReading officer)
    {
        officerWindow ??= CreateOfficerWindow(this);
        officerWindow.Display(officer);
    }

    private string PhaseName() => game?.Phase switch { BattlePhase.Friend => "友军", BattlePhase.Enemy => "敌军", _ => "我军" };

    private void RefreshMapInput()
    {
        bool menuOpen = MainMenuOpen;
        if (menuOpen) ResetFieldCursor();
        // The native player input loop (0x44E1F4) resumes only after the entire action or script returns.
        board.SetMapInputEnabled(currentView == GameView.Battle && !busy && !menuOpen &&
            game is { Stopped:false, Phase:BattlePhase.Player });
    }

    private void Refresh()
    {
        if (board == null) return;
        RefreshMapInput();
        board.QueueRedraw();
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
        var leader = battle.ScriptActor(battle.Setup.LeaderId);
        var focus = leader is { Active:true } ? leader : battle.Actors.FirstOrDefault(a => a.Active && a.Data.Side < 2);
        if (focus != null) FocusCell(focus.Position);
    }

    private void FocusCell(Cell cell) => viewport.FocusCell(cell);

    private void BringCellIntoView(Cell cell) => viewport.BringCellIntoView(cell);

    private async Task<bool> Dialog(string title,string message,bool confirm = false,bool dismissOnFastForward = false,
        Window? owner = null,string? acceptText = null,bool rightClickCancels = false)
    {
        Node parent = (Node?)owner ?? this;
        bool skippable = dismissOnFastForward && !confirm;
        if (skippable && board.SkipPresentation) return true;
        // Before an original directory is available an error must still be readable.
        if (interfaceArt == null)
        {
            var fallback = new AcceptDialog { Title = title,DialogText = message,DialogAutowrap = true,Exclusive = true };
            var dismissed = new TaskCompletionSource<bool>();
            fallback.Confirmed += () => dismissed.TrySetResult(true);
            fallback.Canceled += () => dismissed.TrySetResult(false);
            parent.AddChild(fallback);
            fallback.PopupCenteredOnOwner(new(420,160));
            try { return await dismissed.Task; }
            finally { fallback.Hide(); fallback.QueueFree(); }
        }
        var layout = interfaceArt.Layout(confirm ? 340 : 339);
        var answer = new TaskCompletionSource<bool>();
        var buttons = new List<Button>();
        void Populate()
        {
            buttons.Add(layout.Button(confirm ? 6 : 1,() => answer.TrySetResult(true),acceptText));
            if (confirm) buttons.Add(layout.Button(7,() => answer.TrySetResult(false),acceptText == null ? null : "取消"));
            var body = layout.Text(1332,message.Trim().Replace("\r",""),wrap:true);
            // 0x46F335 measures the message in the same nine-point YaHei used to draw it.
            var font = body.GetThemeFont("font");
            int size = body.GetThemeFontSize("font_size");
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
        }
        var dialog = new Window { Visible = false,Exclusive = true };
        parent.AddChild(dialog);
        // Measure and position the controls after inheriting the dialog theme.
        layout.SetUpWindow(dialog,Theme,title,useTemplateFont:false,populate:Populate);
        dialog.CloseRequested += () => answer.TrySetResult(false);
        dialog.WindowInput += e =>
        {
            if (ChangeGameSpeed(e,dialog))
            {
                if (skippable && board.SkipPresentation) answer.TrySetResult(true);
                return;
            }
            if (e.IsActionPressed("ui_cancel") ||
                rightClickCancels && e is InputEventMouseButton { ButtonIndex: MouseButton.Right,Pressed:true })
            {
                dialog.SetInputAsHandled();
                answer.TrySetResult(false);
            }
        };
        dialog.PopupCenteredOnOwner();
        buttons[confirm && acceptText != null ? 1 : 0].GrabFocus();
        try { return await answer.Task; }
        finally { dialog.Hide(); dialog.QueueFree(); }
    }
}
