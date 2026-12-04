using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class WarehouseChecks
{
    internal static void Run(string directory)
    {
        var battle = new BattleSession(directory);
        var world = battle.World;
        for (int id=0;id<26;id++) world.SetField(id,16,255);
        world.SetField(0,16,0);
        world.SetField(0,18,1);
        world.SetField(20,16,0);
        world.SetField(20,18,41);
        Play(battle,new EexSection("",[],[new(0,0x3d,[21,0,0,0]),
            new(0,0x59,[0,65535,9,21,65535,21,12,0])]),0);
        Check(world.Inventory.Equipment.SequenceEqual([new(21,4,0),new(21,1,0),new(21,10,255)]),
            "script gifts use party level, spoils use person zero, and the empty reward slot keeps its rank paired");
        world.EquipSlot(20,0,21,6,127);
        uint seed = 1;
        world.Join([20,255,0],[],ref seed);
        Check(world.Inventory.Equipment.Contains(new(21,6,127)) && world.WornItem(20,0).Id == 255,
            "leaving the party returns the individual weapon and its exact experience");
        world.RemoveItem(21);
        Check((world.Memory.Read(PartyInventory.Address) & 0xffffff) == 0x0004ff && world.Inventory.At(1) == new StoredItem(21,1,0),
            "script removal takes the earliest matching warehouse slot");

        battle.ApplyStep(new(SceneOp.Victory));
        battle.Aftermath.ScriptNumber = 0;
        battle.Aftermath.Scene = 1;
        world.SetField(0xc02,27,1);
        world.Memory.Set(3979,0);
        world.EquipSlot(0,0,0,2,47);
        var town = battle.BeginStory(directory);
        var bag = town.World.Inventory;
        town.Flags.Add(0xf1);
        Check(!town.Wear(0,2),"the town equipment flag hides and disables exchanges");
        town.Flags.Remove(0xf1);
        while (bag.Equipment.Count() < PartyInventory.Capacity) bag.Receive(new(47,255,255));
        Check(!town.TakeOff(0,0) && town.Wear(0,2) && town.World.WornItem(0,0) == new StoredItem(21,10,255) &&
            bag.At(2) == new StoredItem(0,2,47) && world.WornItem(0,0).Id == 0,"a full warehouse permits a staged exchange");
        town.World.RemoveItem(47);
        Check(town.TakeOff(0,0) && bag.Equipment.Contains(new(21,10,255)) &&
            town.World.WornItem(0,0).Id == 255,"taking an item off preserves the record");
        town.FinishInventoryChanges(town.Progress.View);
        string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wgb");
        try
        {
            battle.Save(path);
            var loaded = BattleSession.FromSave(directory,path);
            Check(loaded.World.Inventory.OccupiedSlots.SequenceEqual(bag.OccupiedSlots) &&
                loaded.World.WornItem(0,0).Id == 255,"each warehouse slot and the town equipment survive reloading");
            var next = new BattleSession(directory,3,[new(0,1)]);
            loaded.World.CopyCampaignTo(next.World,[0]);
            Check(next.World.Inventory.OccupiedSlots.SequenceEqual(bag.OccupiedSlots),"the warehouse transfers to the next battle");
        }
        finally { File.Delete(path); }
    }
}
