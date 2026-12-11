using System.Collections.Generic;
using System.Linq;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    private BattleActor[] NearbySpecialTargets(BattleActor actor)
    {
        Cell[] offsets = [(-1,-1),(-1,1),(1,-1),(1,1),(0,-1),(-1,0),(0,1),(1,0)];
        int start = combat.SpecialRange(actor.Data.BattleId) == 0 && (actor.Status & 0x20) == 0 ? 4 : 0;
        return offsets.Skip(start).Select(d => At((actor.Position.X+d.X,actor.Position.Y+d.Y)))
            .OfType<BattleActor>().Where(u => u.Data.Slot >= 35).ToArray();
    }

    private IEnumerable<BattleActor> SweepTargets(BattleActor primary,Cell direction)
    {
        foreach (int offset in new[] {0,-1,-2,1,2})
        {
            var c = primary.Position;
            if (direction.X == 0) c.X += offset;
            else c.Y += offset;
            if (At(c) is {} unit && unit.Data.Slot >= 35) yield return unit;
        }
    }

    private bool SpecialCellOnMap(Cell c) => (uint)c.X < Map.Columns && (uint)c.Y < Map.Rows;
    private bool CanStandSpecial(BattleActor unit,Cell c) => SpecialCellOnMap(c) &&
        (World.OccupantAt(c) is not {} other || other == unit) && movement.TerrainCost(Map,c,MovementFor(unit)) < 255;

    private static void WalkSpecial(BattleActor unit,IReadOnlyList<Cell> path,List<SpecialWalk> walks,int cleared = 0)
    {
        walks.Add(new(unit,unit.Position,path,cleared));
        Place(unit,path);
    }

    private bool ChargeThrough(BattleActor actor,Cell d,SpecialAttack result)
    {
        if ((actor.Status & 2) != 0) return false;
        var path = new List<Cell>();
        var c = actor.Position;
        while (true)
        {
            c = (c.X+d.X,c.Y+d.Y);
            if (!SpecialCellOnMap(c)) return false;
            path.Add(c);
            if (World.OccupantAt(c) is not {} other) break;
            if (other.Data.Slot < 35) return false;
        }
        if (!CanStandSpecial(actor,c)) return false;
        WalkSpecial(actor,path,result.Displacements);
        return true;
    }

    private void ClearMoved(BattleActor unit) =>
        WriteLiveField(unit,31,LiveField(unit,31).GetValueOrDefault() & ~4);

    private void PushSpecial(BattleActor unit,Cell d,SpecialAttack result)
    {
        var dest = (unit.Position.X+d.X,unit.Position.Y+d.Y);
        if (!CanStandSpecial(unit,dest)) return;
        int cleared = unit.Status & 0x4a;
        unit.Status &= ~0x4a;
        WalkSpecial(unit,[dest],result.Displacements,cleared);
        ClearMoved(unit);
    }

    private (Cell Destination,int Stop) FindLure(BattleActor target,Cell[] trail)
    {
        for (int i=1; i<trail.Length-1; i++)
        {
            var c = trail[i];
            if (CanStandSpecial(target,c)) return (c,i);
            var prev = trail[i-1];
            foreach (Cell basis in new[] {prev,c})
                foreach (int sign in new[] {1,-1})
                {
                    Cell side = prev.X == c.X ? (basis.X+sign,basis.Y) : (basis.X,basis.Y+sign);
                    if (side == target.Position || CanStandSpecial(target,side)) return (side,i);
                }
        }
        return (trail[^1],trail.Length-1);
    }

    private void LureTarget(BattleActor actor,BattleActor target,SpecialAttack result)
    {
        Cell[] trail = [origin,..commandPath];
        // The lure is chosen while the actor still occupies the end of the approach.
        var (dest,stop) = FindLure(target,trail);
        int cleared = target.Status & 0x4a;
        target.Status &= ~0x4a;
        WalkSpecial(actor,trail.SkipLast(1).Reverse().ToArray(),result.Approach);
        var start = target.Position;
        var path = new List<Cell>();
        void MoveTo(Cell cell)
        {
            if (MovesFor(target,255,MovementFor(target)).Destinations.TryGetValue(cell,out var route))
            {
                Place(target,route);
                path.AddRange(route);
            }
            else
            {
                target.Position = cell;
                path.Add(cell);
            }
        }
        for (int i=trail.Length-1; i>=stop; i--)
            if (CanStandSpecial(target,trail[i])) MoveTo(trail[i]);
        if (dest != trail[stop] && CanStandSpecial(target,dest)) MoveTo(dest);
        result.Approach.Add(new(target,start,path,cleared));
    }
}
