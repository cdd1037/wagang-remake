using Wagang.Rules;
using static BattleFixture;

internal static class HandoverChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory,7,[new(0,15),new(11,15),new(13,15)]);
        var hero = battle.Actor(0);
        var fan = battle.Actor(11);
        var recipient = battle.Actor(13);
        foreach (var unit in battle.Actors)
            unit.Presence = unit.Data.Slot < 3 ? UnitPresence.OnMap : UnitPresence.Hidden;
        hero.Position = (2,2);
        fan.Position = (1,2);
        recipient.Position = (2,3);
        battle.World.SetField(recipient.Data.PersonId,26,255);
        var inventory = battle.World.Inventory;
        battle.World.GrantItem(47,1);
        battle.World.GrantItem(47,1);
        inventory.Stacks[87] = 200;
        Check(!battle.CanHandover(fan),"Fan Hu's enable check omits 47 and consumables");
        void Command(BattleActor unit)
        {
            battle.Select(unit);
            Check(battle.PickDestination(unit.Position) != null,"handover command opens");
        }
        void Target(int item) => Check(battle.SelectCommand(new(BattleCommandKind.Handover,item)) == null,"select handover");

        battle.World.SetField(0,26,64);
        battle.combat.RestoreHealth(0);
        Command(hero);
        Target(64);
        Check(!battle.UseCommand(hero.Position).Completed && !battle.UseCommand((4,2)).Completed,"reject self or distance");
        var foe = battle.Actors.First(a => a.Data.Side >= 2);
        foe.Position = (3,3);
        foe.Presence = UnitPresence.OnMap;
        Check(!battle.UseCommand(foe.Position).Completed,"reject an adjacent enemy");
        battle.World.SetField(13,26,53);
        Check(!battle.UseCommand(recipient.Position).Completed && hero.Equipment(2) == 64 && !hero.Acted,"reject occupied slot");
        battle.Cancel();
        battle.World.SetField(0,26,56);
        battle.World.SetField(13,26,255);
        Target(56);
        Check(!battle.UseCommand(recipient.Position).Completed && recipient.Equipment(2) < 0,"reject an incompatible family");
        battle.Cancel();
        battle.World.SetField(0,26,64);
        battle.combat.RestoreHealth(0);
        Target(64);
        for (int i=0;i<198;i++) battle.World.GrantItem(53,1);
        Check(!battle.UseCommand(fan.Position).Completed && hero.Equipment(2) == 64 && !hero.Acted,"full warehouse preserves item and turn");
        while (inventory.RemoveFirst(53)) { }
        Check(battle.UseCommand(fan.Position).HandoverItemId == 64 && hero.Equipment(2) < 0 &&
            hero.HP == hero.MaxHP && battle.Rewards[64] == 1,"return equipped item to Fan Hu");
        battle.FinishPlayerAction();
        Check(hero.Acted,"handover consumes the giver's turn");

        Command(fan);
        Check(battle.HandoverItems(fan).SequenceEqual([47,64]),"bag lists special accessory once");
        Target(47);
        Check(battle.ForecastAt(recipient.Position)?.Effect == "冲锋攻击","extended effect handover forecast");
        battle.Cancel();
        Check(battle.Rewards[47] == 2 && !fan.Acted,"cancelling Fan Hu preserves the warehouse");
        Target(47);
        Check(battle.UseCommand(recipient.Position).HandoverItemId == 47 && recipient.Equipment(2) == 47 &&
            battle.Rewards[47] == 1,"Fan Hu gives one copy across a diagonal");
        battle.FinishPlayerAction();
        Command(recipient);
        Target(47);
        Check(battle.UseCommand(hero.Position).HandoverItemId == 47 && hero.Equipment(2) == 47 &&
            recipient.Equipment(2) < 0 && battle.Rewards[47] == 1,"ordinary direct handover");
        battle.FinishPlayerAction();
        string save = Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wgb");
        try
        {
            battle.Save(save);
            var loaded = CampaignSession.FromSave(directory,save);
            Check(loaded.Actor(0).Equipment(2) == 47 && loaded.Actor(13).Equipment(2) < 0 &&
                loaded.Actor(11).Acted && loaded.Rewards[47] == 1,"handover saved with actor and warehouse");
        }
        finally { File.Delete(save); }
        Console.WriteLine("Passed direct handover, Fan Hu's bag, recipient checks, cancellation and save.");
    }
}
