using Wagang.Rules;
using static BattleFixture;

internal static class AiStrategyChecks
{
    internal static void Run(string directory)
    {
        CheckHealingPriority(directory);
        CheckDrainPriority(directory);
        CheckDuplicateTarget(directory);
    }

    private static void CheckHealingPriority(string directory)
    {
        var battle = new CampaignSession(directory,37,[new(0,45)]);
        var caster = battle.Actor(65);
        var target = battle.Actor(17);
        PlaceForStrategy(battle,caster,target,(6,5));
        battle.WriteLiveField(target,33,1);
        battle.AdvancePhase();
        battle.AdvancePhase();

        foreach (var (mp,expected) in new[] { (caster.MaxMP,43), (17,40), (6,39) })
        {
            battle.WriteLiveField(caster,31,0);
            battle.WriteLiveField(caster,34,mp);
            var plan = battle.PlanAndMove(caster);
            Check(plan.Target == target && battle.PlannedStrategy == expected,
                $"S_18 healer picks the highest affordable single-target heal with {mp} MP");
        }
    }

    private static void CheckDrainPriority(string directory)
    {
        var battle = LoadS23(directory);
        var caster = battle.Actor(182);
        var target = battle.Actor(51);
        PlaceForStrategy(battle,caster,target,(7,5));
        battle.AdvancePhase();

        foreach (var (hp,expected) in new[] { (caster.MaxHP*2/5+1,35), (caster.MaxHP*2/5,20) })
        {
            battle.WriteLiveField(caster,31,0);
            battle.WriteLiveField(caster,33,hp);
            battle.combat.RandomState = 1;
            var plan = battle.PlanAndMove(caster);
            Check(plan.Target == target && battle.PlannedStrategy == expected,
                "S_23 strategist values the extra HP recovery from 暗算 when heavily wounded");
        }
    }

    private static void CheckDuplicateTarget(string directory)
    {
        var battle = LoadS23(directory);
        var caster = battle.Actor(128);
        var party = battle.Actor(5);
        var guest = battle.Actors.Single(a => a.Data.PersonId == 5 && a.Data.Slot == 33);
        PlaceForStrategy(battle,caster,guest,(6,5));
        party.Presence = UnitPresence.OnMap;
        party.Position = (9,9);
        guest.AiMode = 1;
        guest.Data = guest.Data with { Family = 0 };
        battle.World.SetField(caster.Data.PersonId,8,200);
        battle.combat.ChangeMagic(caster.Data.BattleId,200);
        foreach (int id in new[] {44,45,57}) battle.strategies[id].LearningLevels[caster.Data.ClassId] = 1;
        battle.AdvancePhase();

        foreach (var (partyFlags,guestFlags,eligible) in new[] { (0,4,true), (6,0,false) })
        {
            battle.WriteLiveField(party,31,partyFlags);
            battle.WriteLiveField(guest,31,guestFlags);
            battle.WriteLiveField(caster,31,0);
            foreach (int id in new[] {44,45,57})
                Check(battle.CanCastAt(caster,caster.Position,battle.strategies[id],guest) == eligible,
                    $"AI strategy {id} reads the target guest's own action flags");
            var plan = battle.PlanAndMove(caster);
            Check((plan.Target == guest && battle.PlannedStrategy == 57) == eligible,
                "AI schedules 战备 according to the selected guest slot");
        }
    }

    private static CampaignSession LoadS23(string directory)
    {
        var events = BattleScenario.Load(directory,47);
        var formation = events.Deployment!.Select(new HashSet<int> {828,829});
        return new CampaignSession(directory,47,[new(0,30),new(1,30),new(22,30),new(23,30),new(5,30),new(17,30)],
            events:events,formation:formation);
    }

    private static void PlaceForStrategy(CampaignSession battle,BattleActor caster,BattleActor target,(int X,int Y) targetPosition)
    {
        foreach (var actor in battle.Actors) actor.Presence = UnitPresence.Hidden;
        caster.Presence = target.Presence = UnitPresence.OnMap;
        caster.Position = (5,5);
        target.Position = targetPosition;
        caster.AiMode = 2;
        battle.Map.ScriptTerrain = (_,_) => 0;
    }
}
