using Wagang.Rules;
using static BattleFixture;

internal static class StrategyCommandChecks
{
    internal static void Run(CampaignSession battle)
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
        spell.LearningLevels[hero.Data.ClassId] = 0;
        spell.LearningLevels[enemy.Data.ClassId] = 1;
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
        // 孙子兵法 copies an adjacent enemy's spell and 孔明鹤氅 discounts its actual cost.
        battle.combat.SetScriptField(0,26,76);
        battle.combat.SetScriptField(0,23,51);
        int cost = spell.Mp-spell.Mp/2;
        Check(!battle.LearnedStrategies(hero).Contains(spell) && battle.CommandStrategies(hero).Contains(spell) &&
            battle.StrategyCost(hero,spell,hero.Position) == cost,"strategy imitation and discounted MP");
        Check(battle.SelectCommand(new(BattleCommandKind.Strategy,spell.Id)) == null,"select area spell");
        int hp = enemy.HP, secondHp = extra.HP;
        var cast = battle.UseCommand(centre).Cast!;
        Check(battle.RewardRecipient(0x403) == hero,"combat reward resolves the strategy caster");
        Check(cast != null && cast.Impacts[0].Unit == enemy && cast.Impacts.Any(i => i.Unit == extra)
            && hero.MP == mp && enemy.HP == hp && extra.HP == secondHp,"pre-animation state");
        battle.FinishCast(cast!);
        Check(hero.MP == mp-cost && enemy.HP < hp && extra.HP < secondHp,"post-animation state");
        int remaining = enemy.HP;
        battle.FinishCast(cast!);
        Check(hero.MP == mp-cost && enemy.HP == remaining,"duplicate settlement");
    }
}
