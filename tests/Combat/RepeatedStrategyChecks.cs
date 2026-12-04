using Wagang.Rules;
using static BattleFixture;

internal static class RepeatedStrategyChecks
{
    internal static void Run(string directory)
    {
        var battle = new BattleSession(directory);
        var caster = battle.Actor(0);
        var enemies = battle.Actors.Where(u => u.Data.Side >= 2 && u.Data.PersonId != 137).Take(4).ToArray();
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        caster.Presence = UnitPresence.OnMap;
        caster.Position = (5,5);
        battle.World.SetField(0,7,5000);
        battle.World.SetField(0,8,200);
        battle.World.SetField(0,26,255);
        battle.Map.ScriptTerrain = (_,_) => 0;
        foreach (var enemy in enemies)
        {
            enemy.Presence = UnitPresence.OnMap;
            enemy.Status = 8;
            battle.World.SetField(enemy.Data.PersonId,7,5000);
            battle.combat.RestoreHealth(enemy.Data.PersonId);
        }
        var main = enemies[0];
        var north = enemies[1];
        var east = enemies[2];
        var far = enemies[3];
        main.Position = (6,5);
        north.Position = (6,4);
        east.Position = (7,5);
        far.Position = (8,5);
        Check(battle.StrategyArea(caster,battle.strategies[20]) == 0,"the holder table starts unassigned");
        battle.World.Memory.Set(3988,0);

        StrategyCast SelectCast(int id,BattleActor target)
        {
            var spell = battle.strategies[id];
            spell.LearningLevels[caster.Data.ClassId] = 1;
            caster.Acted = false;
            battle.combat.ChangeMagic(0,200);
            battle.Select(caster);
            battle.PickDestination(caster.Position);
            Check(battle.SelectCommand(new(BattleCommandKind.Strategy,id)) == null &&
                battle.StrategyCursorArea == battle.StrategyArea(caster,spell),"the targeting cursor uses the effective area");
            return battle.UseCommand(target.Position).Cast!;
        }
        battle.combat.LoseHealth(north.Data.PersonId,north.HP-1);
        var drain = SelectCast(20,main);
        Check(drain.First.Impacts.Select(i => i.Unit).SequenceEqual(new[] {main,north,east}),"the first wave starts at the selected unit");
        int hp = caster.HP, mp = caster.MP, beforeEast = east.HP;
        var second = battle.BeginRepeat(drain)!;
        Check(north.HP == 0 && east.HP < beforeEast && caster.MP == mp && drain.AbsorbedHealth == 0 &&
            second.Impacts.Select(i => i.Unit).SequenceEqual(new[] {main,east}) && battle.BeginRepeat(drain) == null,
            "the repeat uses surviving slots, leaves a fallen first drain result at zero, and spends no extra MP");
        int fee = battle.StrategyCost(caster,drain.Spell,caster.Position);
        battle.FinishCast(drain);
        Check(caster.HP == hp && caster.MP == mp-fee && battle.FinishCast(drain).Count == 0 &&
            battle.World.Memory.Variable(10) == 1,"both waves share one fee and record the defeat");
        battle.FinishPlayerAction();

        battle.combat.RestoreHealth(north.Data.PersonId);
        var line = SelectCast(4,main);
        Check(line.First.Impacts.Select(i => i.Unit).SequenceEqual(new[] {main,east,far}),"the old five-cell line becomes two cells beyond the target");
        battle.FinishCast(line);
        Check(line.Second?.Impacts.Count == 3,"headless settlement also runs the second wave");
        battle.FinishPlayerAction();

        var heal = SelectCast(39,caster);
        battle.FinishCast(heal);
        Check(heal.Second == null && battle.StrategyArea(caster,heal.Spell) == 1,"healing expands its area and runs only once");
    }
}
