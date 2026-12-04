using Wagang.Rules;
using static BattleFixture;

internal static class TownShopChecks
{
    internal static void Run(string directory)
    {
        var battle = new BattleSession(directory);
        battle.ApplyStep(new(SceneOp.Victory));
        battle.Aftermath.ScriptNumber = 0;
        battle.Aftermath.Scene = 1;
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
        Check(battle.Aftermath.Scene == 1 && battle.Gold == expected && battle.Rewards[87] == 96 &&
            !shop.Trade(87,1),"closing the shop commits the trade without consuming a town event");
        string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wgb");
        try
        {
            battle.Save(path);
            var loaded = BattleSession.FromSave(directory,path);
            Check(loaded.BeginStory(directory).Items[87] == 96 && loaded.Gold == expected,"trade survives a town checkpoint");
        }
        finally { File.Delete(path); }
        battle.World.Inventory.Stacks[87] = 255;
        battle.AwardSpoils(new(0,[new(87,255,255)]));
        Check(battle.Rewards[87] == 255 && battle.Gold == expected,"a capped scenario reward preserves cash and stock");

        for (int person=0; person<26; person++) battle.World.SetField(person,16,255);
        foreach (int person in new[]{0,20})
            battle.World.SetField(person,16,0);
        battle.World.SetField(0,18,1);
        battle.World.SetField(20,18,9);
        Check(battle.PrepareSpoils(100,[]).Gold == 1300,"battle pay uses the party's average level");
    }
}
