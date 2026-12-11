using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private async Task StartBattleTest(string path,bool rememberDirectory = false)
    {
        try
        {
            var session = new CampaignSession(path,OpenSystemRecord());
            await StartBattle(path,session,resetSpeakers:true,skipOpening:OS.GetCmdlineUserArgs().Contains("--skip-opening"));
            if (rememberDirectory) RememberOriginalDirectory(path);
        }
        catch (Exception ex) when (IsCampaignDataError(ex))
        {
            game = null;
            ShowView(GameView.Title);
            await ReportBattleLoadFailure(ex);
            GetNode<FileDialog>("%Folder").PopupCenteredRatio(0.7f);
        }
    }

    private async Task FinishBattleTest()
    {
        while (game is { Stopped:true } session)
        {
            bool again;
            if (session.Outcome == BattleOutcome.Defeat) again = await ConfirmGameOver(() => board.SkipPresentation);
            else
            {
                ShowCampaignIntermission();
                again = await Dialog("战场测试","本场战斗已胜利。再测试一场吗？",true);
            }
            if (!again) { QuitGame(); return; }
            await StartBattleTest(directory);
        }
    }

    private async Task LoadBattleTestSave(CampaignSession saved)
    {
        if (saved.Stopped)
        {
            await Dialog("战场测试","请选择战斗中的存档。");
            return;
        }
        var previous = game;
        if (await TryRestoreCampaignSession(saved) || previous != null && await TryRestoreCampaignSession(previous))
            await ShowRestoredBattle(game!);
        else QuitGame();
    }
}
