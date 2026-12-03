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

    private Texture2D? StoryFace(int person)
    {
        if (storyScene == null || person < 0) return null;
        return FaceTexture(OfficerRecords.Portrait(person,storyScene.Face(person)));
    }

    private async Task ContinueStory()
    {
        var battle = game!;
        bool minimap = smallWindow.Visible;
        try
        {
            storyScene = battle.BeginStory(directory);
            smallWindow.Hide();
            officerWindow?.Hide();
            board.BeginStoryView(directory,storyScene.Progress.View,StoryFace);
            while (true)
            {
                int clicked = -1;
                if (storyScene.WaitsForInput)
                {
                    clicked = await PickTownAction(storyScene);
                    if (clicked == LeaveTownView) break;
                }
                int[]? optional = null;
                if (clicked == SortieAction)
                {
                    var plan = storyScene.World.SortiePlan();
                    optional = await ChooseSortie(plan,storyScene.World.PersonName);
                    if (optional == null) continue;
                }
                int previous = storyScene.Progress.Scene;
                await PlayStorySection(battle,storyScene,clicked,optional);
                if (storyScene.Finished)
                {
                    storyScene.Progress.View = board.CaptureTown();
                    battle.FinishStory(storyScene);
                }
                if (!storyScene.WaitsForInput || !battle.CanContinueStory || battle.Aftermath.Scene != previous) break;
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
            if (minimap) OpenMinimap();
        }
    }

    private const int LeaveTownView = -2, SortieAction = -3;
    private TaskCompletionSource<int>? townInput;

    private async Task<int> PickTownAction(AftermathScene scene)
    {
        var choices = scene.ClickablePeople();
        townInput = new();
        var controls = GetNode<Control>("%TownActions");
        var sortie = GetNode<Button>("%TownSortie");
        sortie.Visible = scene.HasSortie;
        controls.Show();
        board.TownClicked = person => { if (choices.Contains(person)) townInput?.TrySetResult(person); };
        try { return await townInput.Task; }
        finally
        {
            board.TownClicked = null;
            townInput = null;
            controls.Hide();
        }
    }

    private async Task<int[]?> ChooseSortie(SortiePlan plan,Func<int,string> name)
    {
        if (plan.Optional.Length == 0) return [];
        var selected = new List<int>();
        var window = new Window { Title = "选择出战武将",Transient = true,Exclusive = true,Size = new(320,400) };
        var content = new VBoxContainer();
        window.AddChild(content);
        content.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var scrollList = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        content.AddChild(scrollList);
        var list = new VBoxContainer();
        scrollList.AddChild(list);
        foreach (int id in plan.Forced) list.AddChild(new Label { Text = $"{name(id)}　必出" });
        var done = new Button { Disabled = plan.Forced.Length == 0 };
        var buttons = new List<CheckButton>();
        void Update()
        {
            int count = plan.Forced.Length+selected.Count;
            done.Text = $"出战　{count} / {plan.Maximum}";
            done.Disabled = count == 0;
            foreach (var button in buttons) button.Disabled = count == plan.Maximum && !button.ButtonPressed;
        }
        foreach (int id in plan.Optional)
        {
            var button = new CheckButton { Text = name(id) };
            button.Toggled += value =>
            {
                if (value) selected.Add(id); else selected.Remove(id);
                Update();
            };
            list.AddChild(button);
            buttons.Add(button);
        }
        var result = new TaskCompletionSource<int[]?>();
        done.Pressed += () => result.TrySetResult(selected.ToArray());
        window.CloseRequested += () => result.TrySetResult(null);
        content.AddChild(done);
        Update();
        AddChild(window);
        window.PopupCentered();
        try { return await result.Task; }
        finally { window.Hide(); window.QueueFree(); }
    }

    private async Task PlayStorySection(BattleSession battle,AftermathScene scene,int clicked,int[]? optional)
    {
        int answer = 0;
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
                    answer = await ScriptChoice(scene.Title,op.Text,false);
                    break;
                case 0x6a: case 0x0f:
                    board.PlayMusic(255);
                    await Dialog(scene.Title,op.Code == 0x6a ? "游戏结束" : "全剧终");
                    break;
                case 0x3d:
                    if (!fastStory) await Dialog("获得道具",$"得到了{battle.ItemName(op.Args[0])}！");
                    break;
                case 0x14: case 0x15: case 0x16: case 0x69:
                    if (!fastStory) await ShowScript(scene.Title,op.Text);
                    break;
                case 0x67:
                    if (!fastStory) await Dialog($"第 {op.Args[0]} 章",op.Text);
                    break;
                case 0x3a:
                    if (!fastStory) await Dialog("路线倾向",$"{scene.Progress.Alignment} / 100");
                    break;
                default: await board.StoryCommand(op,() => fastStory,StoryFace,scene.Graphic); break;
            }
        }
        await Walk();
    }
}
