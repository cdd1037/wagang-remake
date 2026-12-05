using Wagang.Rules;
using static BattleFixture;

internal static class TownShopChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory);
        battle.ApplyStep(new(SceneOp.Victory));
        battle.Story.ScriptNumber = 0;
        battle.Story.Scene = 1;
        battle.World.SetField(0xc02,27,1);
        battle.World.SetField(20,16,255);
        battle.World.Gold = 10000;
        var scene = battle.BeginStory(directory);
        scene.Variables[ScriptWorld.ScenarioCounter] = 4;
        Check(scene.CanShop(true) && scene.CanShop(false),"town commerce is enabled by the toolbar");
        scene.Flags.Add(0xf2);
        Check(!scene.CanShop(true) && scene.CanShop(false),"the buy and sell flags are independent");
        scene.Flags.Remove(0xf2);
        var shop = scene.OpenShop(true);
        Check(shop.Items.SequenceEqual([87]) && shop.Maximum(88) == 0,"stock follows the current scenario counter");
        int regular = shop.Price(87);
        scene.World.SetField(20,16,0);
        int price = shop.Price(87);
        int cash = shop.Cash;
        Check(price == regular*4/5 && price > 0,"Jia's party membership discounts the purchase");
        scene.Items[87] = 97;
        Check(shop.Maximum(87) == 2 && !shop.Trade(87,3) && shop.Cash == cash &&
            shop.Trade(87,2) && shop.Held(87) == 99 && shop.Maximum(87) == 0 && shop.Cash == cash-2*price,
            "the stock limit is enforced before charging");
        var seller = scene.OpenShop(false);
        Check(seller.Price(87) == regular*3/4 && seller.Trade(87,3),"sales keep their regular price");
        int expected = cash-2*price+3*seller.Price(87);
        scene.FinishInventoryChanges(scene.Progress.View);
        Check(battle.Story.Scene == 1 && battle.Gold == expected && battle.Rewards[87] == 96 &&
            !shop.Trade(87,1),"closing the shop commits the trade without consuming a town event");
        string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wgb");
        try
        {
            battle.SetScriptSaving(0);
            Check(!battle.CanSaveAt(SavePoint.Town),"the script can disable saving in town");
            battle.SetScriptSaving(1);
            battle.Save(path,SavePoint.Town);
            var saved = CampaignSession.LoadSave(directory,path);
            Check(saved.Point == SavePoint.Town && saved.Session.BeginStory(directory).Items[87] == 96 &&
                saved.Session.Gold == expected,"trade survives a town checkpoint");
        }
        finally { File.Delete(path); }
        battle.World.Inventory.Stacks[87] = 255;
        battle.ApplyStep(new(SceneOp.Spoils,Spoils:new(50,[new(87,255,255)])));
        Check(battle.Rewards[87] == 255 && battle.Gold == expected+50,"the default spoils step pays once even when the item stack is full");

        for (int person=0; person<26; person++) battle.World.SetField(person,16,255);
        foreach (int person in new[]{0,20})
            battle.World.SetField(person,16,0);
        battle.World.SetField(0,18,1);
        battle.World.SetField(20,18,9);
        Check(battle.PrepareSpoils(100,[]).Gold == 1300,"battle pay uses the party's average level");
        CheckEquipment(directory);
    }

    private static void CheckEquipment(string directory)
    {
        var battle = new CampaignSession(directory);
        battle.ApplyStep(new(SceneOp.Victory));
        battle.Story.ScriptNumber = 0;
        battle.Story.Scene = 1;
        battle.World.SetField(0xc02,27,1);
        var scene = battle.BeginStory(directory);
        var world = scene.World;
        var bag = world.Inventory;
        scene.Variables[ScriptWorld.ScenarioCounter] = 4;
        scene.Flags.Add(0xf1);
        world.SetField(0,16,0);
        world.SetField(20,16,0);
        world.Memory.Set(3979,0);
        world.EquipSlot(0,0,0,3,255);
        world.Gold = 12000;
        var buy = scene.OpenShop(true);
        var sell = scene.OpenShop(false);
        Check(buy.Equipment.Select(row => row.Piece.Id).SequenceEqual([0,3,6,15,38,41]) &&
            !buy.BuyEquipment(-1,3) && !buy.BuyEquipment(0,21),"warehouse purchases require listed stock and a party member");
        var old = new StoredItem(0,3,255);
        Check(buy.BuyEquipment(0,3) && world.Gold == 11600 && world.WornItem(0,0) == new StoredItem(3,1,0) &&
            bag.At(0) == old,"the discounted purchase equips a new weapon and preserves the old piece");
        bag.Receive(new(0,1,17));
        Check(sell.SellEquipment(0,old) == new EquipmentSale(750,103,0) && bag.Stacks[103] == 1 &&
            bag.At(1) == new StoredItem(0,1,17) && sell.SellEquipment(0,old) == null && world.Gold == 12350,
            "selling one level-three piece grants its fruit exactly once");
        bag.Receive(old);
        bag.Stacks[103] = 255;
        Check(sell.Price(103) == -1 && sell.SellEquipment(0,old) == new EquipmentSale(750,103,65535) &&
            world.Gold == 78635 && bag.Stacks[103] == 255,"a full fruit stack pays the original unsigned price");
        while (bag.Equipment.Count() < PartyInventory.Capacity) bag.Receive(new(47,255,255));
        Check(!buy.BuyEquipment(0,3) && world.Gold == 78635,"a full warehouse prevents displacing the worn weapon");
        world.EquipSlot(0,0,255,255,255);
        Check(buy.BuyEquipment(0,3) && bag.Equipment.Count() == PartyInventory.Capacity,
            "a full warehouse permits purchasing into an empty equipment slot");
        scene.FinishInventoryChanges(scene.Progress.View);
        Check(battle.World.WornItem(0,0) == new StoredItem(3,1,0) && battle.Gold == 78235 &&
            battle.World.Inventory.Stacks[103] == 255,"the town checkpoint commits equipment, fruit and gold together");
    }
}
