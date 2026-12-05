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

public partial class Battlefield : VBoxContainer
{
    private const string Settings = "user://original.cfg";
    private static readonly string[] TerrainNames = "平原 草原 树林 荒地 山地 岩山 山崖 雪原 桥梁 浅滩 沼泽 池塘 小河 大河 栅栏 城墙 城内 城门 城池 关隘 鹿砦 村庄 兵营 民居 宝物库 云梯 火 船 祭坛 地下".Split(' ');
    private BattleSession? game;
    private BattleBoard board = null!;
    private ScrollContainer scroll = null!;
    private Button end = null!;
    private bool busy, playingOpening, skipOpening;
    private bool pickingSiege;
    private OfficerWindow? officerWindow;
    private OfficerRecords? officerRecords;
    private OfficerRecords OfficerData => officerRecords ??= new(game!.Data, chromeArt!.Engine);
    private string directory = "";
    private ScriptMessageView messages = null!;
    private Texture2D[] cursorFrames = [];
    private Sprite2D fieldCursor = null!;
    private bool pointerInWindow;
    private int messageSpeed;
    private bool waitForDialogue;

    public override void _Ready()
    {
        board = GetNode<BattleBoard>("%Board");
        scroll = GetNode<ScrollContainer>("%Viewport");
        fieldCursor = GetNode<Sprite2D>("%FieldCursor");
        var window = GetWindow();
        window.MouseEntered += PointerEntered;
        window.MouseExited += PointerExited;
        pointerInWindow = window.GuiGetHoveredControl() != null ||
            DisplayServer.GetWindowAtScreenPosition(DisplayServer.MouseGetPosition()) == window.GetWindowId();
        InitWindowSizing();
        end = GetNode<Button>("%End");
        InitChrome();
        InitForecast();
        InitCommandButtons();
        messages = new ScriptMessageView { Field = board.MessageField, SpeakerPosition = board.SpeakerPosition, Skip = () =>
        {
            if (playingOpening) skipOpening = true;
            if (storyScene != null) fastStory = true;
        } };
        GetNode<CanvasLayer>("CommandLayer").AddChild(messages);
        messages.VisibilityChanged += () =>
        {
            // An already focused embedded minimap keeps the keyboard grab until it is hidden.
            bool reopen = messages.Visible && smallWindow.Visible && smallWindow.HasFocus();
            if (reopen) smallWindow.Hide();
            smallWindow.Unfocusable = messages.Visible;
            if (reopen) smallWindow.Show();
            if (messages.Visible) GetWindow().GrabFocus();
        };
        var folder = GetNode<FileDialog>("%Folder");
        GetNode<Button>("%ChooseDirectory").Pressed += () => folder.PopupCenteredRatio(0.7f);
        folder.DirSelected += selected => Run(async () =>
        {
            if (game == null || game.Stopped || await Dialog("重新开始", "载入目录并重新开始首战？", true))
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
            if (!busy && game?.Input == PlayerInput.SelectUnit && x >= 0)
                officerWindow?.Follow(game.At((x,y)));
        };
        var config = new ConfigFile();
        string project = OS.HasFeature("editor") ? ProjectSettings.GlobalizePath("res://") : Path.GetDirectoryName(OS.GetExecutablePath())!;
        string path = config.Load(Settings) == Error.Ok && config.HasSectionKey("original","directory")
            ? config.GetValue("original","directory").AsString()
            : Path.GetFullPath(Path.Combine(project, "..", "game"));
        var arguments = OS.GetCmdlineUserArgs();
        bool directBattle = arguments.Contains("--skip-opening") || arguments.Contains("--battle-opening");
        if (Directory.Exists(path)) Run(() => directBattle ? Load(path,false) : OpenTitle(path));
        else Callable.From(() => folder.PopupCenteredRatio(0.7f)).CallDeferred();
        Refresh();
    }

    private async Task Load(string path, bool save, BattleSession? restored = null,bool entering = false)
    {
        var previous = game;
        try
        {
            var systemFile = entering ? previous!.SystemFile! :
                new SystemRecordFile(ProjectSettings.GlobalizePath("user://Niuniu.wa"));
            var next = entering ? await previous!.EnterBattle(path,plan => ChooseSortie(plan,previous.World,previous.Aftermath.NextFile!.Value/2)) :
                restored ?? new BattleSession(path,systemFile);
            if (next == null) return;
            next.SystemFile = systemFile;
            var map = next.Map;
            using var image = Image.CreateFromData(map.Columns * 48,map.Rows * 48,false,Image.Format.Rgb8,map.RenderRgb());
            var texture = ImageTexture.CreateFromImage(image);
            var options = LoadDisplayOptions();
            messageSpeed = options.MessageSpeed;
            waitForDialogue = options.WaitForDialogue;
            board.Bind(next, MovementSprites.Open(path), path, options.MoveSpeed, options.Sound);
            GetNode<TextureRect>("%MapImage").Texture = texture;
            game = next;
            SetBattleExtent(new Vector2I(image.GetWidth(),image.GetHeight()));
            board.LevelReport = ShowLevelGain;
            directory = path;
            pickingSiege = false;
            officerWindow?.Hide();
            officerWindow?.QueueFree();
            officerWindow = null;
            officerRecords = null;
            dialogueFaces.Clear();
            board.BindMusic(path,options.Music,next.Music);
            BindCommandArt(path);
            BindChrome(path,next,options);
            var marks = new NativeResources(OriginalFiles.Resolve(path,"mark.wa"));
            messages.BindPortraitArt(marks,chromeArt!,resetSpeakers:!entering);
            if (save)
            {
                var config = new ConfigFile();
                config.SetValue("original","directory",path);
                if (config.Save(Settings) != Error.Ok) GD.PushWarning("无法保存原版目录设置。");
            }
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if (restored == null || entering) await PlayBattleIntroduction(next);
            if (restored == null && !next.Stopped && next.Phase == OpeningPhase.Player && !next.Actors.Any(actor => actor.Available))
                await PlayPhases();
            else FocusAvailableUnit(next);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            if (entering && previous != null) await Load(path,false,previous);
            else game = null;
            GD.PushError(e.Message);
            await Dialog("读取原版战场失败",e.Message);
        }
        Refresh();
    }

    private async Task PlayBattleIntroduction(BattleSession battle)
    {
        FocusCell(battle.Actor(battle.Opening.FocusId).Position);
        playingOpening = true;
        skipOpening = OS.GetCmdlineUserArgs().Contains("--skip-opening");
        try
        {
            await PlayScene(battle.Events.Introduction);
            await ResolveEvents();
            if (!skipOpening && !battle.Stopped) await board.ShowPhaseBanner(battle.Phase);
        }
        finally
        {
            playingOpening = skipOpening = false;
            board.FinishOpening();
        }
    }

    public override void _Process(double delta)
    {
        if (!pointerInWindow || game == null || cursorFrames.Length == 0 || !board.InVisibleMap(GetGlobalMousePosition()))
        {
            HideFieldCursor();
            return;
        }
        fieldCursor.Position = fieldCursor.GetGlobalMousePosition();
        fieldCursor.Texture = cursorFrames[messages.CursorFrame];
        if (!fieldCursor.Visible)
        {
            Input.MouseMode = Input.MouseModeEnum.Hidden;
            fieldCursor.Show();
        }
    }

    private void PointerEntered() => pointerInWindow = true;

    private void PointerExited()
    {
        pointerInWindow = false;
        HideFieldCursor();
    }

    private void HideFieldCursor()
    {
        if (!fieldCursor.Visible) return;
        fieldCursor.Hide();
        Input.MouseMode = Input.MouseModeEnum.Visible;
    }

    public override void _ExitTree()
    {
        var window = GetWindow();
        window.MouseEntered -= PointerEntered;
        window.MouseExited -= PointerExited;
        HideFieldCursor();
    }

    private async void Run(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        Refresh();
        try { await action(); }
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
        FocusCell((FocusAxis(cells.Min(c => c.X), cells.Max(c => c.X)),
                   FocusAxis(cells.Min(c => c.Y), cells.Max(c => c.Y))));
        await board.FlashGoal();
    }

    private string TerrainName(Cell pos)
    {
        int id = game!.Terrain(pos);
        return id < TerrainNames.Length ? game.World.Tables.TerrainName(id,TerrainNames[id]) : $"地形 {id}";
    }

    private Task Inspect(BattleActor actor)
    {
        if (officerWindow == null)
        {
            var records = OfficerData;
            officerWindow = new OfficerWindow { Visible = false, ForceNative = true };
            AddChild(officerWindow);
            officerWindow.Setup(game!,records,board,chromeArt!,Theme);
        }
        officerWindow.Display(actor);
        return Task.CompletedTask;
    }

    private string PhaseName() => game?.Phase switch { OpeningPhase.Friend => "友军", OpeningPhase.Enemy => "敌军", _ => "我军" };

    private void Refresh()
    {
        if (board == null) return;
        // The native player input loop (0x44E1F4) resumes only after the entire action or script returns.
        board.SetMapInputEnabled(!busy && game is { Stopped:false, Phase:OpeningPhase.Player });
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

    private void FocusAvailableUnit(BattleSession battle)
    {
        var leader = battle.Actor(battle.Opening.LeaderId);
        var focus = leader.Active ? leader : battle.Actors.FirstOrDefault(a => a.Active && a.Data.Side < 2);
        if (focus != null) FocusCell(focus.Position);
    }

    private void FocusCell(Cell cell)
    {
        scroll.ScrollHorizontal = (cell.X * 48 + 24) - (int)scroll.Size.X / 2;
        scroll.ScrollVertical = (cell.Y * 48 + 24) - (int)scroll.Size.Y / 2;
    }

    private void BringCellIntoView(Cell cell)
    {
        int columns = Math.Max(1,(int)scroll.Size.X/48), rows = Math.Max(1,(int)scroll.Size.Y/48);
        scroll.ScrollHorizontal = Math.Clamp(scroll.ScrollHorizontal,48*(cell.X-columns+1),48*cell.X);
        scroll.ScrollVertical = Math.Clamp(scroll.ScrollVertical,48*(cell.Y-rows+1),48*cell.Y);
    }

    private async Task<bool> Dialog(string title,string message,bool confirm = false)
    {
        // Before an original directory is available an error must still be readable.
        if (chromeArt == null)
        {
            var fallback = new AcceptDialog { Title = title,DialogText = message,DialogAutowrap = true,Exclusive = true };
            var dismissed = new TaskCompletionSource<bool>();
            fallback.Confirmed += () => dismissed.TrySetResult(true);
            fallback.Canceled += () => dismissed.TrySetResult(false);
            AddChild(fallback);
            fallback.PopupCentered(new(420,160));
            try { return await dismissed.Task; }
            finally { fallback.Hide(); fallback.QueueFree(); }
        }
        var layout = chromeArt.Layout(confirm ? 340 : 339);
        var answer = new TaskCompletionSource<bool>();
        var buttons = new List<Button> { layout.Button(confirm ? 6 : 1,() => answer.TrySetResult(true)) };
        if (confirm) buttons.Add(layout.Button(7,() => answer.TrySetResult(false)));
        if (SkipCaption.Length > 0 && !townReport)
        {
            var extra = layout.Place(layout.Bounds(confirm ? 6 : 1),new Button { Text = SkipCaption });
            extra.Pressed += () =>
            {
                if (playingOpening) skipOpening = true;
                else fastStory = true;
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
        dialog.WindowInput += e => { if (e.IsActionPressed("ui_cancel")) { dialog.SetInputAsHandled(); answer.TrySetResult(false); } };
        dialog.PopupCentered();
        buttons[0].GrabFocus();
        try { return await answer.Task; }
        finally { dialog.Hide(); dialog.QueueFree(); }
    }
}
