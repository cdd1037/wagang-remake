using System;
using System.IO;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private enum CampaignExit { Continue, Title, Quit }

    private static bool IsCampaignDataError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or ArgumentException;

    private async Task<CampaignExit> ContinueCampaign(CampaignSession? loaded = null)
    {
        bool showBattleResult = loaded == null;
        while (true)
        {
            if (loaded != null)
            {
                if (loaded.Story.Ended) return CampaignExit.Title;
                var previous = game;
                Vector2? previousCenter = currentView == GameView.Battle ? viewport.Center : null;
                bool restored = await TryRestoreCampaignSession(loaded);
                if (!restored &&
                    (previous == null || !await TryRestoreCampaignSession(previous))) return CampaignExit.Title;
                loaded = null;
                showBattleResult = false;
                if (!game!.Stopped) await ShowRestoredBattle(game,restored ? null : previousCenter);
            }

            var session = game!;
            if (!session.Stopped) return CampaignExit.Continue;
            if (session.Outcome == BattleOutcome.Defeat)
                return await ConfirmGameOver(() => board.SkipPresentation) ? CampaignExit.Title : CampaignExit.Quit;
            if (session.Story.Ended) return CampaignExit.Title;

            if (showBattleResult && !session.InPrologue) await ShowBattleResult();
            showBattleResult = false;
            string reason;
            bool enteringBattle = false;
            try
            {
                if (session.CanContinueStory)
                {
                    var (exit,save) = await PlayStoryScene(session);
                    if (exit != CampaignExit.Continue) return exit;
                    if (save != null)
                    {
                        loaded = save;
                        continue;
                    }
                }
                if (session.FinishPrologue())
                {
                    await PlayBattleIntroduction(session);
                    if (!session.Stopped) FocusAvailableUnit(session);
                    showBattleResult = true;
                    continue;
                }
                if (session.CanEnterBattle)
                {
                    enteringBattle = true;
                    if (await EnterNextBattle(session))
                    {
                        showBattleResult = true;
                        continue;
                    }
                    reason = "已取消出征。";
                }
                else reason = session.Story.NextFile is int number && (uint)number < 200 && (number & 1) == 1
                    ? $"无法进入战场 {EexScenario.FileName(number)}。请检查原版剧本和当前出征条件。"
                    : "当前剧情没有可继续的事件。";
            }
            catch (Exception ex) when (IsCampaignDataError(ex))
            {
                if (ReferenceEquals(game,session) && !session.Stopped)
                {
                    // The first battle shares the prologue session and cannot restart its introduction in place.
                    await ReportBattleLoadFailure(ex);
                    return CampaignExit.Title;
                }
                if (enteringBattle && !await TryRestoreCampaignSession(session)) return CampaignExit.Title;
                reason = ex.Message;
            }
            if (!await RetryCampaign(session,reason)) return CampaignExit.Title;
        }
    }

    private void ShowCampaignIntermission()
    {
        smallWindow.Hide();
        officerWindow?.Hide();
        ShowView(GameView.Intermission);
    }

    private async Task ShowBattleResult()
    {
        ShowCampaignIntermission();
        if (await Dialog("瓦岗山异闻录","保存进度吗？",true)) await ChooseCampaignSave(true);
    }

    private async Task<bool> RetryCampaign(CampaignSession session,string reason)
    {
        ShowCampaignIntermission();
        if (await Dialog("继续战役",$"{reason}\n\n重试当前进度吗？选择「否」返回标题。",true)) return true;
        if (session.CanSaveAt(SavePoint.Battle,ignoreSaveRestrictions) &&
            await Dialog("保存进度","返回标题前保存当前进度吗？",true)) await ChooseCampaignSave(true);
        return false;
    }

    private async Task ApplyCampaignExit(CampaignExit exit)
    {
        if (exit == CampaignExit.Title) await OpenTitle(directory);
        else if (exit == CampaignExit.Quit) QuitGame();
    }

    private void QuitGame()
    {
        game = null;
        GetTree().Quit();
    }
}
