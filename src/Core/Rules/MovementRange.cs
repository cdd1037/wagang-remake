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

            destinations.Add(destination,Trace(map,origin,destination,mover,costs,controlled));
        }

        return destinations;
    }

    private List<Cell> Trace(BattleMap map,Cell origin,Cell destination,MovementProfile mover,
        Dictionary<Cell,int> costs,IReadOnlySet<Cell>? controlled)
    {
        var path = new List<Cell>();
        var step = destination;
        while (step != origin)
        {
            path.Add(step);
            int previousCost = costs[step]-TerrainCost(map,step,mover);
            foreach (var d in Directions)
            {
                Cell previous = (step.X+d.X,step.Y+d.Y);
                if (costs.TryGetValue(previous,out int cost) && cost == previousCost &&
                    (previous == origin || controlled?.Contains(previous) != true))
                {
                    step = previous;
                    break;
                }
            }
        }
        path.Reverse();
        return path;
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
        IReadOnlySet<Cell>? enemies,IReadOnlySet<Cell>? controlled,System.Func<Cell,bool>? stop = null)
    {
        var costs = new Dictionary<Cell,int> { [origin] = 0 };
        if (TerrainCost(map,origin,mover) == Impassable) return costs;
        var frontier = new PriorityQueue<Cell,(int Cost,int Y,int X)>();
        frontier.Enqueue(origin,(0,origin.Y,origin.X));
        while (frontier.TryDequeue(out var cell,out var priority))
        {
            if (cell != origin && controlled?.Contains(cell) == true) continue;
            foreach (var d in Directions)
            {
                Cell next = (cell.X+d.X,cell.Y+d.Y);
                if (!InBounds(map,next) || costs.ContainsKey(next) || enemies?.Contains(next) == true) continue;
                byte cost = TerrainCost(map,next,mover);
                if (cost == Impassable || cost > budget-priority.Cost) continue;
                // Discovery order breaks ties when scoring AI destinations.
                int total = priority.Cost+cost;
                costs.Add(next,total);
                if (stop?.Invoke(next) == true) return costs;
                frontier.Enqueue(next,(total,next.Y,next.X));
            }
        }
        return costs;
    }

    // Mode 8 checks newly reached cells, including occupied friendly squares, but skips the origin.
    internal int? FirstAttackable(BattleMap map,Cell start,MovementProfile mover,int budget,
        IReadOnlySet<Cell> enemies,IReadOnlyDictionary<Cell,int> targets)
    {
        int? first = null;
        if (targets.Count > 0)
            Flood(map,start,mover,budget,enemies,ControlZones(map,mover,enemies),cell =>
            {
                if (!targets.TryGetValue(cell,out int person)) return false;
                first = person;
                return true;
            });
        return first;
    }

    internal List<Cell> ScriptedPath(BattleMap map,Cell start,Cell goal,MovementProfile mover,IReadOnlySet<Cell> enemies)
    {
        if (!InBounds(map,goal) || goal == start) return [];
        var zones = ControlZones(map,mover,enemies);
        var costs = Flood(map,start,mover,255,enemies,zones,c => c == goal);
        if (costs.ContainsKey(goal)) return Trace(map,start,goal,mover,costs,zones);
        costs = Flood(map,start,mover,255,null,null,c => c == goal);
        return costs.ContainsKey(goal) ? Trace(map,start,goal,mover,costs,null) : [];
    }

    // 0x438308 floods from the leader; 0x437E2E descends that field from the acting unit.
    internal Cell? Approach(BattleMap map,Cell start,Cell goal,MovementProfile mover,int budget,IReadOnlySet<Cell> enemies)
    {
        if (start == goal || !InBounds(map,goal) || TerrainCost(map,goal,mover) == Impassable) return null;
        var zones = ControlZones(map,mover,enemies);
        var costs = Flood(map,goal,mover,255,enemies,zones,c => c == start);
        if (!costs.ContainsKey(start) && zones.Count != 0) costs = Flood(map,goal,mover,255,enemies,null,c => c == start);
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
