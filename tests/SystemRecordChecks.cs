using Wagang.Rules;
using static BattleFixture;

internal static class SystemRecordChecks
{
    internal static void Run(string directory)
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        string source = Path.Combine(root,"shipped.wa"), path = Path.Combine(root,"Niuniu.wa");
        string save = Path.Combine(root,"before.wgb");
        try
        {
            byte[] shipped = new byte[108];
            shipped[3] = 2;
            shipped[107] = 4;
            File.WriteAllBytes(source,shipped);
            var record = new SystemRecordFile(source,path);
            var battle = new BattleSession(directory,record);
            battle.Save(save);
            var world = battle.World.Fork([]);
            world.Memory.Set(3979,0);
            world.SetField(0,16,255);
            world.Equip([0,25,0,0,0,0],false);
            world.GrantItem(0,1);
            Check(!File.Exists(path),"ordinary gifts and equipment issued outside the player army do not register");
            world.SetField(0,16,0);
            world.Equip([0,25,0,0,0,0],false);
            Check(world.WornItem(0,0).Id == 23 && record.ReadBytes()[26] == 1,
                "the R_00 direct equip registers the treasure without a warehouse receipt");
            Play(battle,new("",[],[new(0,0x3d,[34,0,1,1027]),new(0,0x59,[0,75,0,65535,0,65535,0,0])]),0);
            var loaded = BattleSession.FromSave(directory,save);
            loaded.SystemFile = new(source,path);
            var ending = new AftermathScene(directory,new() { Scene = 15 },[161],[],loaded,16);
            Check(ending.Play(() => 1).Last().Code == 0x0f && loaded.SystemFile.ReadBytes()[1] == 1,
                "the R_08 ending writes its marker before leaving the scene");
            loaded.World.Memory.Set(2699,0x103);
            loaded.RunSpecial(5);
            var expected = (byte[])shipped.Clone();
            expected[0] = 3;
            expected[1] = expected[26] = expected[37] = expected[78] = 1;
            Check(loaded.SystemFile.ReadBytes().SequenceEqual(expected) && File.ReadAllBytes(source).SequenceEqual(shipped),
                "gift, spoils and ending bytes survive an older save and retain the other original bytes");
            loaded.SystemFile.SaveDisplayOptions(0xa8,1,2,true,3);
            expected[2] = 0xa8;
            expected[3] = expected[5] = 1;
            expected[4] = 2;
            expected[107] = 3;
            Check(record.ReadBytes().SequenceEqual(expected),"saving display options keeps unlocked treasures and endings");
        }
        finally
        {
            File.Delete(save);
            File.Delete(path);
            File.Delete(source);
            Directory.Delete(root);
        }
    }
}
