using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class AutosaveChecks
{
    internal static void Run(string directory)
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var battle = new CampaignSession(directory);
            var rotation = new AutosaveRotation();
            battle.SetScriptSaving(0);
            rotation.SavePlayerPhase(battle,folder);
            Check(!Directory.EnumerateFiles(folder).Any(),"disabled saving leaves the first autosave slot free");
            battle.SetScriptSaving(256);
            Check(battle.CanSave && !battle.CanAutosave,"the phase hook tests the low byte of the save switch");
            battle.SetScriptSaving(1);
            for (int turn=1;turn<=6;turn++)
            {
                battle.SetScriptGold(turn*100);
                battle.Actor(0).Acted = true;
                rotation.SavePlayerPhase(battle,folder);
                battle.AdvancePhase();
                rotation.SavePlayerPhase(battle,folder);
                battle.AdvancePhase();
                rotation.SavePlayerPhase(battle,folder);
                battle.AdvancePhase();
            }
            Check(Directory.EnumerateFiles(folder).Count() == 5,"only the five player-phase checkpoints rotate");
            for (int slot=0;slot<5;slot++)
            {
                var saved = CampaignSession.FromSave(directory,Path.Combine(folder,$"SV{slot:D2}.wgb"));
                int turn = slot == 0 ? 6 : slot+1;
                Check(saved.Phase == BattlePhase.Player && saved.Turn == turn && saved.Gold == turn*100 &&
                    saved.Actor(0).Acted,"the checkpoint retains the last player action before the allied phase");
            }
            string latest = Path.Combine(folder,"SV00.wgb");
            try
            {
                CampaignSaveFile.Write(latest,w => w.Write(new byte[4*1024*1024]));
                throw new InvalidOperationException("oversized save replaced a readable checkpoint");
            }
            catch (InvalidDataException) { }
            Check(CampaignSession.FromSave(directory,latest).Turn == 6,"rejecting an oversized payload preserves the previous checkpoint");
            foreach (byte version in new byte[] { 13,15 })
            {
                using (var file = File.OpenWrite(latest)) { file.Position = 4; file.WriteByte(version); }
                try
                {
                    CampaignSession.FromSave(directory,latest);
                    throw new InvalidOperationException($"loaded an unsupported version {version} checkpoint");
                }
                catch (InvalidDataException ex) when (ex.Message.Contains($"第 {version} 版")) { }
            }
        }
        finally
        {
            foreach (string file in Directory.EnumerateFiles(folder)) File.Delete(file);
            Directory.Delete(folder);
        }
    }
}
