using System.Collections.Generic;
using System.IO;
using Wagang.Original;

namespace Wagang.Rules;

internal readonly record struct MovementProfile(int Family,bool IgnoreControl,bool UniformCost,bool EasierTerrain,bool WaterMovement);

internal sealed class MovementRange
{
    private const int FamilyEntry = 4;
    private const int FamilyCount = 27;
    private const int TerrainCount = 30;
    private const int CostOffset = 30;
    private const int FamilyRecordSize = 60;
    private const byte Impassable = 0xff;

    private static readonly (int X, int Y)[] Directions = [(0, -1), (1, 0), (0, 1), (-1, 0)];
    private readonly byte[] families;

    private MovementRange(byte[] families)
    {
        this.families = families;
    }

    public static MovementRange Load(string directory)
    {
        const int tableSize = FamilyCount * FamilyRecordSize;
        byte[] families = StoredArchive.ReadEntry(Path.Combine(directory, "data.wa"), FamilyEntry, tableSize);
        if (families.Length != tableSize)
            throw new InvalidDataException("data.wa 兵种系地形表不完整。");

        return new MovementRange(families);
    }

    public Dictionary<(int X, int Y), List<(int X, int Y)>> Find(
        BattleMap map,
        (int X, int Y) origin,
        MovementProfile mover,
        int budget,
        IReadOnlySet<(int X, int Y)> allies,
        IReadOnlySet<(int X, int Y)> enemies)
    {
        bool InBounds((int X, int Y) cell) =>
            (uint)cell.X < (uint)map.Columns && (uint)cell.Y < (uint)map.Rows;

        var destinations = new Dictionary<(int X, int Y), List<(int X, int Y)>>();
        if (!InBounds(origin))
            return destinations;

        destinations.Add(origin, []);
        if (budget <= 0 || TerrainCost(map, origin, mover) == Impassable)
            return destinations;

        var controlled = new HashSet<(int X, int Y)>();
        if (!mover.IgnoreControl)
        {
            foreach (var enemy in enemies)
            {
                if (!InBounds(enemy)) continue;
                foreach (var direction in Directions)
                    controlled.Add((enemy.X+direction.X,enemy.Y+direction.Y));
            }
        }

        // The original flood expands equal-cost cells row by row, then tries up, right, down, left.
        var frontier = new PriorityQueue<(int X, int Y), (int Cost, int Y, int X)>();
        var costs = new Dictionary<(int X, int Y), int> { [origin] = 0 };
        frontier.Enqueue(origin, (0, origin.Y, origin.X));

        while (frontier.TryDequeue(out var cell, out var priority))
        {
            if (cell != origin && controlled.Contains(cell))
                continue;

            foreach (var direction in Directions)
            {
                (int X, int Y) next = (cell.X + direction.X, cell.Y + direction.Y);
                if (!InBounds(next) || costs.ContainsKey(next) || enemies.Contains(next))
                    continue;

                byte cost = TerrainCost(map, next, mover);
                if (cost == Impassable || cost > budget - priority.Cost)
                    continue;

                // Entry cost depends only on the destination, so the first discovery is cheapest.
                int totalCost = priority.Cost + cost;
                costs.Add(next, totalCost);
                frontier.Enqueue(next, (totalCost, next.Y, next.X));
            }
        }

        foreach (var destination in costs.Keys)
        {
            if (destination == origin || allies.Contains(destination))
                continue;

            // The original walk traces the cost field from the destination, using the same direction order.
            var path = new List<(int X, int Y)>();
            var step = destination;
            while (step != origin)
            {
                path.Add(step);
                int previousCost = costs[step] - TerrainCost(map, step, mover);
                foreach (var direction in Directions)
                {
                    var previous = (step.X + direction.X, step.Y + direction.Y);
                    if (costs.TryGetValue(previous, out int cost) && cost == previousCost
                        && (previous == origin || !controlled.Contains(previous)))
                    {
                        step = previous;
                        break;
                    }
                }
            }

            path.Reverse();
            destinations.Add(destination, path);
        }

        return destinations;
    }

    internal byte TerrainCost(BattleMap map, (int X, int Y) cell, MovementProfile mover)
    {
        byte terrain = map.TerrainAt(cell.X, cell.Y);
        if (terrain >= TerrainCount || (uint)mover.Family >= FamilyCount)
            return Impassable;

        byte cost = families[mover.Family * FamilyRecordSize + CostOffset + terrain];
        if (cost is 0 or Impassable) return Impassable;
        if (mover.UniformCost || (mover.WaterMovement && terrain is 9 or 10 or 13)) return 1;
        return mover.EasierTerrain && cost > 1 ? (byte)(cost-1) : cost;
    }
}
