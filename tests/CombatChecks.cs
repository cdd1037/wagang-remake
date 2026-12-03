using Wagang.Rules;
using static BattleFixture;

internal static class CombatChecks
{
    internal static void DefeatForCheck(this BattleSession battle, int person) => battle.combat.LoseHealth(person,battle.Actor(person).HP);

    internal static void CheckPhysicalPlayback(this BattleSession battle)
    {
        var hero = battle.Actor(0);
        var enemy = battle.Actor(210);
        var helper = battle.Actor(35);
        hero.Position = (6,6);
        enemy.Position = (7,6);
        helper.Position = (7,7);
        enemy.Status = helper.Status = 0;
        battle.combat.AddStat(0,3,1000);
        battle.combat.AddStat(210,1,1000);
        battle.combat.RestoreHealth(210);
        battle.combat.RandomState = 512;
        var states = battle.Actors.ToDictionary(u => u.Data.PersonId,u => u.Reading);
        var hits = battle.Siege(hero,enemy).ToList();
        Check(hits.Count(h => h.Attacker == 0 && !h.Secondary) == 2 && hits.Any(h => h.Attacker == 210) &&
            hits.Any(h => h.Attacker == 35) && helper.Acted,"siege swing order");
        helper.Position = (5,6);
        var piercing = battle.Strike(enemy,hero);
        Check(piercing.Any(h => h.Attacker == 210 && h.Defender == 35 && h.Secondary),"piercing target");
        hits.AddRange(piercing);
        var settledSeed = battle.combat.RandomState;
        foreach (var hit in hits)
        {
            Check(states[hit.Defender] == hit.Before,"hit playback started from a later state");
            Check(hit.Damage >= 0 && hit.RemainingHP >= 0,"out of bounds damage");
            states[hit.Defender] = hit.Before with { HP = hit.RemainingHP };
            if (hit.Growth is not {} growth) continue;
            foreach (var change in growth)
            {
                Check(states[change.Person] == change.Before,"growth playback order");
                states[change.Person] = change.After;
            }
        }
        Check(states.All(pair => battle.Actor(pair.Key).Reading == pair.Value) && settledSeed == battle.combat.RandomState,
            "playback diverged from the settled battle");
        Check(hits.Any(h => h.Growth is { Count: > 0 }),
            "missing growth");
    }

    internal static void CheckStrategies(this BattleSession battle)
    {
        var hero = battle.Actor(0);
        var enemy = battle.Actor(59);
        var extra = battle.Actors.First(u => u.Active && u.Data.Side >= 2 && u != enemy);
        // Give the starting player access to a fire spell for the command-layer fixture.
        var fire = battle.strategies[0];
        fire.LearningLevels[hero.Data.ClassId] = 1;
        var cells = from y in Enumerable.Range(0,battle.Map.Rows) from x in Enumerable.Range(1,battle.Map.Columns-1)
                    where !battle.TerrainAllowsStrategy(fire.Id,battle.Terrain((x,y))) && battle.At((x,y)) == null && battle.At((x-1,y)) == null
                    select (x,y);
        var invalid = cells.First();
        hero.Position = (invalid.x-1,invalid.y);
        enemy.Position = invalid;
        battle.Select(hero);
        battle.PickDestination(hero.Position);
        Check(battle.SelectCommand(new(BattleCommandKind.Strategy,fire.Id)) == null,"select fire");
        int mp = hero.MP;
        var rejected = battle.UseCommand(invalid);
        Check(!rejected.Completed && rejected.ReopenStrategies && battle.Input == PlayerInput.Command
            && battle.Selected == hero && hero.MP == mp && !hero.Acted,"terrain rejection consumed action");

        var spell = battle.strategies[2];
        spell.LearningLevels[hero.Data.ClassId] = 1;
        var targets = from y in Enumerable.Range(1,battle.Map.Rows-1) from x in Enumerable.Range(1,battle.Map.Columns-1)
                      where battle.TerrainAllowsStrategy(spell.Id,battle.Terrain((x,y))) && battle.TerrainAllowsStrategy(spell.Id,battle.Terrain((x,y-1)))
                      && battle.At((x,y)) == null && battle.At((x,y-1)) == null && battle.At((x-1,y)) == null
                      select (x,y);
        var centre = targets.First();
        hero.Position = (centre.x-1,centre.y);
        enemy.Position = centre;
        extra.Position = (centre.x,centre.y-1);
        enemy.Status |= 8;
        extra.Status |= 8;
        // Exercise the normal targeted command at the starting unit's MP budget.
        battle.strategies[spell.Id] = spell with { Mp = fire.Mp };
        Check(battle.SelectCommand(new(BattleCommandKind.Strategy,spell.Id)) == null,"select area spell");
        int hp = enemy.HP, secondHp = extra.HP;
        var cast = battle.UseCommand(centre).Cast!;
        Check(battle.RewardRecipient(0x403) == hero,"combat reward resolves the strategy caster");
        Check(cast != null && cast.Impacts[0].Unit == enemy && cast.Impacts.Any(i => i.Unit == extra)
            && hero.MP == mp && enemy.HP == hp && extra.HP == secondHp,"pre-animation state");
        battle.FinishCast(cast!);
        Check(hero.MP == mp-fire.Mp && enemy.HP < hp && extra.HP < secondHp,"post-animation state");
        int remaining = enemy.HP;
        battle.FinishCast(cast!);
        Check(hero.MP == mp-fire.Mp && enemy.HP == remaining,"duplicate settlement");
    }
}
