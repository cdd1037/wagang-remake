using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal sealed record AttackRound(IReadOnlyList<CombatHit> Hits,HammerBarrage? Barrage = null);
internal readonly record struct BarrageStatus(BattleActor Unit,int Before,int After);
internal sealed record HammerBarrage(BattleActor User,List<BarrageStatus> Statuses,List<GrowthChange> OpeningGrowth);

internal sealed partial class CampaignSession
{
    // 0x4D83FE snapshots the adjacent occupancy slots, then draws with replacement.
    private AttackRound HammerAttack(BattleActor actor,BattleActor selectedTarget)
    {
        var hits = new List<CombatHit>();
        var barrage = new HammerBarrage(actor,[],[]);
        int id = actor.Data.PersonId;
        bool Enemy(BattleActor unit) => (unit.Data.Slot < 35) != (actor.Data.Slot < 35);
        var candidates = new List<BattleActor>(8);
        for (int y=-1; y<=1; y++)
            for (int x=-1; x<=1; x++)
                if ((x != 0 || y != 0) && World.OccupantAt((actor.Position.X+x,actor.Position.Y+y)) is {} unit && Enemy(unit))
                    candidates.Add(unit);
        RememberAttackPair(actor,selectedTarget);
        for (int i=0; i<3 && candidates.Count>0; i++)
        {
            var victim = candidates[combat.Roll(candidates.Count)];
            RememberAttackPair(actor,victim);
            if (!victim.Active)
            {
                World.Tables.SecondStrike = false;
                var growth = combat.SkippedSpecialGrowth(id);
                if (hits.Count == 0) barrage.OpeningGrowth.AddRange(growth);
                else hits[^1] = hits[^1] with { Growth = (hits[^1].Growth ?? []).Concat(growth).ToArray() };
                continue;
            }
            actor.Face(actor.Position,victim.Position);
            victim.Face(victim.Position,actor.Position);
            hits.AddRange(combat.UnansweredBlow(id,victim.Data.BattleId,Terrain(actor.Position),Terrain(victim.Position)));
        }
        // 0x4D8632 adds fear and seal within four cells. The original's 15-slot buffer can overflow.
        for (int dx=-4; dx<=4; dx++)
        {
            int reach = 4-Math.Abs(dx);
            for (int dy=-reach; dy<=reach; dy++)
            {
                var unit = World.OccupantAt((actor.Position.X+dx,actor.Position.Y+dy));
                if (unit == null || (unit.Data.Slot < 35) != (actor.Data.Side >= 2) ||
                    combat.EquipmentEffect(unit.Data.BattleId,57).HasValue) continue;
                int before = unit.Status;
                unit.Status |= 0x24;
                if (before != unit.Status) barrage.Statuses.Add(new(unit,before,unit.Status));
            }
        }
        return new(hits,barrage);
    }
}
