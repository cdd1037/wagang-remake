using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private void BindCampaign(string path,CampaignSession next,bool resetSpeakers)
    {
        var options = LoadDisplayOptions();
        BindInterface(path,options);
        next.combat.EnemyStatPercent = enemyStatPercent;
        board.Bind(next,options.MoveSpeed,new BattleChromeArt(next,interfaceArt!));
        game = next;
        readyTurn = next.Turn;
        lastReadySlot = -1;
        next.combat.SuppressCharacterExperience = suppressCharacterExperience;
        next.SetAllyControl(controlAllies);
        board.LevelReport = ShowLevelGain;
        board.EquipmentNotice = text => messages.Talk(text,true,1,isNotice:true);
        pickingSiege = false;
        officerWindow?.Hide();
        officerWindow?.QueueFree();
        officerWindow = null;
        officerRecords = null;
        portraitTextures.Clear();
        board.BindAudio(path,options.SoundVolume,options.MusicVolume,next.Music);
        BindCommandArt(interfaceArt!.CommandIcons);
        BindChrome(next);
        var marks = new NativeResources(OriginalFiles.Resolve(path,"mark.wa"));
        messages.BindPortraitArt(marks,chromeArt!,resetSpeakers);
    }

    private async Task<bool> EnterNextBattle(CampaignSession previous)
    {
        string path = directory;
        int mapId = previous.Story.NextFile!.Value/2;
        var next = await previous.EnterBattle(path,plan => ChooseSortie(plan,previous.World,mapId));
        if (next == null) return false;
        await StartBattle(path,next,resetSpeakers:false);
        return true;
    }

    private async Task StartBattle(string path,CampaignSession battle,bool resetSpeakers,bool skipOpening = false)
    {
        BindCampaign(path,battle,resetSpeakers);
        await PlayBattleIntroduction(battle,skipOpening);
        if (!battle.Stopped && battle.Phase == BattlePhase.Player && !battle.UnitsAwaitingOrders.Any())
            await PlayPhases();
        else FocusAvailableUnit(battle);
    }

    private async Task<bool> TryRestoreCampaignSession(CampaignSession battle)
    {
        try
        {
            battle.SystemFile ??= OpenSystemRecord();
            BindCampaign(directory,battle,resetSpeakers:true);
            return true;
        }
        catch (Exception e) when (IsCampaignDataError(e))
        {
            await ReportBattleLoadFailure(e);
            return false;
        }
    }

    private async Task ReportBattleLoadFailure(Exception error)
    {
        GD.PushError(error.Message);
        await Dialog("读取原版战场失败",error.Message);
    }

    private async Task<bool> RestoreSavedSession(CampaignSession saved)
    {
        var previous = game;
        Vector2? cameraCenter = currentView == GameView.Battle ? viewport.Center : null;
        if (await TryRestoreCampaignSession(saved)) cameraCenter = null;
        else if (previous == null || !await TryRestoreCampaignSession(previous)) return false;

        if (game is { Stopped:false } battle)
        {
            EnterBattleView(cameraCenter);
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if (cameraCenter == null) FocusAvailableUnit(battle);
        }
        return true;
    }

    private void EnterBattleView(Vector2? cameraCenter = null)
    {
        var map = game!.Map;
        using var image = Image.CreateFromData(map.Columns*BattleMap.TileSize,map.Rows*BattleMap.TileSize,
            false,Image.Format.Rgb8,map.RenderRgb());
        viewport.MapTexture = ImageTexture.CreateFromImage(image);
        ShowView(GameView.Battle, fitBattleWindow: autoFitBattleWindow, cameraCenter:cameraCenter);
        LayoutMinimap(place:true);
        if (autoMinimap) Callable.From(() =>
        {
            if (currentView == GameView.Battle) OpenMinimap();
        }).CallDeferred();
    }

    private async Task PlayBattleIntroduction(CampaignSession battle,bool skipOpening = false)
    {
        playingIntroduction = true;
        skipIntroduction = skipOpening;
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
