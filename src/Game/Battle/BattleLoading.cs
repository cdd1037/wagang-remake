using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private void BindBattle(string path,CampaignSession next,bool resetSpeakers)
    {
        var options = LoadDisplayOptions();
        BindInterface(path,options);
        next.combat.EnemyStatPercent = enemyStatPercent;
        board.Bind(next,path,options.MoveSpeed,options.Sound,interfaceArt!.Engine);
        game = next;
        readyTurn = next.Turn;
        lastReadySlot = -1;
        next.combat.SuppressCharacterExperience = suppressCharacterExperience;
        next.SetAllyControl(controlAllies);
        board.LevelReport = ShowLevelGain;
        board.EquipmentNotice = text => messages.Talk(text,true,1,SkipCaption,isNotice:true);
        pickingSiege = false;
        officerWindow?.Hide();
        officerWindow?.QueueFree();
        officerWindow = null;
        officerRecords = null;
        portraitTextures.Clear();
        board.BindMusic(path,options.Music,next.Music);
        BindCommandArt(path);
        BindChrome(next);
        var marks = new NativeResources(OriginalFiles.Resolve(path,"mark.wa"), buffered: false);
        messages.BindPortraitArt(marks,chromeArt!,resetSpeakers);
    }

    private async Task LoadBattle(string path,CampaignSession? restored = null,bool entering = false)
    {
        var previous = game;
        try
        {
            var next = entering ? await previous!.EnterBattle(path,plan => ChooseSortie(plan,previous.World,previous.Story.NextFile!.Value/2)) :
                restored ?? new CampaignSession(path,OpenSystemRecord());
            if (next == null) return;
            next.SystemFile ??= entering ? previous!.SystemFile : OpenSystemRecord();
            BindBattle(path,next,resetSpeakers:!entering);
            if (restored == null || entering) await PlayBattleIntroduction(next);
            else
            {
                EnterBattleView();
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            if (restored == null && !next.Stopped && next.Phase == BattlePhase.Player && !next.UnitsAwaitingOrders.Any())
                await PlayPhases();
            else FocusAvailableUnit(next);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException)
        {
            if (entering && previous != null) await LoadBattle(path,previous);
            else
            {
                game = null;
                ShowView(GameView.Title);
            }
            GD.PushError(e.Message);
            await Dialog("读取原版战场失败",e.Message);
        }
        Refresh();
    }

    private async Task<bool> BindSavedCampaign(LoadedCampaign saved)
    {
        await LoadBattle(directory,saved.Session);
        return ReferenceEquals(game,saved.Session);
    }

    private async Task<StoryExit> RestoreCampaign(LoadedCampaign saved)
    {
        return await BindSavedCampaign(saved)
            ? await ContinueStory() : StoryExit.Continue;
    }

    private void EnterBattleView()
    {
        var map = game!.Map;
        using var image = Image.CreateFromData(map.Columns*BattleMap.TileSize,map.Rows*BattleMap.TileSize,
            false,Image.Format.Rgb8,map.RenderRgb());
        viewport.MapTexture = ImageTexture.CreateFromImage(image);
        ShowView(GameView.Battle, fitBattleWindow: autoFitBattleWindow);
        LayoutMinimap(place:true);
        if (autoMinimap) Callable.From(() =>
        {
            if (currentView == GameView.Battle) OpenMinimap();
        }).CallDeferred();
    }

    private async Task PlayBattleIntroduction(CampaignSession battle)
    {
        playingIntroduction = true;
        skipIntroduction = OS.GetCmdlineUserArgs().Contains("--skip-opening");
        try
        {
            board.SetBattleBlackout(!skipIntroduction);
            if (SkipBattleScenePresentation()) await ShowOpeningMap(battle);
            else ShowView(GameView.BattleLoading);
            await PlayScene(battle.Events.Introduction);
            if (currentView == GameView.BattleLoading) await ShowOpeningMap(battle);
            board.SetBattleBlackout(false);
            await StartActionPhase(battle,skipIntroduction);
            await ResolveEvents(phaseEntry:true);
        }
        finally
        {
            playingIntroduction = skipIntroduction = false;
            board.FinishIntroduction();
        }
    }

    private async Task ShowOpeningMap(CampaignSession battle)
    {
        EnterBattleView();
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
        FocusCell(battle.Actor(battle.Setup.FocusId).Position);
    }
}
