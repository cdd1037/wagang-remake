using Wagang.Rules;
using static BattleFixture;

internal static class StatStrategyChecks
{
    internal static void Run(string directory)
    {
        var battle = new BattleSession(directory);
        var caster = battle.Actor(0);
        var ally = battle.Actors.First(u => u != caster && u.Data.Side < 2);
        var enemy = battle.Actors.First(u => u.Data.Side >= 2);
        foreach (var u in battle.Actors) u.Presence = UnitPresence.Hidden;
        foreach (var u in new[] { caster,ally,enemy })
        {
            u.Presence = UnitPresence.OnMap;
            u.Status = 0;
        }
        caster.Position = (5,5);
        ally.Position = (6,5);
        enemy.Position = (6,6);
        ally.Data = ally.Data with { ClassId = 24,Family = 8 };
        enemy.Data = enemy.Data with { ClassId = 27,Family = 9 };
        battle.World.SetField(0,8,200);

        void Cast(int id,BattleActor target)
        {
            caster.Acted = false;
            battle.combat.ChangeMagic(0,200);
            battle.strategies[id].LearningLevels[caster.Data.ClassId] = 1;
            battle.Select(caster);
            battle.PickDestination(caster.Position);
            Check(battle.SelectCommand(new(BattleCommandKind.Strategy,id)) == null,"select "+battle.strategies[id].Name);
            var cast = battle.UseCommand(target.Position).Cast;
            Check(cast != null,"cast "+battle.strategies[id].Name);
            battle.FinishCast(cast!);
            battle.FinishPlayerAction();
        }

        Cast(54,ally);
        Check(ally.Buff(0) == 6 && ally.Buff(2) == 6 && caster.Buff(0) == 6 && enemy.Buff(0) == 3,
            "点兵 raises both stats on hybrid classes and reaches only allies in the cross");
        int movement = ally.Movement;
        Cast(48,ally);
        Check(ally.Movement == movement+2,"急行 updates the movement budget");
        caster.Status = 16;
        ally.Status = 0x7f;
        enemy.Status = 8;
        Cast(47,ally);
        Check(ally.Status == 1 && caster.Status == 0 && enemy.Status == 8,
            "超脱 clears exactly the six ailments on friendly units across the area");
        Cast(28,enemy);
        Check(enemy.Buff(2) == 0 && enemy.Buff(0) == 3,"威慑 lowers spirit on a spellcaster");
    }
}
