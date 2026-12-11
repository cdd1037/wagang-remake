using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    // wagan.wa 0x4D698E, orthogonal helpers precede diagonal helpers.
    private static readonly (int X, int Y)[] SiegeNeighbors =
        [(1,0),(-1,0),(0,1),(0,-1),(1,-1),(1,1),(-1,1),(-1,-1)];

    private bool MeleeRange(BattleActor actor, int dx, int dy)
    {
        int range = combat.RangeCode(actor.Data.BattleId);
        int x = Math.Abs(dx), y = Math.Abs(dy);
        return range switch
        {
            0 or 5 => x + y == 1,
            1 or 6 or 10 or 12 or 13 => Math.Max(x,y) == 1,
            _ => false
        };
    }

    private IEnumerable<BattleActor> Helpers(BattleActor leader, BattleActor target)
    {
        foreach (var (x,y) in SiegeNeighbors)
        {
            var helper = At((target.Position.X+x, target.Position.Y+y));
            if (helper != null && helper != leader && !helper.Acted && (helper.Status & (8|0x20)) == 0 &&
                (helper.Data.Side >= 2) == (leader.Data.Side >= 2) && MeleeRange(helper,x,y))
                yield return helper;
        }
    }

    public bool CanSiege(BattleActor leader, BattleActor? target) =>
        target != null && leader.Active && CanAttack(leader,target) && Helpers(leader,target).Any();

    public bool CanSelectSiege() => Input == PlayerInput.Command && Selected is {} actor &&
        Actors.Any(a => MeleeRange(actor,a.Position.X-actor.Position.X,a.Position.Y-actor.Position.Y) && CanSiege(actor,a));

    public bool CanAiSiege(BattleActor actor,BattleActor target) =>
        Math.Max(Math.Abs(target.Position.X-actor.Position.X),Math.Abs(target.Position.Y-actor.Position.Y)) == 1 &&
        combat.RangeCode(actor.Data.BattleId) is not (2 or 3 or 4) && CanSiege(actor,target);

    public IReadOnlyList<CombatHit> Siege(BattleActor leader, BattleActor target)
    {
        if (!CanSiege(leader,target)) return [];
        var hits = new List<CombatHit>();
        var before = EventUnits();
        int dx = target.Position.X-leader.Position.X, dy = target.Position.Y-leader.Position.Y;
        bool preempt = combat.TryBreakSiege(leader.Data.BattleId,target.Data.BattleId,Terrain(leader.Position),
            Terrain(target.Position),dx,dy,hits);
        if (hits.Count > 0)
        {
            RememberAttack(hits);
            RecordCombatResult(leader,before);
            return hits;
        }
        var assistants = Helpers(leader,target).ToArray();
        foreach (var attacker in assistants.Prepend(leader))
        {
            // Remake rule: end the siege after a lethal attack and preserve unused helpers' actions.
            if (!target.Active) break;
            bool helper = attacker != leader;
            int flags = LiveField(attacker,31).GetValueOrDefault();
            if (helper) WriteLiveField(attacker,31,flags | 6);
            var blows = combat.UnansweredBlow(attacker.Data.BattleId,target.Data.BattleId,Terrain(attacker.Position),
                Terrain(target.Position),helper);
            // Native 0x4D6E13 marks the helper after the full attack, including any follow-up swing.
            if (helper) blows[^1] = blows[^1] with { AttackerActionFlagsBefore = flags & 6 };
            hits.AddRange(blows);
            RememberAttack(blows,helper);
        }
        if (!preempt && target.Active && combat.EquipmentEffect(leader.Data.BattleId,44) == null)
        {
            int x = leader.Position.X-target.Position.X, y = leader.Position.Y-target.Position.Y;
            var counters = combat.CounterOnly(target.Data.BattleId,leader.Data.BattleId,Terrain(target.Position),
                Terrain(leader.Position),x,y);
            hits.AddRange(counters);
            RememberAttack(counters);
        }
        RecordCombatResult(leader,before);
        return hits;
    }
}
