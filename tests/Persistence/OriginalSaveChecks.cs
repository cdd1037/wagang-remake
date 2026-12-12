using System.Buffers.Binary;
using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class OriginalSaveChecks
{
    // Construct a numbered slot so the checks never depend on the player's savedata folder.
    internal static void Run(string directory)
    {
        using var files = new TestFiles();
        string main = files.PathFor("SV12D.WAS"), script = files.PathFor("SV12E.WAS");
        string tactical = files.PathFor("SV12S.WAS"), extended = files.PathFor("Sv012b.WAs");
        var d = new byte[0xa8dc];
        var e = new byte[0x285a];
        var s = new byte[0x1703];
        var b = new byte[0x12000];
        d[0] = s[0] = 5;
        d[1] = 4;
        d[2] = d[0x2da] = 3;
        d[0x3e] = d[0x39] = 1;
        d[0x56] = 40;
        d[0x32] = 222;
        d.AsSpan(0x57,600).Fill(255);
        d[0x5a] = 23; d[0x5b] = 2; d[0x5c] = 80;
        d[0x2af] = 17;
        for (int id=0;id<1024;id++)
        {
            var p = d.AsSpan(0x14dc+id*37,37);
            p[3] = id == 0 ? (byte)0 : (byte)255;
            p[19] = 190; p[21] = 33; p[23] = 4;
            p[25..34].Fill(255);
        }
        d[0x14dc+25] = 23; d[0x14dc+26] = 1; d[0x14dc+27] = 9;
        for (int i=1;i<15;i++) e.AsSpan(i*15,2).Fill(255);
        e[0x2850] = 1;
        e.AsSpan(0x2854,4).Fill(255);
        e[0x848+4*5] = e[0x848+4*884] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x1000+4*5),17);
        BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x1000+4*1009),1058);
        var opening = new CampaignSession(directory);
        e[0x2858] = (byte)opening.Events.PollCount;
        s[1] = 4; s[2] = 3; s[0x25] = 2; s[0x26] = 20;
        s[0x27] = 1; s[0x28] = 3; s[0x29] = 2; s[0x2a] = 4; s[0x2b] = 3;
        s[0x2c] = 0; s[0x2d] = 3;
        s.AsSpan(0x33,1250).Fill(255);
        for (int i=0;i<115;i++) s.AsSpan(0x515+i*26,2).Fill(255);
        foreach (var actor in opening.Actors)
        {
            var u = s.AsSpan(0x515+26*actor.Data.Slot,26);
            BinaryPrimitives.WriteUInt16LittleEndian(u,(ushort)actor.Data.PersonId);
            u[2] = 123; u[4] = 20;
            u[6] = (byte)actor.Data.Slot; u[7] = (byte)actor.Data.Side;
            u[8] = u[9] = u[12] = 255;
            u[14] = 1;
            u[18..24].Fill(3);
        }
        s[0x515+8] = 7; s[0x515+9] = 15; s[0x515+14] = 2; s[0x515+15] = 6; s[0x515+16] = 7;
        OriginalText.Gbk.GetBytes("将星传说").CopyTo(d,5);
        File.WriteAllBytes(main,d);
        File.WriteAllBytes(script,e);
        File.WriteAllBytes(tactical,s);
        LoadedCampaign ConvertSlot(string path)
        {
            CampaignSession.ConvertOriginalSave(directory,new(main),new(path),File.GetLastWriteTimeUtc(main));
            return CampaignSession.LoadSave(directory,path);
        }
        void Reject()
        {
            try { ConvertSlot(files.PathFor("bad.wgb")); }
            catch (InvalidDataException) { Check(!File.Exists(files.PathFor("bad.wgb")),"invalid import not published"); return; }
            throw new InvalidOperationException("invalid original slot accepted");
        }
        Reject();
        File.WriteAllBytes(extended,b[..0x4200]);
        Reject();
        void SetHistory(int length)
        {
            BinaryPrimitives.WriteInt32LittleEndian(b.AsSpan(0x4ff8),length);
            File.WriteAllBytes(extended,b);
        }
        SetHistory(-1);
        Reject();
        SetHistory(0x6801);
        Reject();
        var history = OriginalText.Gbk.GetBytes("&\u000310旧记录&\u00011救得李渊&\u0004无编号");
        history.CopyTo(b,0xb800);
        SetHistory(1);
        Reject();
        SetHistory(history.Length-1);
        Reject();
        SetHistory(history.Length+1);
        Reject();
        b[0xb801] = 255;
        SetHistory(history.Length);
        Reject();
        b[0xb801] = 3;
        b[0x4ff4] = 1;
        SetHistory(history.Length);
        var battle = ConvertSlot(files.PathFor()).Session;
        Check(CampaignSaveFile.ReadSummary(files.PathFor()).AverageLevel == d[1],"imported battle level");
        Check(battle.World.Memory.Variable(4093) == 1 && battle.Chronicle is
            [{ Id:10, Category:3, Text:"旧记录" }, { Id:1, Category:1, Text:"救得李渊" }, { Id:-1, Category:4, Text:"无编号" }],
            "native history order, categories, numbers and GBK text");
        battle.ApplyStep(new(SceneOp.Chronicle,Value:255,Text:"10更新记录"));
        battle.ApplyStep(new(SceneOp.Chronicle,Value:255,Text:"1"));
        battle.ApplyStep(new(SceneOp.Chronicle,Value:2,Text:"11新增记录"));
        battle.Save(files.PathFor("edited.wgb"));
        Check(CampaignSaveFile.ReadSummary(files.PathFor("edited.wgb")).Description == $"S00 将星传说 - {battle.BattleLabel} - (第 3回合)",
            "retain the imported chapter when saving a loaded battle");
        Check(CampaignSession.LoadSave(directory,files.PathFor("edited.wgb")).Session.Chronicle is
            [{ Id:10, Category:3, Text:"更新记录" }, { Id:-1, Category:4, Text:"无编号" }, { Id:11, Category:2, Text:"新增记录" }],
            "edit, delete and append imported history across a second save");
        Check(battle.Turn == 3 && battle.WeatherKind == 1 && battle.Actor(0) is
            { HP:123, MP:20, Acted:true, Position:(7,15) },"native live battle state");
        Check(battle.RepeatGoalFlash && battle.ExitCells.SetEquals([(3,2),(3,3),(4,2),(4,3)]),"saved target area");
        Check(battle.Flags.SetEquals([5,884]) && battle.World.Memory.Variable(5) == 17 &&
            battle.World.Memory.Variable(1009) == 1058,"native flags and EV remain independent");
        Check(battle.Gold == 222 && battle.Story.Alignment == 40 && battle.Actor(0).EquipmentExperience(0) == 9 &&
            battle.World.Inventory.At(1) == new StoredItem(23,2,80) && battle.Rewards[87] == 17,"native gear and inventory");
        File.Delete(tactical);
        Reject();
        d[2] = d[0x2da] = 4; d[3] = 1; d[0x3e] = 2;
        // Keep the level 4 leader and add fifteen level 12 members outside the deployment.
        for (int id=1;id<=15;id++)
        {
            d[0x14dc+id*37+3] = 0;
            d[0x14dc+id*37+23] = 12;
        }
        d[1] = 12;
        File.WriteAllBytes(main,d);
        e[0x2850] = 0; e[0x2858] = 1; e[0x2854] = 0x27;
        File.WriteAllBytes(script,e);
        Reject();
        e[0x2854] = 255;
        File.WriteAllBytes(script,e);
        var victory = ConvertSlot(files.PathFor("victory.wgb")).Session;
        Check(CampaignSaveFile.ReadSummary(files.PathFor("victory.wgb")) ==
            new SaveSummary(d[1],$"S00 将星传说 - {victory.BattleLabel} - 战斗结束"),
            "use the highest fifteen party levels for the imported victory summary");
        Check(victory.Outcome == BattleOutcome.Victory && victory.BeginStory(directory).Progress.ScriptNumber == 2 &&
            victory.Gold == 222 && victory.Flags.Contains(884) && victory.Chronicle.Count == 3,
            "continue R_01 without replaying rewards or reading S");

        // R_37, second scene. S is still absent. Active actors have the 0x8000 bit and a 0x1xxx identity.
        d.AsSpan(5,22).Clear();
        d[2] = d[0x2da] = 2; d[3] = 37; d[0x3e] = 74; d[0x2db] = 218;
        d[0x2dc+25] = 0x80; d[0x2dc+35] = 0x10;
        d[0x2dc+4] = 50; d[0x2dc+6] = 52; d[0x2dc+28] = 2;
        e[0x2850] = 1; e[0x2858] = 77;
        b[0xc02] = 1;
        File.WriteAllBytes(main,d);
        File.WriteAllBytes(script,e);
        SetHistory(0);
        var town = ConvertSlot(files.PathFor("town.wgb"));
        Check(CampaignSaveFile.ReadSummary(files.PathFor("town.wgb")) == new SaveSummary(d[1],"R37"),
            "retain the party average and show the town script once when the imported place name is empty");
        var scene = town.Session.BeginStory(directory);
        Check(town.Point == SavePoint.Town && town.Session.Chronicle.Count == 0 && scene.WaitsForInput && scene.HasSortie &&
            scene.Progress.View is { Image:218, Figures:[{ Person:0,X:50,Y:52,Facing:2 }] },
            "restore R_37 town actions and actors at a section boundary");
        CheckBatch(directory,files);
    }

    private static void CheckBatch(string directory,TestFiles files)
    {
        string source = files.DirectoryPath;
        File.Copy(files.PathFor("SV12D.WAS"),files.PathFor("sv00d.was"));
        File.Copy(files.PathFor("SV12E.WAS"),files.PathFor("sv00e.was"));
        File.Copy(files.PathFor("Sv012b.WAs"),files.PathFor("Sv00b.WAs"));
        File.Copy(files.PathFor("SV12D.WAS"),files.PathFor("SV99D.WAS")); // Incomplete slot.
        string originalRecord = files.PathFor("niuniu.wa");
        var records = new byte[1346];
        records[0] = records[2] = records[5] = records[26] = records[107] = records[1328] = 1;
        records[1] = 120;
        File.WriteAllBytes(originalRecord,records);
        string root = Directory.CreateTempSubdirectory().FullName;
        try
        {
            string saves = Path.Combine(root,"saves");
            Directory.CreateDirectory(Path.Combine(saves,"auto"));
            string manualFolder = Directory.CreateDirectory(Path.Combine(saves,"manual")).FullName;
            string quick = Path.Combine(saves,"quick.wgb"), manual = Path.Combine(manualFolder,"SV12.wgb");
            string system = Path.Combine(root,"Niuniu.wa");
            var prior = new byte[110];
            prior[37] = prior[109] = 1;
            File.WriteAllBytes(system,prior);
            string[] untouched = [Path.Combine(saves,"auto","SV00.wgb"),Path.Combine(manualFolder,"SV99.wgb"),
                Path.Combine(manualFolder,"SV01.wgb"),Path.Combine(root,"settings.cfg")];
            foreach (string path in untouched.Append(quick)) File.WriteAllText(path,"before");
            var batch = new OriginalSaveBatch(source,root);
            Check(batch.Count == 3 && batch.Conflicts == 2 && batch.HasRecords && batch.IncludesQuickSave,
                "scan numbered slots and global records");
            var result = batch.Run(directory);
            Check(result.Imported == 2 && result.Errors is [var error] && error.StartsWith("No.99") &&
                CampaignSession.LoadSave(directory,quick).Point == SavePoint.Town &&
                CampaignSession.LoadSave(directory,manual).Point == SavePoint.Town &&
                File.GetLastWriteTimeUtc(manual) == File.GetLastWriteTimeUtc(files.PathFor("SV12D.WAS")),
                "keep IDs, gaps, timestamps, and slot zero while skipping the incomplete slot");
            Check(untouched.All(path => File.ReadAllText(path) == "before") && File.ReadAllBytes(originalRecord).SequenceEqual(records) &&
                Directory.GetFiles(root,"*",SearchOption.AllDirectories).Length == 7 && Directory.GetDirectories(root).Length == 1,
                "leave source, unrelated slots and settings alone without creating backups");
            prior[0] = prior[2] = prior[26] = 1;
            Check(result.Added == (1,2) && File.ReadAllBytes(system).SequenceEqual(prior),
                "merge only ending flags and collectible items");
            records[0] = 0; records[1] = 1; records[2] = 120;
            File.WriteAllBytes(originalRecord,records);
            var again = new OriginalSaveBatch(source,root);
            File.SetLastWriteTimeUtc(quick,File.GetLastWriteTimeUtc(quick).AddMinutes(-1));
            var retry = again.Run(directory);
            prior[1] = 1;
            Check(retry.Imported == 1 && retry.Errors.Count == 2 && retry.Added == (0,1) && File.ReadAllBytes(system).SequenceEqual(prior),
                "preserve existing collections, endings and files changed since confirmation");
            File.WriteAllBytes(originalRecord,[1]);
            var shortRecord = new OriginalSaveBatch(source,root).Run(directory);
            Check(shortRecord.Imported == 2 && shortRecord.Errors.Count == 2 &&
                File.ReadAllBytes(system).SequenceEqual(prior),"reject truncated system record independently");
            File.Delete(originalRecord);
            var noRecord = new OriginalSaveBatch(source,root);
            Check(!noRecord.HasRecords && noRecord.Run(directory).Imported == 2 &&
                File.ReadAllBytes(system).SequenceEqual(prior),"missing global record leaves local data alone");
            string onlyRecords = Directory.CreateDirectory(Path.Combine(root,"SAVEDATA")).FullName;
            File.WriteAllBytes(Path.Combine(onlyRecords,"Niuniu.wa"),records);
            File.Delete(system);
            var standalone = new OriginalSaveBatch(OriginalFiles.SaveDirectory(root),root);
            Check(standalone.Count == 0 && standalone.Run(directory).Added == (1,1) &&
                new OriginalSaveBatch(onlyRecords,root).Run(directory).Added == (0,0),
                "import global records alone and avoid double counting on repeat");
        }
        finally { Directory.Delete(root,recursive:true); }
    }
}
