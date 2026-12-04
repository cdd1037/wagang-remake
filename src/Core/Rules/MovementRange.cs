using System.Collections.Generic;
using System.IO;
using Wagang.Original;
using Cell = (int X,int Y);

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
        var destinations = new Dictionary<(int X, int Y), List<(int X, int Y)>>();
        if (!InBounds(map,origin))
            return destinations;

        destinations.Add(origin, []);
        if (budget <= 0 || TerrainCost(map, origin, mover) == Impassable)
            return destinations;

        var controlled = ControlZones(map,mover,enemies);
        var costs = Flood(map,origin,mover,budget,enemies,controlled);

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

    private static bool InBounds(BattleMap map,Cell cell) =>
        (uint)cell.X < (uint)map.Columns && (uint)cell.Y < (uint)map.Rows;

    private static HashSet<Cell> ControlZones(BattleMap map,MovementProfile mover,IReadOnlySet<Cell> enemies)
    {
        var zones = new HashSet<Cell>();
        if (mover.IgnoreControl) return zones;
        foreach (var enemy in enemies)
            if (InBounds(map,enemy))
                foreach (var d in Directions) zones.Add((enemy.X+d.X,enemy.Y+d.Y));
        return zones;
    }

    private Dictionary<Cell,int> Flood(BattleMap map,Cell origin,MovementProfile mover,int budget,
        IReadOnlySet<Cell> enemies,IReadOnlySet<Cell>? controlled,Cell? until = null)
    {
        var costs = new Dictionary<Cell,int> { [origin] = 0 };
        var frontier = new PriorityQueue<Cell,(int Cost,int Y,int X)>();
        frontier.Enqueue(origin,(0,origin.Y,origin.X));
        while (frontier.TryDequeue(out var cell,out var priority))
        {
            if (cell != origin && controlled?.Contains(cell) == true) continue;
            foreach (var d in Directions)
            {
                Cell next = (cell.X+d.X,cell.Y+d.Y);
                if (!InBounds(map,next) || costs.ContainsKey(next) || enemies.Contains(next)) continue;
                byte cost = TerrainCost(map,next,mover);
                if (cost == Impassable || cost > budget-priority.Cost) continue;
                // Discovery order breaks ties when scoring AI destinations.
                int total = priority.Cost+cost;
                costs.Add(next,total);
                if (next == until) return costs;
                frontier.Enqueue(next,(total,next.Y,next.X));
            }
        }
        return costs;
    }

    // 0x438308 floods from the leader; 0x437E2E descends that field from the acting unit.
    internal Cell? Approach(BattleMap map,Cell start,Cell goal,MovementProfile mover,int budget,IReadOnlySet<Cell> enemies)
    {
        if (start == goal || !InBounds(map,goal) || TerrainCost(map,goal,mover) == Impassable) return null;
        var zones = ControlZones(map,mover,enemies);
        var costs = Flood(map,goal,mover,255,enemies,zones,start);
        if (!costs.ContainsKey(start) && zones.Count != 0) costs = Flood(map,goal,mover,255,enemies,null,start);
        if (!costs.ContainsKey(start)) return null;
        Cell cell = start;
        while (cell != goal)
        {
            int lowest = costs[cell];
            Cell next = cell;
            foreach (var d in Directions)
            {
                Cell neighbor = (cell.X+d.X,cell.Y+d.Y);
                if (neighbor != goal && zones.Contains(neighbor)) continue;
                if (costs.TryGetValue(neighbor,out int cost) && cost < lowest && TerrainCost(map,neighbor,mover) <= budget)
                {
                    lowest = cost;
                    next = neighbor;
                }
            }
            if (next == cell) break;
            budget -= TerrainCost(map,next,mover);
            cell = next;
        }
        return cell;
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
