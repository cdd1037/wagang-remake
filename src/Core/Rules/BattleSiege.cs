using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal sealed partial class BattleSession
{
    private CombatTarget? Behind(BattleActor source, BattleActor primary, int dx, int dy)
    {
        var offset = combat.PiercingOffset(source.Data.PersonId, dx, dy);
        if (offset == null) return null;
        var extra = At((primary.Position.X + offset.Value.X, primary.Position.Y + offset.Value.Y));
        if (extra == null || (extra.Data.Side >= 2) == (source.Data.Side >= 2)) return null;
        return new CombatTarget(extra.Data.PersonId, Terrain(extra.Position), (extra.Status & 8) != 0);
    }

    private void RecordCombatResult(BattleActor source,OpeningEventUnit[] before)
    {
        if (before.Any(u => u.Active && combat.Health(u.PersonId) == 0)) World.Memory.Set(10,1);
        // Only S_00 replaces its hpcur script with this action-end sampler.
        if (BattleNumber != 1 || !source.Data.PlayerControlled || Phase != OpeningPhase.Player) return;
        var drops = OpeningDrops.Roll(before.Select(u => u with { HitPoints = combat.Health(u.PersonId) }), combat.Roll);
        foreach (var (id,count) in new[]{(3007,drops.Heaven),(3008,drops.Earth),(3009,drops.Human)})
            variables[id] = variables.GetValueOrDefault(id) + count;
    }

    // wagan.wa 0x4D698E, orthogonal helpers precede diagonal helpers.
    private static readonly (int X, int Y)[] SiegeNeighbors =
        [(1,0),(-1,0),(0,1),(0,-1),(1,-1),(1,1),(-1,1),(-1,-1)];

    private bool MeleeRange(BattleActor actor, int dx, int dy)
    {
        int range = combat.RangeCode(actor.Data.PersonId);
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
        combat.RangeCode(actor.Data.PersonId) is not (2 or 3 or 4) && CanSiege(actor,target);

    public IReadOnlyList<CombatHit> Siege(BattleActor leader, BattleActor target)
    {
        if (!CanSiege(leader,target)) return [];
        var hits = new List<CombatHit>();
        var before = EventUnits();
        var assistants = Helpers(leader,target).ToArray();
        foreach (var attacker in assistants.Prepend(leader))
        {
            // 0x4D6DFD marks every participant in the precomputed list, even after a lethal earlier blow.
            if (attacker != leader) attacker.Acted = true;
            if (!target.Active) continue;
            attacker.Face(attacker.Position,target.Position);
            int x = target.Position.X-attacker.Position.X, y = target.Position.Y-attacker.Position.Y;
            hits.AddRange(combat.Strike(attacker.Data.PersonId,target.Data.PersonId,Terrain(attacker.Position),
                Terrain(target.Position),(target.Status & 8) != 0,false,x,y,Behind(attacker,target,x,y),allowCounter:false));
        }
        if (target.Active && (target.Status & (8|0x20)) == 0 && combat.EquipmentEffect(leader.Data.PersonId,44) == null)
        {
            int x = leader.Position.X-target.Position.X, y = leader.Position.Y-target.Position.Y;
            hits.AddRange(combat.CounterOnly(target.Data.PersonId, leader.Data.PersonId,Terrain(target.Position),
                Terrain(leader.Position), x, y, Behind(target,leader,x,y), Behind(leader,target,-x,-y),
                allowReply:(leader.Status & (8|0x20)) == 0));
        }
        RecordCombatResult(leader,before);
        RememberAttack(hits);
        return hits;
    }
}
