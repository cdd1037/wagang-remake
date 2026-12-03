using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;
using Cell = (int X, int Y);

namespace Wagang.Desktop;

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
    private int displayedHeroLevel;
    private string directory = "";

    public override void _Ready()
    {
        board = GetNode<BattleBoard>("%Board");
        scroll = GetNode<ScrollContainer>("%Viewport");
        InitWindowSizing();
        end = GetNode<Button>("%End");
        InitChrome();
        InitForecast();
        InitCommandButtons();
        var folder = GetNode<FileDialog>("%Folder");
        GetNode<Button>("%ChooseDirectory").Pressed += () => folder.PopupCenteredRatio(0.7f);
        folder.DirSelected += selected => Run(async () =>
        {
            if (game == null || game.Stopped || await Dialog("重新开始", "载入目录并重新开始首战？", true))
                await Load(selected, true);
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
        if (Directory.Exists(path)) Run(() => Load(path, false));
        else Callable.From(() => folder.PopupCenteredRatio(0.7f)).CallDeferred();
        Refresh();
    }

    private async Task Load(string path, bool save, BattleSession? restored = null,bool entering = false)
    {
        var previous = game;
        try
        {
            var next = entering ? previous!.EnterBattle(path) : restored ?? new BattleSession(path);
            var map = next.Map;
            using var image = Image.CreateFromData(map.Columns * 48,map.Rows * 48,false,Image.Format.Rgb8,map.RenderRgb());
            var texture = ImageTexture.CreateFromImage(image);
            string optionsPath = Path.Combine(path,"savedata","Niuniu.wa");
            byte[] options = File.Exists(optionsPath) ? File.ReadAllBytes(optionsPath) : [];
            int moveSpeed = options.Length > 3 && options[3] <= 2 ? options[3] : 1;
            board.Bind(next, MovementSprites.Open(path), path, moveSpeed);
            GetNode<TextureRect>("%MapImage").Texture = texture;
            game = next;
            SetBattleExtent(new Vector2I(image.GetWidth(),image.GetHeight()));
            displayedHeroLevel = next.Actor(next.Opening.LeaderId).Level;
            directory = path;
            pickingSiege = false;
            officerWindow?.Hide();
            officerWindow?.QueueFree();
            officerWindow = null;
            officerRecords = null;
            dialogueFaces.Clear();
            board.BindMusic(path,options.Length <= 2 || (options[2] & 0x20) != 0,next.Music);
            BindCommandArt(path);
            BindChrome(path,next,options.Length > 2 && (options[2] & 0x80) != 0);
            if (save)
            {
                var config = new ConfigFile();
                config.SetValue("original","directory",path);
                if (config.Save(Settings) != Error.Ok) GD.PushWarning("无法保存原版目录设置。");
            }
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if (restored == null || entering)
            {
                FocusCell(next.Actor(next.Opening.FocusId).Position);
                playingOpening = true;
                skipOpening = OS.GetCmdlineUserArgs().Contains("--skip-opening");
                try
                {
                    await PlayScene(next.Events.Introduction);
                    await ResolveEvents();
                }
                finally
                {
                    playingOpening = skipOpening = false;
                    board.FinishOpening();
                }
            }
            FocusAvailableUnit(next);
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

    private async void Run(Func<Task> action)
    {
        if (busy) return;
        busy = true;
        Refresh();
        try { await action(); }
        finally { busy = false; Refresh(); }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (storyScene != null && input.IsActionPressed("ui_cancel"))
        {
            if (townInput != null) townInput.TrySetResult(LeaveTownView);
            else fastStory = true;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (playingOpening && input.IsActionPressed("ui_cancel"))
        {
            skipOpening = true;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (board.AdvanceDuel(input) || board.SkipRewardWait(input))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (!busy && game != null && !game.Stopped && game.Selected != null && input.IsActionPressed("ui_cancel"))
        {
            GetViewport().SetInputAsHandled();
            Run(Cancel);
        }
    }

    private async Task Cancel()
    {
        if (await CancelCommandTarget()) return;
        pickingSiege = false;
        game!.Cancel();
    }

    private Task StartSiege()
    {
        if (game!.CanSelectSiege())
        {
            game.PickAttack();
            pickingSiege = true;
        }
        return Task.CompletedTask;
    }

    private async Task OnCell(Cell pos, bool right)
    {
        if (game == null || game.Stopped || game.Phase != OpeningPhase.Player) return;
        var actor = game.At(pos);
        if (right)
        {
            if (game.Selected != null) await Cancel();
            else if (actor != null) await Inspect(actor);
            else await EndOrRestart();
            return;
        }
        if (await ResolveCommandTarget(pos)) return;
        switch (game.Input)
        {
            case PlayerInput.SelectUnit:
                if (actor?.Available == true) game.Select(actor);
                else if (actor != null) await Inspect(actor);
                else await ShowTerrain(pos);
                break;
            case PlayerInput.Move:
                var mover = game.Selected!;
                var origin = mover.Position;
                var path = game.PickDestination(pos);
                if (path == null) break;
                await board.Walk(mover,path,origin);
                break;
            case PlayerInput.Target:
                if (!game.CanAttack(game.Selected!, actor)) break;
                if (pickingSiege && !game.CanSiege(game.Selected!, actor)) break;
                await Fight(game.Selected!, actor!,pickingSiege);
                pickingSiege = false;
                await CompleteAction();
                break;
        }
    }

    private async Task CompleteAction()
    {
        game!.FinishPlayerAction();
        await ShowLevelGain();
        await ResolveEvents();
        if (game.Stopped) return;
        if (!game.Actors.Any(a => a.Available) && await Dialog("结束回合", "结束所有部队的命令吗？", true))
            await PlayPhases();
    }

    private async Task EndOrRestart()
    {
        if (game == null) return;
        if (game.CanEnterBattle) { await Load(directory,false,entering:true); return; }
        if (game.CanContinueStory) { await ContinueStory(); return; }
        if (game.Stopped) { await Load(directory,false); return; }
        if (game.Input != PlayerInput.SelectUnit) return;
        if (await Dialog("结束回合", "结束所有部队的命令吗？", true)) await PlayPhases();
    }

    private async Task PlayPhases()
    {
        officerWindow?.Hide();
        do
        {
            game!.AdvancePhase();
            Refresh();
            await ResolveEvents();
            foreach (var change in game.StartPhaseEffects())
            {
                if (!board.CellVisible(change.Actor.Position)) FocusCell(change.Actor.Position);
                await board.ShowPhaseChange(change);
            }
            if (game.Stopped || game.Phase == OpeningPhase.Player) break;
            while (game.AutomaticOrder().FirstOrDefault() is { } actor)
            {
                var origin = actor.Position;
                var (path,target) = game.PlanAndMove(actor);
                if (path.Count > 0 || target != null)
                {
                    FocusCell(actor.Position);
                    await board.Walk(actor,path,origin);
                    if (target != null && game.PlannedStrategy != null)
                    {
                        if (game.ExecutePlannedStrategy(actor,target) is { } cast)
                            await PresentCast(actor,target,cast);
                    }
                    else if (target != null)
                        await Fight(actor,target,game.CanAiSiege(actor,target));
                }
                await ShowLevelGain();
                await ResolveEvents();
                if (game.Stopped) return;
            }
        } while (!game!.Stopped);
        if (!game!.Stopped) FocusAvailableUnit(game);
    }

    private async Task Fight(BattleActor source, BattleActor target, bool siege = false)
    {
        var hits = siege ? game!.Siege(source,target) : game!.Strike(source,target);
        await PresentStrikes(hits);
    }

    private async Task PresentCast(BattleActor caster, BattleActor target, StrategyCast cast)
    {
        FocusCell(caster.Position);
        IReadOnlyList<GrowthChange> growth;
        try { await board.ShowCast(caster,cast,target,actor => FocusCell(actor.Position)); }
        finally { growth = game!.FinishCast(cast); }
        await board.ShowGrowth(growth,target);
    }

    private Task PresentStrikes(IReadOnlyList<CombatHit> hits, string technique = "")
    {
        return board.ShowStrikes(hits,hit =>
        {
            var defender = game!.Actor(hit.Defender);
            FocusCell(defender.Position);
        },technique,async hit =>
        {
            if (!hit.Critical) return;
            bool speaks = Random.Shared.Next(100) < 25;
            if (technique.Length > 0) speaks = hit.Attacker != 1;
            if (!speaks) return;
            officerRecords ??= new OfficerRecords(directory,chromeArt!.Engine);
            await Dialog(game!.Actor(hit.Attacker).Data.Name,officerRecords.CriticalLine(hit.Attacker));
        });
    }

    private async Task ShowLevelGain()
    {
        var hero = game!.Actor(game.Opening.LeaderId);
        if (hero.Level <= displayedHeroLevel) return;
        int oldLevel = displayedHeroLevel;
        displayedHeroLevel = hero.Level;
        await Dialog("等级上升", $"{hero.Data.Name}　Lv {oldLevel} → {hero.Level}");
    }

    private async Task ResolveEvents()
    {
        foreach (var e in game!.CheckEvents())
        {
            await PlayScene(e);
            board.QueueRedraw();
        }
    }

    private async Task PlayScene(EexSection e)
    {
        int choice = 0;
        foreach (var step in game!.Scene(e,() => choice))
        {
            if (skipOpening && step.Kind is not (SceneOp.Move or SceneOp.Music or SceneOp.DuelClose or SceneOp.Choice))
            {
                if (step.Kind == SceneOp.Spoils) game.AwardSpoils(game.PrepareSpoils(step.Value,step.Items!));
                else if (step.Kind == SceneOp.ResultBonus) game.ResultBonus();
                else game.ApplyStep(step);
                continue;
            }
            switch (step.Kind)
            {
                case SceneOp.Sound:
                    board.ScriptSound(step.Person,step.Value);
                    break;
                case SceneOp.Reward:
                    game.ApplyStep(step);
                    await Dialog("获得道具",$"得到了{game.ItemName(step.Value)}！");
                    break;
                case SceneOp.Defeat:
                    game.ApplyStep(step);
                    board.PlayMusic(255);
                    if (step.Text.Length == 0) await Dialog("战斗失败",game.VictoryText!);
                    return;
                case SceneOp.DuelSetup:
                    var left = game.Actor(step.Person);
                    var right = game.Actor(step.X);
                    await board.OpenDuel(left,right,SmallPortrait(left),SmallPortrait(right),step.Value);
                    break;
                case SceneOp.DuelEnter: case SceneOp.DuelStart: case SceneOp.DuelSpeech:
                case SceneOp.DuelAction: case SceneOp.DuelBlow: case SceneOp.DuelSpecial: case SceneOp.DuelWin:
                    await board.PlayDuel(step,() => skipOpening);
                    break;
                case SceneOp.DuelClose:
                    board.CloseDuel();
                    game.ApplyStep(step);
                    if (!skipOpening && step.Value > 0)
                        await board.ShowOpeningBanner($"{game.Actor(step.Person).Data.Name}　经验 +{step.Value}");
                    break;
                case SceneOp.BattleStart:
                    await board.ShowOpeningBanner("开始作战");
                    break;
                case SceneOp.StageDamage:
                    var hurt = game.Actor(step.Person);
                    int before = hurt.HP;
                    game.ApplyStep(step);
                    await board.ShowScriptDamage(hurt,before);
                    break;
                case SceneOp.Face:
                    board.EndPose(game.Actor(step.Person));
                    game.ApplyStep(step);
                    break;
                case SceneOp.Say:
                    await ShowScript(e.Title,step.Text);
                    break;
                case SceneOp.Delay:
                    if (step.Value > 0) await ToSignal(GetTree().CreateTimer(step.Value/10.0),SceneTreeTimer.SignalName.Timeout);
                    break;
                case SceneOp.Music:
                    game.ApplyStep(step);
                    board.PlayMusic(step.Value);
                    break;
                case SceneOp.Action:
                    var performer = game.Actor(step.Person);
                    if (performer.Active)
                    {
                        FocusCell(performer.Position);
                        await board.ScriptAction(performer,step.Value,step.X != 0,step.Y != 0);
                    }
                    break;
                case SceneOp.Retire:
                    var departing = game.Actor(step.Person);
                    if (!board.CellVisible(departing.Position)) FocusCell(departing.Position);
                    await board.Withdraw(departing,step.Value);
                    game.ApplyStep(step);
                    break;
                case SceneOp.CellEffect:
                    await board.PlayCellEffect(step.Value,[(step.X,step.Y)]);
                    break;
                case SceneOp.Focus:
                    FocusCell(step.Person >= 0 ? game!.Actor(step.Person).Position : (step.X,step.Y));
                    break;
                case SceneOp.Reveal:
                case SceneOp.Revive:
                    game!.ApplyStep(step);
                    FocusCell(game.Actor(step.Person).Position);
                    await board.ShowEntry(step.Kind == SceneOp.Reveal);
                    break;
                case SceneOp.Move:
                    var actor = game!.Actor(step.Person);
                    var origin = actor.Position;
                    board.EndPose(actor);
                    var path = game.MoveForScene(actor,(step.X,step.Y));
                    if (!skipOpening)
                    {
                        FocusCell((step.X,step.Y));
                        await board.Walk(actor,path,origin);
                    }
                    if (step.Value is >= 0 and < 4) actor.Facing = step.Value;
                    break;
                case SceneOp.Choice:
                    choice = await ScriptChoice(e.Title,step.Text);
                    break;
                case SceneOp.ResultBonus:
                    if (game!.ResultBonus() is string bonus) await Dialog("能力提升",bonus);
                    break;
                case SceneOp.Spoils:
                    var spoils = game!.PrepareSpoils(step.Value,step.Items!);
                    await board.ShowSpoils(spoils);
                    game.AwardSpoils(spoils);
                    break;
                case SceneOp.FlashArea:
                    game!.ApplyStep(step);
                    await ShowGoalArea();
                    break;
                case SceneOp.FadeToBlack:
                    await board.FadeOutBattle();
                    break;
                case SceneOp.Victory:
                    game!.ApplyStep(step);
                    board.QueueRedraw();
                    if (await Dialog("瓦岗山异闻录","保存过关进度吗？",true)) await ChooseBattleSave(true);
                    return;
                default:
                    game!.ApplyStep(step);
                    if (step.Kind == SceneOp.Goal) await ShowScript("作战目标",step.Text);
                    break;
            }
            board.QueueRedraw();
            Refresh();
        }
    }

    private async Task<int> ScriptChoice(string title,string text,bool useMinimap = true)
    {
        bool mapWasVisible = useMinimap && ShowChoiceMinimap();
        var window = new Window { Title = title, Transient = true, Exclusive = true,
            Unresizable = true, Size = new Vector2I(288,112) };
        var choices = new VBoxContainer();
        window.AddChild(choices);
        choices.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var result = new TaskCompletionSource<int>();
        string[] options = text.Replace("\r","").Split('\n',StringSplitOptions.RemoveEmptyEntries);
        for (int i = 0; i < options.Length; i++)
        {
            int number = i + 1;
            var button = new Button { Text = options[i], SizeFlagsVertical = SizeFlags.ExpandFill };
            button.Pressed += () => result.TrySetResult(number);
            choices.AddChild(button);
        }
        AddChild(window);
        window.PopupCentered();
        choices.GetChild<Button>(0).GrabFocus();
        int choice = await result.Task;
        window.Hide();
        window.QueueFree();
        if (useMinimap) RestoreChoiceMinimap(mapWasVisible);
        return choice;
    }

    private async Task ShowConditions()
    {
        await Dialog(game!.VictoryText == null ? "胜利条件" : "战果", game.VictoryText ?? game.Conditions);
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

    private readonly Dictionary<int,Texture2D> dialogueFaces = new();
    private Texture2D? SmallPortrait(BattleActor actor)
    {
        officerRecords ??= new OfficerRecords(directory,chromeArt!.Engine);
        int face = OfficerRecords.Portrait(actor.Data.PersonId,actor.Portrait);
        return OriginalArt.Bitmap(officerRecords.Faces.Read(2,2301+face));
    }

    private Texture2D? SpeakerPortrait(string speaker)
    {
        if (storyScene != null) return StoryFace(storyScene.Speaker(speaker));
        var actor = game!.Actors.FirstOrDefault(u => u.Data.Name == speaker);
        if (actor == null) return null;
        return FaceTexture(OfficerRecords.Portrait(actor.Data.PersonId,actor.Portrait));
    }

    private Texture2D? FaceTexture(int face)
    {
        if (!dialogueFaces.TryGetValue(face,out var image))
        {
            officerRecords ??= new OfficerRecords(directory,chromeArt!.Engine);
            image = OriginalArt.Bitmap(officerRecords.Faces.Read(2,301+face));
            if (image != null) dialogueFaces.Add(face,image);
        }
        return image;
    }

    private async Task ShowScript(string title, string text)
    {
        if (!text.StartsWith('&')) { await Dialog(title,text); return; }
        foreach (var speech in text.Split('&',StringSplitOptions.RemoveEmptyEntries))
        {
            if (skipOpening || fastStory) return;
            int line = speech.IndexOf('\n');
            if (line >= 0)
            {
                string speaker = speech[..line].Trim();
                await Dialog(speaker,speech[(line + 1)..],portrait:SpeakerPortrait(speaker));
            }
            else await Dialog(title,speech);
        }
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
            officerRecords ??= new OfficerRecords(directory, chromeArt!.Engine);
            officerWindow = new OfficerWindow { Visible = false, ForceNative = true };
            AddChild(officerWindow);
            officerWindow.Setup(game!,officerRecords,board);
        }
        if (!officerWindow.Visible) ScaleNativeWindow(officerWindow,desktopScale);
        officerWindow.Display(actor);
        return Task.CompletedTask;
    }

    private string PhaseName() => game?.Phase switch { OpeningPhase.Friend => "友军", OpeningPhase.Enemy => "敌军", _ => "我军" };

    private void Refresh()
    {
        if (board == null) return;
        board.AllowEdgeScroll = !busy && game is { Stopped:false, Phase:OpeningPhase.Player } && game.Input != PlayerInput.Command;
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

    private async Task<bool> Dialog(string title,string message,bool confirm = false, Texture2D? portrait = null)
    {
        AcceptDialog dialog = confirm ? new ConfirmationDialog() : new AcceptDialog();
        dialog.Title = title.Trim();
        string body = message.Trim().Replace("\r","");
        if (portrait == null)
        {
            dialog.DialogText = body;
            dialog.DialogAutowrap = true;
        }
        else
        {
            var row = new HBoxContainer();
            dialog.AddChild(row);
            row.AddChild(new TextureRect { Texture = portrait, CustomMinimumSize = new Vector2(120,120),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
            row.AddChild(new Label { Text = body, AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        }
        dialog.Transient = true;
        dialog.Exclusive = true;
        dialog.OkButtonText = "确定";
        if (dialog is ConfirmationDialog confirmation) confirmation.CancelButtonText = "取消";
        var answer = new TaskCompletionSource<bool>();
        if (storyScene != null)
            dialog.AddButton("快进本段",true).Pressed += () =>
            {
                fastStory = true;
                answer.TrySetResult(true);
            };
        if (playingOpening)
            dialog.AddButton("跳过开场",true).Pressed += () =>
            {
                skipOpening = true;
                answer.TrySetResult(true);
            };
        dialog.Confirmed += () => answer.TrySetResult(true);
        dialog.Canceled += () => answer.TrySetResult(false);
        AddChild(dialog);
        dialog.PopupCentered(new Vector2I(Math.Min(480,(int)GetViewportRect().Size.X), 230));
        bool accepted = await answer.Task;
        dialog.Hide();
        dialog.QueueFree();
        return accepted;
    }
}
