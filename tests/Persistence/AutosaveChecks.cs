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
            string quickSlot = Path.Combine(folder,"SV00.wgb");
            Check(!battle.CanSaveAt(SavePoint.Battle) && battle.CanSaveAt(SavePoint.Battle,ignoreScriptPermission:true),
                "assistance can bypass the script's save switch");
            battle.Save(quickSlot,ignoreScriptPermission:true);
            Check(CampaignSession.FromSave(directory,quickSlot).CanSave && !battle.CanSave,
                "the assisted save is readable through the ordinary loader and keeps the live script switch intact");
            File.Delete(quickSlot);
            battle.SetScriptSaving(256);
            Check(battle.CanSave && !battle.CanAutosave,"the phase hook tests the low byte of the save switch");
            battle.SetScriptSaving(1);
            int slots = AutosaveRotation.SlotCount;
            int lastTurn = slots+1;
            for (int turn=1;turn<=lastTurn;turn++)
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
            Check(Directory.EnumerateFiles(folder).Count() == slots,"only the configured player-phase checkpoints rotate");
            for (int slot=0;slot<slots;slot++)
            {
                var saved = CampaignSession.FromSave(directory,Path.Combine(folder,$"SV{slot:D2}.wgb"));
                int turn = slot == 0 ? lastTurn : slot+1;
                Check(saved.Phase == BattlePhase.Player && saved.Turn == turn && saved.Gold == turn*100 &&
                    saved.Actor(0).Acted,"the checkpoint retains the last player action before the allied phase");
            }
            string latest = Path.Combine(folder,"SV00.wgb");
            var fixedLoad = CampaignSession.FromSave(directory,latest);
            var randomLoad = CampaignSession.LoadSave(directory,latest,rerollOnLoad:true).Session;
            Check((randomLoad.combat.RandomState & 0x7fffffff) != (fixedLoad.combat.RandomState & 0x7fffffff) &&
                randomLoad.Turn == fixedLoad.Turn && randomLoad.Actor(0).Acted &&
                CampaignSession.FromSave(directory,latest).combat.RandomState == fixedLoad.combat.RandomState,
                "rerolling changes the live random stream without changing the saved checkpoint");
            try
            {
                CampaignSaveFile.Write(latest,w => w.Write(new byte[4*1024*1024]));
                throw new InvalidOperationException("oversized save replaced a readable checkpoint");
            }
            catch (InvalidDataException) { }
            Check(CampaignSession.FromSave(directory,latest).Turn == lastTurn,"rejecting an oversized payload preserves the previous checkpoint");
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
