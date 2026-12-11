using System;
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
            if (rememberDirectory) RememberOriginalDirectory(path);
        }
        catch (Exception ex) when (IsCampaignDataError(ex))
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
            var action = await PickTitleAction();
            if (action == TitleAction.Settings)
            {
                await ShowDisplaySettings();
                continue;
            }
            CampaignExit exit;
            if (action == TitleAction.Exit) exit = CampaignExit.Quit;
            else if (action == TitleAction.NewGame) exit = await PlayNewCampaign(path);
            else
            {
                var saved = action == TitleAction.LoadGame ? await ChooseCampaignSave(false) : ReadQuickCampaignSave();
                if (saved == null) continue;
                exit = await ContinueCampaign(saved);
            }
            if (exit == CampaignExit.Continue) return;
            if (exit == CampaignExit.Quit) { QuitGame(); return; }
            game = null;
            ShowView(GameView.Title);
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

    private async Task<CampaignExit> PlayNewCampaign(string path)
    {
        try
        {
            BindCampaign(path,CampaignSession.NewCampaign(path,OpenSystemRecord()),resetSpeakers:true);
            return await ContinueCampaign();
        }
        catch (Exception ex) when (IsCampaignDataError(ex))
        {
            await Dialog("读取序章失败",ex.Message);
            return CampaignExit.Title;
        }
    }
}
