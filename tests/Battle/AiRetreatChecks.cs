using Wagang.Rules;
using static BattleFixture;

internal static class AiRetreatChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory);
        var hero = battle.Actors.Single(a => a.Data.Slot == 0);
        var ally = battle.Actors.First(a => a.Data.Side == 1);
        var enemyLeader = battle.Actors.Single(a => a.Data.Slot == 35);
        var enemy = battle.Actors.First(a => a.Data.Slot > 35);
        foreach (var (unit,leader) in new[] { (ally,hero),(enemy,enemyLeader) })
        {
            foreach (var a in battle.Actors) a.Presence = UnitPresence.Hidden;
            unit.Presence = leader.Presence = UnitPresence.OnMap;
            leader.Position = (1,5);
            unit.AiMode = 3;
            unit.Status = 0;
            unit.Position = (10,5);
            battle.World.SetField(unit.Data.PersonId,17,0);
            battle.Map.ScriptTerrain = (_,_) => 0;
            battle.WriteLiveField(unit,33,unit.MaxHP*2/5+1);
            Check(battle.PlanAndMove(unit).Path.Count == 0,"a healthy passive unit holds its ground");
            battle.WriteLiveField(unit,31,0);
            battle.WriteLiveField(unit,33,unit.MaxHP*2/5);
            unit.AiMode = 0;
            unit.Destination = (12,5);
            var retreat = battle.PlanAndMove(unit);
            Check(retreat.Path.Count > 0 && unit.Position == (10-unit.Movement,5),
                $"slot {unit.Data.Slot} retreats toward its own commander over its scripted destination");
            unit.Position = (10,5);
            battle.WriteLiveField(unit,31,0);
            battle.Map.ScriptTerrain = (x,y) => (byte)(x == 11 && y == 5 ? 18 : 0);
            Check(battle.PlanAndMove(unit).Path.Last() == (11,5),"nearby healing terrain outweighs retreat movement");
            unit.Position = (10,5);
            battle.WriteLiveField(unit,31,0);
            unit.AiMode = 4;
            battle.Map.ScriptTerrain = (_,_) => 0;
            Check(battle.PlanAndMove(unit).Path.Last() == (12,5),"movement-only orders survive the wound threshold");
        }

        var wounded = enemy.Ai with { Id = 1024, PersonId = 1024, Family = 0, ClassId = 0, MaxHp = 100, Hp = 20 };
        Check(BattleAi.IsWounded(wounded) && !BattleAi.IsWounded(wounded with { Hp = 21 }) &&
            !BattleAi.IsWounded(wounded with { ClassId = 49 }) && !BattleAi.IsWounded(wounded with { Family = 50 }),
            "generic units use the one-fifth threshold and native class exemptions");
        Check(BattleAi.IsWounded(wounded with { PersonId = hero.Data.PersonId, Hp = 40 }),
            "a repeated named unit keeps the named retreat threshold in its separate battle slot");

        foreach (var a in battle.Actors) a.Presence = UnitPresence.Hidden;
        ally.Presence = UnitPresence.OnMap;
        ally.AiMode = 3;
        battle.WriteLiveField(ally,31,0);
        battle.AdvancePhase();
        battle.combat.LoseHealth(enemy.Data.BattleId,enemy.HP);
        foreach (int status in new[] { 8,0x40 })
        {
            enemy.Presence = UnitPresence.OnMap;
            ally.Status = status;
            battle.World.Memory.Set(10,1);
            Check(battle.AutomaticOrder().Single() == ally && battle.PlanAiMovement(ally) == null &&
                !ally.Acted && battle.World.Memory.Variable(10) == 0,"a disabled ally clears the defeat signal without acting");
            foreach (var (section,casualty) in battle.CheckEventsWithRetirements(automaticActor:ally))
            {
                Check(section == null && casualty == enemy,"an action blocked by status only scans casualties");
                battle.ApplyStep(new(SceneOp.Retire,casualty!.Data.BattleId));
            }
            Check(enemy.Presence == UnitPresence.Retired,"disabled dispatch still retires zero-HP occupants");
        }
        battle.World.Memory.Set(10,1);
        battle.WriteLiveField(ally,31,4);
        Check(!battle.AutomaticOrder().Any() && battle.PlanAiMovement(ally) == null && battle.World.Memory.Variable(10) == 1,
            "a unit with its movement bit set does not dispatch or clear the signal");
        battle.WriteLiveField(ally,31,0);
        ally.Status = 0;
        using var order = battle.AutomaticOrder().GetEnumerator();
        Check(order.MoveNext() && order.Current == ally,"the recovered ally receives a turn");
        battle.PlanAndMove(ally);
        hero.Presence = UnitPresence.OnMap;
        hero.AiMode = 1;
        Check(!order.MoveNext() && !hero.Acted,"a reinforcement waits until the next action order");
    }
}
