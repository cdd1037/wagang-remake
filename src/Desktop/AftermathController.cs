using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Desktop;

public partial class Battlefield
{
    private AftermathScene? storyScene;
    private bool fastStory;

    private async Task ContinueStory()
    {
        var battle = game!;
        bool minimap = smallWindow.Visible;
        bool gameOver = false;
        var horizontal = scroll.HorizontalScrollMode;
        var vertical = scroll.VerticalScrollMode;
        try
        {
            storyScene = battle.BeginStory(directory);
            smallWindow.Hide();
            officerWindow?.Hide();
            SetTownChrome(true);
            scroll.HorizontalScrollMode = scroll.VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever;
            board.BeginStoryView(directory,storyScene.Progress.View,storyScene.World.Portrait);
            board.TownAlignment = storyScene.Progress.Alignment;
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
                int previous = storyScene.Progress.Scene;
                gameOver = await PlayStorySection(battle,storyScene,clicked,optional);
                if (storyScene.Finished)
                {
                    storyScene.Progress.View = board.CaptureTown();
                    battle.FinishStory(storyScene);
                }
                if (!storyScene.HasTownActions || !battle.CanContinueStory || battle.Aftermath.Scene != previous) break;
                fastStory = false;
                storyScene = battle.BeginStory(directory);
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
            scroll.HorizontalScrollMode = horizontal;
            scroll.VerticalScrollMode = vertical;
            SetTownChrome(false);
            if (minimap) OpenMinimap();
        }
        if (gameOver && await Dialog("游戏结束","再玩一次吗？",confirm:true)) await Load(directory,false);
    }

    private const int LeaveTownView = -2, SortieAction = -3, BuyAction = -4, SellAction = -5, EquipAction = -6;
    private TaskCompletionSource<int>? townInput;

    private async Task<int> PickTownAction(AftermathScene scene)
    {
        var choices = scene.ClickablePeople();
        townInput = new();
        var controls = GetNode<Control>("%TownActions");
        board.ShowTownCommands(scene.TownToolbar,scene.HasSortie,scene.Flags);
        controls.Show();
        RefreshChrome();
        board.TownClicked = person => { if (choices.Contains(person)) townInput?.TrySetResult(person); };
        try { return await townInput.Task; }
        finally
        {
            board.TownClicked = null;
            townInput = null;
            GetNode<Control>("%TownCommandRow").Hide();
            controls.Hide();
            RefreshChrome();
        }
    }

    private async Task<bool> PlayStorySection(BattleSession battle,AftermathScene scene,int clicked,int[]? optional)
    {
        int answer = 0;
        bool gameOver = false;
        var walks = new List<EexInstruction>();
        async Task Walk()
        {
            if (walks.Count == 0) return;
            await board.WalkFigures(walks,() => fastStory);
            walks.Clear();
        }
        foreach (var op in scene.Play(() => answer,clicked,clicked == SortieAction,optional))
        {
            if (op.Code == 0x32) { walks.Add(op); continue; }
            await Walk();
            switch (op.Code)
            {
                case 0x12:
                    answer = await ScriptChoice(op.Args[1],op.Text,false);
                    break;
                case 0x6a: case 0x0f:
                    gameOver = op.Code == 0x6a;
                    await board.ShowScriptScreen(op.Code == 0x6a ? 7 : 6,"",() => fastStory);
                    break;
                case 0x22:
                    await board.ShowScriptMovie(directory,op.Args[0],() => fastStory);
                    break;
                case 0x3d:
                    if (!fastStory)
                    {
                        await Dialog("获得道具",$"得到了{battle.ItemName(op.Args[0])}！");
                        await ShowStackLimit(scene.World,op.Args[0]);
                    }
                    break;
                case 0x3b: break;
                case 0x14:
                    if (!fastStory) await ShowScript(op.Text);
                    break;
                case 0x15: break; // The unit dialogue handler only runs on a battlefield.
                case 0x16: case 0x69:
                    if (!fastStory) await ShowNotice(op.Text);
                    break;
                case 0x67:
                    await board.ShowChapter(op.Args[0],op.Text,() => fastStory);
                    break;
                case 0x3a:
                    await board.ShowAlignment(scene.Progress.Alignment,op.Args[1],() => fastStory);
                    break;
                case 0x2c:
                    await board.ShowNarration(op,() => fastStory,messageSpeed,waitForDialogue);
                    break;
                default: await board.StoryCommand(op,() => fastStory,scene.World.Portrait,scene.Graphic); break;
            }
            if (scene.IncomingEquipment is {} piece) await ShowOverflowShop(scene.World,piece);
        }
        await Walk();
        return gameOver;
    }
}
