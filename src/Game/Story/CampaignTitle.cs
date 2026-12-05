using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;
using Wagang.Original;

namespace Wagang.Game;

public partial class GameShell
{
    private const int TitleTrack = 16; // The original title requests CD track 18 (0x4092da).
    private enum TitleAction { NewGame, LoadGame, Settings, Exit }

    private async Task OpenTitle(string path,bool rememberDirectory = false)
    {
        smallWindow.Hide();
        officerWindow?.Hide();
        game = null;
        try
        {
            var options = LoadDisplayOptions();
            BindInterface(path,options);
            int variant = OpenSystemRecord().ReadBytes()[0];
            var pixels = interfaceArt!.Graphics.Title(variant);
            using var image = Image.CreateFromData(StoryGraphics.Width,StoryGraphics.Height,false,Image.Format.Rgb8,pixels);
            GetNode<TextureRect>("%TitlePicture").Texture = ImageTexture.CreateFromImage(image);
            board.MoveSpeed = options.MoveSpeed;
            board.BindSound(path,options.Sound);
            board.BindMusic(path,options.Music,TitleTrack);
            if (rememberDirectory)
            {
                using var config = new ConfigFile();
                config.SetValue("original","directory",path);
                if (config.Save(Settings) != Error.Ok) GD.PushWarning("无法保存原版目录设置。");
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            ShowView(GameView.Title);
            await Dialog("读取标题画面失败",ex.Message);
            return;
        }
        ShowView(GameView.Title);
        while (true)
        {
            board.PlayMusic(TitleTrack);
            switch (await PickTitleAction())
            {
                case TitleAction.NewGame:
                    if (await PlayNewCampaign(path)) return;
                    game = null;
                    ShowView(GameView.Title);
                    break;
                case TitleAction.LoadGame:
                    await ChooseBattleSave(false,confirmReplace:false);
                    if (currentView == GameView.Battle) return;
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
        var window = new Window { Visible = false, Exclusive = true };
        var layout = interfaceArt!.Layout(193);
        var start = layout.Button(1027,() => answer.TrySetResult(TitleAction.NewGame),"新游戏");
        layout.Button(1028,() => answer.TrySetResult(TitleAction.LoadGame),"读取进度");
        layout.Button(1058,() => answer.TrySetResult(TitleAction.Settings),"环境设定");
        layout.Button(1059,() => answer.TrySetResult(TitleAction.Exit),"结束游戏");
        window.CloseRequested += () => answer.TrySetResult(TitleAction.Exit);
        AddChild(window);
        layout.SetUpWindow(window,Theme,"瓦岗山异闻录");
        window.PopupCenteredOnOwner();
        start.GrabFocus();
        try { return await answer.Task; }
        finally { window.Hide(); window.QueueFree(); }
    }

    private async Task<bool> PlayNewCampaign(string path)
    {
        try
        {
            var newGame = new BattleSession(path,OpenSystemRecord());
            BindBattle(path,newGame,resetSpeakers:true);
            newGame.BeginPrologue();
            while (game == newGame && newGame.CanContinueStory)
            {
                var previous = newGame.Aftermath;
                var exit = await ContinueStory();
                if (exit != StoryExit.Continue) return exit == StoryExit.Quit;
                if (ReferenceEquals(newGame.Aftermath,previous)) return false;
            }
            if (game != newGame || !newGame.FinishPrologue()) return false;
            EnterBattleView();
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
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
