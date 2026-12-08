using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private StoryScene? storyScene;
    private bool fastStory;
    private LoadedCampaign? pendingTownLoad;

    private bool SkipStoryPresentation() => fastStory || board.SkipPresentation;

    private enum StoryExit { Continue, Title, Quit }

    private async Task<StoryExit> ContinueStory()
    {
        while (game is { CanContinueStory:true } session)
        {
            var previous = session.Story;
            var exit = await PlayStoryScene();
            if (pendingTownLoad is {} saved)
            {
                pendingTownLoad = null;
                if (!await BindSavedCampaign(saved)) return StoryExit.Continue;
                continue;
            }
            if (exit != StoryExit.Continue) return exit;
            if (!session.InPrologue) break;
            if (session.FinishPrologue())
            {
                await PlayBattleIntroduction(session);
                if (!session.Stopped) FocusAvailableUnit(session);
                return StoryExit.Continue;
            }
            if (ReferenceEquals(session.Story,previous) || !session.CanContinueStory) return StoryExit.Title;
        }
        if (game?.CanEnterBattle == true) await LoadBattle(directory,entering:true);
        return StoryExit.Continue;
    }

    private async Task<StoryExit> PlayStoryScene()
    {
        var battle = game!;
        bool minimap = smallWindow.Visible;
        StoryExit exit = StoryExit.Continue;
        var previousView = currentView;
        Vector2? previousCenter = previousView == GameView.Battle ? viewport.Center : null;
        try
        {
            storyScene = battle.BeginStory(directory);
            smallWindow.Hide();
            officerWindow?.Hide();
            board.BeginStoryView(directory,storyScene.Progress.View,storyScene.World.Portrait,storyScene.Progress.Alignment);
            ShowView(GameView.Story);
            while (true)
            {
                int clicked = -1;
                if (storyScene.WaitsForInput)
                {
                    clicked = await PickTownAction(storyScene);
                    if (clicked == LeaveTownView) break;
                    if (clicked is BuyAction or SellAction or EquipAction)
                    {
                        try
                        {
                            if (clicked == EquipAction) await ShowTownEquipment(storyScene);
                            else await ShowTownShop(storyScene.OpenShop(clicked == BuyAction));
                        }
                        finally
                        {
                            if (storyScene.InventoryChanged) storyScene.FinishInventoryChanges(board.CaptureTown());
                        }
                        if (storyScene.InventoryChanged) storyScene = battle.BeginStory(directory);
                        continue;
                    }
                }
                int[]? optional = null;
                if (clicked == SortieAction)
                {
                    var plan = storyScene.World.SortiePlan();
                    optional = await ChooseSortie(plan,storyScene.World,storyScene.Progress.ScriptNumber/2);
                    if (optional == null) continue;
                }
                int previousScript = storyScene.Progress.ScriptNumber;
                int previousScene = storyScene.Progress.Scene;
                bool gameOver = await PlayStorySection(battle,storyScene,clicked,optional);
                if (storyScene.Finished)
                {
                    storyScene.Progress.View = board.CaptureTown();
                    battle.FinishStory(storyScene);
                }
                if (gameOver)
                {
                    exit = await ConfirmGameOver(SkipStoryPresentation) ? StoryExit.Title : StoryExit.Quit;
                    break;
                }
                if (storyScene.AutomaticContinuation(directory) is {} next)
                {
                    storyScene = next;
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    continue;
                }
                if (!battle.CanContinueStory) break;
                var checkpoint = battle.Story;
                bool advanced = storyScene.Finished && (checkpoint.NextFile.HasValue ||
                    checkpoint.ScriptNumber != previousScript || checkpoint.Scene != previousScene);
                if (!storyScene.HasTownActions && !advanced) break;
                fastStory = false;
                storyScene = battle.BeginStory(directory);
                if (advanced && checkpoint.NextFile.HasValue)
                {
                    board.EndStoryView();
                    board.BeginStoryView(directory,storyScene.Progress.View,storyScene.World.Portrait,storyScene.Progress.Alignment);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            await Dialog("读取战后剧情失败",ex.Message);
        }
        finally
        {
            storyScene = null;
            fastStory = false;
            board.EndStoryView();
            if (exit == StoryExit.Continue)
            {
                ShowView(previousView,cameraCenter:previousCenter);
                if (previousView == GameView.Battle && minimap)
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    OpenMinimap();
                }
            }
        }
        if (exit == StoryExit.Quit) GetTree().Quit();
        return exit;
    }

    private Task<bool> ConfirmGameOver(Func<bool> fast)
    {
        smallWindow.Hide();
        officerWindow?.Hide();
        GetNode<StoryHeader>("%StoryHeader").SetContent(null);
        ShowView(GameView.GameOver);
        return board.ShowGameOver(fast,() => Dialog("瓦岗山异闻录","再玩一次吗？",confirm:true));
    }

    private const int LeaveTownView = -2, SortieAction = -3, BuyAction = -4, SellAction = -5, EquipAction = -6;
    private TaskCompletionSource<int>? townInput;

    private bool UpdateTownHover(bool overBoard)
    {
        if (overBoard && !townReport && townInput is { Task.IsCompleted:false } &&
            storyScene is { World.TownInteractionEnabled:true } scene &&
            board.TownFigureAt(board.GetLocalMousePosition()) is {} figure)
        {
            string name = (uint)figure.Person < game!.Data.People.Count
                ? scene.World.PersonDisplayName(figure.Person) : "";
            board.SetTownHoverLabel(name,figure.Position);
            return figure.Person > 0;
        }

        board.SetTownHoverLabel();
        return false;
    }

    private async Task<int> PickTownAction(StoryScene scene)
    {
        var choices = scene.ClickablePeople();
        townInput = new();
        board.ShowTownCommands(scene.TownToolbar,scene.HasSortie,scene.Flags);
        RefreshChrome();
        board.TownClicked = person => { if (!townReport && choices.Contains(person)) townInput?.TrySetResult(person); };
        board.TownOfficerClicked = figure =>
        {
            int person = figure & 0xfff;
            if (!townReport && scene.World.TownInteractionEnabled && person < 0xff && scene.World.Field(person,16) == 0)
                Inspect(new OfficerReading(scene.World,person));
        };
        try { return await townInput.Task; }
        finally
        {
            board.TownClicked = null;
            board.TownOfficerClicked = null;
            board.SetTownHoverLabel();
            officerWindow?.Hide();
            townInput = null;
            GetNode<Control>("%TownCommandRow").Hide();
            RefreshChrome();
        }
    }

    private async Task<bool> PlayStorySection(CampaignSession battle,StoryScene scene,int clicked,int[]? optional)
    {
        int answer = 0;
        bool gameOver = false;
        var walks = new List<EexInstruction>();
        async Task Walk()
        {
            if (walks.Count == 0) return;
            await board.WalkFigures(walks,SkipStoryPresentation);
            walks.Clear();
        }
        foreach (var op in scene.Play(() => answer,clicked,clicked == SortieAction,optional))
        {
            if (op.Code == 0x32) { walks.Add(op); continue; }
            await Walk();
            switch (op.Code)
            {
                case 0x12:
                    answer = await scene.ChooseOption(op,() => ScriptChoice(op.Args[1],op.Text,false),
                        warning => Dialog("提供仙果",warning,confirm:true));
                    break;
                case 0x6a:
                    gameOver = true;
                    break;
                case 0x0f:
                    await board.ShowScriptScreen(6,"",SkipStoryPresentation);
                    break;
                case 0x22:
                    await board.ShowScriptMovie(directory,op.Args[0],SkipStoryPresentation);
                    break;
                case 0x3d:
                    if (!SkipStoryPresentation())
                    {
                        await Dialog("获得道具",$"得到了{battle.ItemName(op.Args[0])}！",dismissOnFastForward:true);
                        await ShowStackLimit(scene.World,op.Args[0]);
                    }
                    break;
                case 0x3b: break;
                case 0x14:
                    await ShowScript(op.Text);
                    break;
                case 0x15: break; // The unit dialogue handler only runs on a battlefield.
                case 0x16: case 0x69:
                    await ShowNotice(op.Text);
                    break;
                case 0x67:
                    await board.ShowChapter(op.Args[0],op.Text,SkipStoryPresentation);
                    break;
                case 0x3a:
                    await board.ShowAlignment(scene.Progress.Alignment,op.Args[1]);
                    break;
                case 0x17: case 0x18:
                    await board.StoryCommand(op,SkipStoryPresentation,scene.World.Portrait,scene.Graphic);
                    string notice = op.Code == 0x17 ? op.Text.Split("\n&",2)[0] : op.Text;
                    if (!SkipStoryPresentation() && notice.Length != 0)
                        await messages.Talk(notice,true,messageSpeed+1,SkipCaption,isNotice:true,story:true);
                    break;
                case 0x2c:
                    await board.ShowNarration(op,SkipStoryPresentation,messageSpeed,waitForDialogue);
                    break;
                default: await board.StoryCommand(op,SkipStoryPresentation,scene.World.Portrait,scene.Graphic); break;
            }
            if (scene.IncomingEquipment is {} piece) await ShowOverflowShop(scene.World,piece);
        }
        await Walk();
        return gameOver;
    }
}
