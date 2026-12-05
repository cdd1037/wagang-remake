using Wagang.Rules;
using static BattleFixture;

internal static class SystemRecordChecks
{
    internal static void Run(string directory)
    {
        string root = Directory.CreateTempSubdirectory().FullName;
        string path = Path.Combine(root,"Niuniu.wa");
        string save = Path.Combine(root,"before.wgb");
        try
        {
            var record = new SystemRecordFile(path);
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
            loaded.SystemFile = new(path);
            var ending = new AftermathScene(directory,new() { Scene = 15 },[161],[],loaded,16);
            Check(ending.Play(() => 1).Last().Code == 0x0f && loaded.SystemFile.ReadBytes()[1] == 1,
                "the R_08 ending writes its marker before leaving the scene");
            var thirdEnding = new AftermathScene(directory,new() { Scene = 1 },[1413,699],[],loaded,108);
            Check(thirdEnding.Play(() => 1).Last() is { Code: 0x0f, Args: [2] } && record.ReadBytes()[2] == 1,
                "the R_54 ending writes its own marker");
            loaded.World.Memory.Set(2699,0x103);
            loaded.RunSpecial(5);
            var expected = new byte[108];
            expected[0] = 3;
            expected[1] = expected[2] = expected[26] = expected[37] = expected[78] = 1;
            Check(loaded.SystemFile.ReadBytes().SequenceEqual(expected),
                "the fresh system record contains only the expected gifts, spoils and ending bytes");
        }
        finally
        {
            File.Delete(save);
            File.Delete(path);
            Directory.Delete(root);
        }
    }
}
