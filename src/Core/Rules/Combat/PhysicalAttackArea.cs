using System;
using System.Collections.Generic;
using System.Linq;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    // 0x435D6C takes the orthogonal cells clockwise first, then the diagonals.
    private static readonly Cell[] AttackNeighbors =
        [(0,-1),(1,0),(0,1),(-1,0),(1,-1),(1,1),(-1,1),(-1,-1)];
    private static readonly (Cell First,Cell Second)[] SweepOffsets =
        [((-1,0),(1,0)),((0,-1),(0,1)),((-1,0),(1,0)),((0,1),(0,-1)),
         ((0,1),(-1,0)),((0,-1),(-1,0)),((1,0),(0,-1)),((0,1),(1,0))];

    // A hover needs only the footprint. The center may be empty or occupied by an ally.
    internal IReadOnlyList<Cell> PreviewPhysicalArea(BattleActor source,Cell center)
    {
        if (!Map.Contains(center) || !InRange(source,center)) return [];
        int area = combat.AttackArea(source.Data.BattleId);
        return area is 1 or 2 or 4 or 5 or 6
            ? PhysicalAreaPattern(source.Position,center,area).Where(Map.Contains).ToArray()
            : [];
    }

    public IReadOnlyList<CombatTarget> CollectPhysicalTargets(int attacker,int defender,int area)
    {
        var source = Actor(attacker);
        var primary = Actor(defender);
        var result = new List<CombatTarget>();
        foreach (var cell in PhysicalAreaPattern(source.Position,primary.Position,area))
        {
            // A defeated enemy still occupying its cell extends a charge, but takes no further hits.
            var unit = area == 12 ? World.OccupantAt(cell) : At(cell);
            if (unit == null || unit == primary || (unit.Data.Side >= 2) == (source.Data.Side >= 2))
            {
                if (area == 12) break;
                continue;
            }
            if (unit.Active) result.Add(new(unit.Data.BattleId,Terrain(cell)));
        }
        return result;
    }

    private static IEnumerable<Cell> PhysicalAreaPattern(Cell from,Cell center,int area)
    {
        if (area is 1 or 2)
        {
            int count = area == 1 ? 4 : 8;
            for (int i = 0; i < count; i++)
                yield return (center.X + AttackNeighbors[i].X,center.Y + AttackNeighbors[i].Y);
        }
        else if (area == 10)
        {
            int direction = Array.IndexOf(AttackNeighbors,(center.X-from.X,center.Y-from.Y));
            if (direction >= 0)
            {
                var (a,b) = SweepOffsets[direction];
                yield return (center.X+a.X,center.Y+a.Y);
                yield return (center.X+b.X,center.Y+b.Y);
            }
        }
        else if (area is 4 or 5 or 6 or 12)
        {
            int dx = Math.Sign(center.X-from.X);
            int dy = Math.Sign(center.Y-from.Y);
            int length = area switch { 4 => 1, 5 => 5, 12 => 39, _ => 2 };
            for (int i = 1; i <= length; i++)
                yield return (center.X + i*dx,center.Y + i*dy);
        }
    }

    private int PhysicalAttackScore(BattleActor source,BattleActor primary)
    {
        byte terrain = Terrain(source.Position);
        int Damage(BattleActor unit) => combat.PreviewDamage(source.Data.BattleId,unit.Data.BattleId,terrain,Terrain(unit.Position));
        int score = BattleAi.PhysicalScore(source.Ai,primary.Ai,Damage(primary),
            primary.Data.PersonId == Setup.BossId || primary.Data.Slot == 35);
        int area = combat.AttackArea(source.Data.BattleId);
        if (score == 0 || area is 0 or 255) return score;

        // 0x438D96 evaluates from the unit's current cell and uses full-damage forecasts.
        var secondary = CollectPhysicalTargets(source.Data.BattleId,primary.Data.BattleId,area);
        if (secondary.Count == 0) return Math.Max(0,score-4);
        foreach (var candidate in secondary)
        {
            var target = Actor(candidate.PersonId);
            int damage = Damage(target);
            if (damage >= target.HP) score += 10;
            else if (damage * 10 >= target.MaxHP) score += 4;
        }
        return score;
    }
}
