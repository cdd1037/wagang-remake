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
    private const int OpeningMovieId = 3; // wagan.wa 0x42bf80 plays Pre.wmv before drawing the title.
    private enum TitleAction { NewGame, LoadGame, QuickLoad, Settings, Exit }
    private bool playOpeningMovie;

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
            board.BindMusic(path,options.Music,255);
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
        if (playOpeningMovie)
        {
            playOpeningMovie = false;
            ShowView(GameView.OpeningMovie);
            await board.ShowScriptMovie(path,OpeningMovieId,static () => false);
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
                    await ChooseCampaignSave(false,fromTitle:true);
                    if (currentView == GameView.Battle) return;
                    break;
                case TitleAction.QuickLoad:
                    await QuickCampaignSave(false,fromTitle:true);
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
        window.WindowInput += input =>
        {
            if (!HandleAssistanceInput(input,window,() => answer.TrySetResult(TitleAction.QuickLoad)))
                ChangeGameSpeed(input,window);
        };
        AddChild(window);
        layout.SetUpWindow(window,Theme,"瓦岗山异闻录");
        window.PopupCenteredOnOwner();
        start.GrabFocus(hideFocus:true);
        try { return await answer.Task; }
        finally { window.Hide(); window.QueueFree(); }
    }

    private async Task<bool> PlayNewCampaign(string path)
    {
        try
        {
            BindBattle(path,CampaignSession.NewCampaign(path,OpenSystemRecord()),resetSpeakers:true);
            var exit = await ContinueStory();
            return exit == StoryExit.Quit || exit == StoryExit.Continue && currentView == GameView.Battle;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            await Dialog("读取序章失败",ex.Message);
            return false;
        }
    }
}
