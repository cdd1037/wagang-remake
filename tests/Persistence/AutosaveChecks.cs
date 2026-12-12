using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class AutosaveChecks
{
    internal static void Run(string directory)
    {
        CheckSaveLevels(directory);
        CheckLoadedCheckpoint(directory);
        using var files = new TestFiles();
        string folder = files.DirectoryPath;
        var battle = new CampaignSession(directory);
        var rotation = new AutosaveRotation();
        battle.World.SavingPermission = 0;
        rotation.SavePlayerPhase(battle,folder);
        Check(!Directory.EnumerateFiles(folder).Any(),"disabled saving leaves the first autosave slot free");
        string quickSlot = Path.Combine(folder,"SV00.wgb");
        Check(!battle.CanSaveAt(SavePoint.Battle) && battle.CanSaveAt(SavePoint.Battle,ignoreScriptPermission:true),
            "assistance can bypass the script's save switch");
        battle.Save(quickSlot,ignoreScriptPermission:true);
        Check(CampaignSession.FromSave(directory,quickSlot).CanSave && !battle.CanSave,
            "the assisted save is readable through the ordinary loader and keeps the live script switch intact");
        File.Delete(quickSlot);
        battle.World.SavingPermission = 256;
        Check(battle.CanSave && !battle.CanAutosave,"the phase hook tests the low byte of the save switch");
        battle.World.SavingPermission = 1;
        int slots = AutosaveRotation.SlotCount;
        int lastTurn = slots+1;
        // Exercise a full rotation without running past the first battle's turn limit.
        battle.ApplyStep(new(SceneOp.TurnLimit,Value:Math.Max(battle.TurnLimit,lastTurn)));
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
            string path = Path.Combine(folder,$"SV{slot:D2}.wgb");
            var saved = CampaignSession.FromSave(directory,path);
            int turn = slot == 0 ? lastTurn : slot+1;
            Check(saved.Phase == BattlePhase.Player && saved.Turn == turn && saved.Gold == turn*100 &&
                saved.Actor(0).Acted,"the checkpoint retains the last player action before the allied phase");
            Check(CampaignSaveFile.ReadSummary(path) == new SaveSummary(null,
                $"S00 {saved.BattleLabel} - (第{turn,2}回合)"),"no average level before the opening deployment appears");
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
            CampaignSaveFile.Write(latest,CampaignSaveFile.ReadSummary(latest),w => w.Write(new byte[4*1024*1024]));
            throw new InvalidOperationException("oversized save replaced a readable checkpoint");
        }
        catch (InvalidDataException) { }
        Check(CampaignSession.FromSave(directory,latest).Turn == lastTurn,"rejecting an oversized payload preserves the previous checkpoint");
        foreach (byte version in new byte[] { 14,16 })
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

    private static void CheckSaveLevels(string directory)
    {
        using var files = new TestFiles();
        var battle = new CampaignSession(directory,3,[new(0,10),new(11,40),new(21,15)]);
        battle.Actor(0).Presence = battle.Actor(21).Presence = UnitPresence.OnMap;
        battle.Actor(11).Presence = UnitPresence.Retired;
        battle.Actors.First(a => a.Data.Slot >= BattleSetup.PlayerSlots).Presence = UnitPresence.OnMap;
        battle.Save(files.PathFor(),ignoreScriptPermission:true);
        Check(CampaignSaveFile.ReadSummary(files.PathFor()).AverageLevel == 12,
            "floor the average of on-map player slots, skipping retired and non-player units");
    }

    private static void CheckLoadedCheckpoint(string directory)
    {
        using var files = new TestFiles();
        string folder = files.DirectoryPath;
        string manual = files.PathFor("manual.wgb");
        string first = files.PathFor("SV00.wgb");
        string second = files.PathFor("SV01.wgb");
        StartBattle(directory).Save(manual);
        var loaded = CampaignSession.LoadSave(directory,manual,rerollOnLoad:true).Session;
        var rotation = new AutosaveRotation();
        rotation.SavePlayerPhase(loaded,folder);
        Check(!File.Exists(first),"loading a manual checkpoint with rerolling leaves the first autosave slot free");

        var unit = loaded.UnitsAwaitingOrders.First();
        loaded.Select(unit);
        loaded.PickDestination(unit.Position);
        loaded.FinishPlayerAction();
        rotation.SavePlayerPhase(loaded,folder);
        var restored = CampaignSession.FromSave(directory,first);
        Check(restored.Turn == loaded.Turn && restored.Actor(unit.Data.BattleId).Acted,
            "a committed order can autosave in the same turn");

        rotation.SavePlayerPhase(restored,folder);
        Check(!File.Exists(second),"loading an autosave and immediately ending the turn leaves the next slot free");
        for (int phase = 0; phase < 3; phase++) restored.AdvancePhase();
        rotation.SavePlayerPhase(restored,folder);
        Check(CampaignSession.FromSave(directory,second).Turn == loaded.Turn+1,
            "the next turn resumes autosave rotation");
    }
}
