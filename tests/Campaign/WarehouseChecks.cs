using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class WarehouseChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory);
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
        world.LeaveParty(20,[]).ToArray();
        Check(world.Inventory.Equipment.Contains(new(21,6,127)) && world.WornItem(20,0).Id == 255,
            "leaving the party returns the individual weapon and its exact experience");
        world.RemoveItem(21);
        Check((world.Memory.Read(PartyInventory.Address) & 0xffffff) == 0x0004ff && world.Inventory.At(1) == new StoredItem(21,1,0),
            "script removal takes the earliest matching warehouse slot");

        battle.ApplyStep(new(SceneOp.Victory));
        battle.Story.ScriptNumber = 0;
        battle.Story.Scene = 1;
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
            battle.Save(path,SavePoint.Town);
            var saved = CampaignSession.LoadSave(directory,path);
            var loaded = saved.Session;
            Check(saved.Point == SavePoint.Town && loaded.World.Inventory.OccupiedSlots.SequenceEqual(bag.OccupiedSlots) &&
                loaded.World.WornItem(0,0).Id == 255,"each warehouse slot and the town equipment survive reloading");
            var next = new CampaignSession(directory,3,[new(0,1)]);
            loaded.World.CopyCampaignTo(next.World,[0]);
            Check(next.World.Inventory.OccupiedSlots.SequenceEqual(bag.OccupiedSlots),"the warehouse transfers to the next battle");
        }
        finally { File.Delete(path); }
        CheckOverflow(directory);
    }

    private static void CheckOverflow(string directory)
    {
        var battle = new CampaignSession(directory);
        var world = battle.World;
        var old = new StoredItem(0,3,255);
        world.Inventory.Receive(old);
        while (world.Inventory.Equipment.Count() < PartyInventory.Capacity) world.Inventory.Receive(new(47,255,255));
        world.Inventory.Stacks[87] = 2;
        var town = new StoryScene(directory,new(),[],[],battle,12);
        var staged = town.World;
        staged.SetField(1,16,0);
        staged.EquipSlot(1,0,23,3,47);
        staged.EquipSlot(1,1,38,3,29);
        staged.EquipSlot(1,2,63,255,255);
        int handled = 0;
        foreach (var op in town.Play(() => 1))
        {
            if (op.Code != 0x3b || op.Args[0] != 1 || town.IncomingEquipment is not {} piece) continue;
            var shop = staged.OpenOverflowShop(piece);
            switch (handled++)
            {
                case 0:
                    Check(piece == new StoredItem(23,3,47) && shop.Trade(87,1) && !shop.Closed &&
                        shop.SellEquipment(0,old) == new EquipmentSale(750,103,0) && shop.Closed &&
                        staged.Inventory.At(0) == piece && shop.SellEquipment(0,piece) == null,
                        "a stack sale keeps the full warehouse open, selling stored gear makes room and grants its fruit");
                    break;
                case 1:
                    int price = shop.Price(piece.Id,piece.Level);
                    Check(piece == new StoredItem(38,3,29) && shop.SellEquipment(TownShop.IncomingSlot,piece) ==
                        new EquipmentSale(price,null,0) && shop.Closed && !staged.Inventory.Stacks.ContainsKey(100),
                        "selling the incoming level-three armour pays its price without a fruit");
                    break;
                case 2:
                    Check(piece == new StoredItem(63,255,255),"the last departure slot keeps its accessory record");
                    shop.Close();
                    break;
            }
        }
        Check(handled == 3 && staged.Field(1,16) == 255 && staged.Inventory.Equipment.Count() == PartyInventory.Capacity &&
            !staged.Inventory.Equipment.Any(piece => piece.Id == 63) && world.Inventory.At(0) == old,
            "R_06 resolves the three departure slots in order within the town checkpoint");

        var gift = world.OfferGift(3,2);
        Check(gift == new StoredItem(3,2,0),"a full battle gift is offered with its scripted rank");
        using var spoils = battle.DistributeSpoils(new(50,[old,new(87,255,255),new(21,7,0)])).GetEnumerator();
        Check(spoils.MoveNext() && spoils.Current == old && world.Inventory.Stacks[87] == 2 &&
            spoils.MoveNext() && spoils.Current == new StoredItem(21,7,0) && world.Inventory.Stacks[87] == 3 &&
            !spoils.MoveNext() && world.Inventory.Equipment.Count() == PartyInventory.Capacity,
            "the next spoils are applied only after resuming the pending equipment offer");
    }
}
