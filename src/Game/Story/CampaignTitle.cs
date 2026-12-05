using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class Battlefield
{
    private enum TitleAction { NewGame, LoadGame, Settings, Exit }

    private async Task OpenTitle(string path,bool rememberDirectory = false)
    {
        if (game == null || directory != path)
        {
            try { await Load(path,rememberDirectory,restored:new BattleSession(path)); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
            {
                await Dialog("读取原版资料失败",ex.Message);
                return;
            }
            if (game == null) return;
        }
        while (true)
        {
            switch (await PickTitleAction())
            {
                case TitleAction.NewGame:
                    if (await PlayNewCampaign(path)) return;
                    break;
                case TitleAction.LoadGame:
                    var previous = game;
                    await ChooseBattleSave(false,confirmReplace:false);
                    if (game != previous) return;
                    break;
                case TitleAction.Settings:
                    await ShowDisplaySettings();
                    break;
                case TitleAction.Exit:
                    GetTree().Quit();
                    return;
            }
        }
    }

    private async Task<TitleAction> PickTitleAction()
    {
        var answer = new TaskCompletionSource<TitleAction>();
        var window = new Window
        {
            Title = "瓦岗山异闻录", Visible = false, Exclusive = true,
            Transient = true, MinSize = new(340,240), Unresizable = true
        };
        var margin = new MarginContainer { Theme = Theme };
        foreach (string side in new[] {"top","left","bottom","right"}) margin.AddThemeConstantOverride("margin_"+side,20);
        margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation",8);
        var title = new Label { Text = "瓦岗山异闻录", HorizontalAlignment = HorizontalAlignment.Center };
        list.AddChild(title);
        Button Add(string text,TitleAction action)
        {
            var button = new Button { Text = text, CustomMinimumSize = new(0,32) };
            button.Pressed += () => answer.TrySetResult(action);
            list.AddChild(button);
            return button;
        }
        var start = Add("开始游戏",TitleAction.NewGame);
        Add("读取进度",TitleAction.LoadGame);
        Add("环境设定",TitleAction.Settings);
        Add("退出游戏",TitleAction.Exit);
        window.CloseRequested += () => answer.TrySetResult(TitleAction.Exit);
        margin.AddChild(list);
        window.AddChild(margin);
        AddChild(window);
        window.PopupCentered(window.MinSize);
        start.GrabFocus();
        try { return await answer.Task; }
        finally { window.Hide(); window.QueueFree(); }
    }

    private async Task<bool> PlayNewCampaign(string path)
    {
        try
        {
            var newGame = new BattleSession(path);
            await Load(path,false,restored:newGame);
            if (game != newGame) return false;
            newGame.BeginPrologue();
            while (game == newGame && newGame.CanContinueStory)
            {
                var previous = newGame.Aftermath;
                await ContinueStory();
                if (ReferenceEquals(newGame.Aftermath,previous)) return false;
            }
            if (game != newGame || !newGame.FinishPrologue()) return false;
            await PlayBattleIntroduction(newGame);
            if (!newGame.Stopped) FocusAvailableUnit(newGame);
            return true;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            await Dialog("读取序章失败",ex.Message);
            return false;
        }
    }
}
