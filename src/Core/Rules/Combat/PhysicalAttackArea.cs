using System;
using System.Collections.Generic;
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

    private IReadOnlyList<CombatTarget> CollectPhysicalTargets(int attacker,int defender,int area)
    {
        var source = Actor(attacker);
        var primary = Actor(defender);
        var result = new List<CombatTarget>();
        bool Add(Cell cell)
        {
            var unit = area == 12 ? World.OccupantAt(cell) : At(cell);
            if (unit == null || unit == primary || (unit.Data.Side >= 2) == (source.Data.Side >= 2)) return false;
            if (unit.Active) result.Add(new(unit.Data.BattleId,Terrain(cell)));
            return true;
        }

        var center = primary.Position;
        if (area is 1 or 2)
        {
            int count = area == 1 ? 4 : 8;
            for (int i = 0; i < count; i++)
                Add((center.X + AttackNeighbors[i].X,center.Y + AttackNeighbors[i].Y));
        }
        else if (area == 10)
        {
            int direction = Array.IndexOf(AttackNeighbors,(center.X-source.Position.X,center.Y-source.Position.Y));
            if (direction >= 0)
            {
                var (a,b) = SweepOffsets[direction];
                Add((center.X+a.X,center.Y+a.Y));
                Add((center.X+b.X,center.Y+b.Y));
            }
        }
        else if (area is 4 or 5 or 6 or 12)
        {
            int dx = Math.Sign(center.X-source.Position.X);
            int dy = Math.Sign(center.Y-source.Position.Y);
            int length = area switch { 4 => 1, 5 => 5, 12 => 39, _ => 2 };
            for (int i = 1; i <= length; i++)
                if (!Add((center.X + i*dx,center.Y + i*dy)) && area == 12) break;
        }
        return result;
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
