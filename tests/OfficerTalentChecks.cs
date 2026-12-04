using Wagang.Rules;
using static BattleFixture;

internal static class OfficerTalentChecks
{
    internal static void Run(string directory)
    {
        var game = new BattleSession(directory,7,[new(0,10),new(2,10),new(9,10),new(12,10),new(29,10)]);
        var world = game.World;
        var hero = game.Actor(0);
        var partner = game.Actor(2);
        var brother = game.Actor(12);
        var sister = game.Actor(29);
        var enemy = game.Actors.First(a => a.Data.Slot >= 35);
        foreach (var unit in game.Actors) unit.Presence = UnitPresence.Hidden;
        foreach (var unit in new[] {hero,partner,brother,sister,enemy})
        {
            unit.Presence = UnitPresence.OnMap;
            int id = unit.Data.PersonId;
            foreach (int field in new[] {20,23,26}) world.SetField(id,field,255);
            for (int field=2; field<=6; field++) world.SetField(id,field,100);
            world.SetField(id,17,0);
        }
        hero.Position = (5,5);
        partner.Position = (6,6);
        brother.Position = (5,6);
        sister.Position = (5,8);
        world.Memory.Set(3970,12);
        world.Memory.Set(3971,29);
        world.Memory.Set(3972,2);
        Check(brother.BaseStat(0) == 120 && brother.BaseStat(4) == 115 && sister.BaseStat(1) == 110 && sister.BaseStat(3) == 115,
            "both paired officers use the correct partner and Manhattan distance for each stat");
        brother.Presence = sister.Presence = UnitPresence.Hidden;
        enemy.Position = (6,5);
        enemy.Status = 8;
        world.SetField(enemy.Data.PersonId,7,9999);
        game.combat.RestoreHealth(enemy.Data.PersonId);
        game.Select(hero);
        var siege = game.Siege(hero,enemy);
        Check(siege.Any(h => h.Attacker == 2 && !h.Secondary && h.Critical) && world.Memory.Variable(3210) == 15,
            "a helper in the hero's siege gets the paired critical and records the morale ratio");
        world.Memory.Set(3969,0xffff);
        game.combat.UnansweredBlow(enemy.Data.PersonId,0,0,0);
        Check(world.Memory.Variable(3969)>>16 >= 1 && (world.Memory.Variable(3969)&0xffff) == 0xffff,
            "a strike on the hero increments his byte without disturbing the partner's counter");
        game.StartPhaseEffects().ToList();
        Check(world.Memory.Variable(3969) == 0 && partner.BaseStat(0) == 100+8*(world.Memory.Variable(3968)>>16) &&
            partner.BaseStat(0)>100,"phase recovery snapshots the counters before player regeneration clears them");

        world.Memory.Set(3977,20);
        world.SetField(0,16,0);
        world.SetField(20,16,255);
        world.SetField(0,26,61);
        int ordinary = hero.BaseMovement;
        world.SetField(20,16,0);
        Check(hero.BaseMovement == ordinary+1 && new OfficerReading(world,0).BaseMovement == hero.BaseMovement,
            "mount appraisal uses party membership for both movement and the officer display");
        int weapon = Enumerable.Range(0,38).First(i => !world.CanEquip(9,0,i,0));
        world.Memory.Set(3979,9);
        Check(world.CanEquip(9,0,weapon,0) && !world.CanEquip(9,0,weapon,1),"treasure mastery bypasses the class restriction within its slot");

        var town = world.Fork([]);
        town.SetField(10,16,255);
        uint seed = 1, expected = seed;
        int lucky = OpeningCombat.ScriptRoll(ref expected,5);
        town.Join([10,0,0],[],[],ref seed);
        int cls = town.Field(10,17)!.Value;
        int levels = town.Field(10,18)!.Value;
        var control = world.Fork([]);
        control.SetField(10,16,255);
        uint other = Enumerable.Range(2,100).Select(i => (uint)i).First(s => OpeningCombat.ScriptRoll(ref s,5) != lucky);
        control.Join([10,0,0],[],[],ref other);
        Check(seed == expected && levels > 0 && control.Field(10,17) == cls &&
            town.Field(10,2+lucky)-control.Field(10,2+lucky) == levels,
            "recruiting Sheng rolls once and carries the lucky stat through all starting levels");
    }
}
