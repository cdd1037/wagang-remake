using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal readonly record struct OpeningAiUnit(
    int Id, int Side, (int X, int Y) Position, int Mode, int Status, int Hp, int MaxHp, int Family);

internal readonly record struct OpeningAiChoice((int X, int Y) Destination, int? TargetId, int? StrategyId = null);
internal readonly record struct AiCast(int Target, int Strategy, int Score);

internal static class OpeningAi
{
    private const int Paralysis = 0x02;
    private const int Confusion = 0x08;
    private const int Poison = 0x10;
    private const int Fear = 0x20;
    private const int Lost = 0x40;

    public static OpeningAiUnit StartPhase(OpeningAiUnit unit, int rawMorale, Func<int> roll, bool alwaysRecover = false)
    {
        if (unit.Hp <= 0)
            return unit;

        int status = unit.Status;
        // 0x43C767 asks 0x41DEF0 for the half-strength byte (0x40710A).
        int morale = alwaysRecover ? 100 : rawMorale / 2;
        foreach (int bit in new[]{Paralysis,4,Fear,Lost})
        {
            int chance = bit is Fear or Lost ? morale - morale/10 : morale;
            if ((status & bit) != 0 && (morale == 100 && bit is Fear or Lost || roll() < chance)) status &= ~bit;
        }
        if ((status & Confusion) != 0 && (morale == 100 || roll() < Math.Max(morale - 15, 10)))
            status &= ~Confusion;
        if ((status & Poison) != 0 && roll() < morale)
            status &= ~Poison;

        int hp = unit.Hp;
        if ((status & Poison) != 0)
        {
            // 0x44DF61 and 0x4E0077 apply a nonlethal tick after recovery.
            int divisor = unit.Side == 2 && unit.Id < 210 ? 10 : 5;
            hp = Math.Max(1, hp - Math.Max(1, unit.MaxHp / divisor));
        }

        return unit with { Hp = hp, Status = status };
    }

    // Supply units in deployment slot order. The sort is stable within each native priority pass.
    public static IEnumerable<OpeningAiUnit> ActionOrder(
        IEnumerable<OpeningAiUnit> units, Func<(int X, int Y), int> terrain)
    {
        return units.Where(unit => unit.Hp > 0 && unit.Mode != 7).OrderBy(unit =>
        {
            if (IsHealingTerrain(terrain(unit.Position)))
                return 0;
            if (IsWounded(unit))
                return 1;
            if (unit.Family is 8 or 10 or 18)
                return 2;
            if (unit.Family is 4 or 5 or 15 or 23)
                return 3;
            if (unit.Family is 0 or 3 or 5 or 7 or 11 or 12 or 13 or 15 or 16 or 17 or 20 or 24)
                return 4;
            return 5;
        });
    }

    public static OpeningAiChoice Choose(
        OpeningAiUnit unit,
        IReadOnlyList<OpeningAiUnit> units,
        IReadOnlyDictionary<(int X, int Y), List<(int X, int Y)>> reachable,
        Func<OpeningAiUnit, (int X, int Y), OpeningAiUnit, bool> inRange,
        Func<OpeningAiUnit, OpeningAiUnit, int>? damage = null,
        Func<(int X, int Y), int>? terrain = null,
        IReadOnlyDictionary<(int X, int Y), List<(int X, int Y)>>? longRange = null,
        Func<(int X, int Y), int>? moveCost = null,
        Func<(int X, int Y), AiCast?>? bestCast = null)
    {
        var wait = new OpeningAiChoice(unit.Position, null);
        if (unit.Hp <= 0 || unit.Mode is not (1 or 2 or 3) || (unit.Status & (Confusion | Lost)) != 0)
            return wait;

        var hostiles = units.Where(target => target.Hp > 0 && (target.Side == 2) != (unit.Side == 2)).ToArray();
        if (hostiles.Length == 0)
            return wait;

        bool canAttack = (unit.Status & Fear) == 0;
        int PathCost(List<(int X, int Y)> path) => moveCost == null ? path.Count : path.Sum(moveCost);

        OpeningAiUnit? AttackTarget((int X, int Y) cell, out int score)
        {
            score = -1;
            OpeningAiUnit? chosen = null;
            if (!canAttack)
                return chosen;

            foreach (var target in hostiles)
            {
                if (!inRange(unit, cell, target))
                    continue;

                int value = PhysicalScore(unit, target, damage);
                if (value == 0) continue;
                if (value > 1 && (target.Status & (Fear | Confusion)) == 0
                    && inRange(target, target.Position, unit with { Position = cell }))
                    value--;
                if (value > score)
                {
                    score = value;
                    chosen = target;
                }
            }

            return chosen;
        }

        OpeningAiChoice Decide((int X,int Y) pos, out int score)
        {
            var target = AttackTarget(pos,out score);
            if (bestCast?.Invoke(pos) is { } cast && cast.Score > Math.Max(0,score))
            {
                score = cast.Score;
                return new(pos,cast.Target,cast.Strategy);
            }
            return new(pos,target?.Id);
        }

        var best = Decide(unit.Position, out int bestScore);
        if (unit.Mode == 2 || (unit.Status & Paralysis) != 0)
            return best;

        if (terrain != null && IsHealingTerrain(terrain(unit.Position)))
            bestScore = Math.Max(0,bestScore) + (IsWounded(unit) ? 58 : 8);

        foreach (var cell in reachable.Keys)
        {
            if (cell == unit.Position)
                continue;

            var action = Decide(cell,out int score);
            if (terrain != null && IsHealingTerrain(terrain(cell)))
                score = Math.Max(0,score) + (IsWounded(unit) ? 58 : 8);
            if (action.TargetId == null && !IsWounded(unit)) continue;
            if (score > bestScore)
            {
                best = action;
                bestScore = score;
            }
        }

        if (best.TargetId != null || !canAttack || unit.Mode == 3 || bestScore >= 50)
            return best;

        // Mode 1 searches beyond this turn's budget when no opponent is in reach.
        // Use the nearest attack position's path as a guide for this turn's legal move.
        if (longRange != null)
        {
            foreach (var candidate in longRange.OrderBy(pair => PathCost(pair.Value)))
            {
                if (AttackTarget(candidate.Key, out _) == null)
                    continue;
                for (int i = candidate.Value.Count - 1; i >= 0; i--)
                {
                    var step = candidate.Value[i];
                    if (reachable.ContainsKey(step))
                        return new OpeningAiChoice(step, null);
                }
                return wait;
            }
            return wait;
        }

        int Distance((int X, int Y) cell) => hostiles.Min(target =>
            Math.Abs(cell.X - target.Position.X) + Math.Abs(cell.Y - target.Position.Y));

        int closest = Distance(unit.Position);
        foreach (var cell in reachable.Keys)
        {
            int distance = Distance(cell);
            if (distance < closest)
            {
                best = new OpeningAiChoice(cell, null);
                closest = distance;
            }
        }
        return best;
    }

    private static bool IsHealingTerrain(int terrain) => terrain is >= 18 and <= 22;

    private static bool IsWounded(OpeningAiUnit unit) =>
        unit.Hp > 0 && unit.Hp <= (unit.Id < 0x400 ? unit.MaxHp * 2 / 5 : unit.MaxHp / 5);

    internal static int PhysicalScore(
        OpeningAiUnit unit, OpeningAiUnit target, Func<OpeningAiUnit, OpeningAiUnit, int>? damage)
    {
        int expected = damage?.Invoke(unit, target) ?? 0;
        int score = unit.Mode == 1 ? 10 : 2;
        if (expected >= target.Hp)
            score = 80;
        else if (expected * 10 >= target.MaxHp || IsWounded(target))
            score = 16;
        if ((target.Status & Confusion) != 0)
            score += 8;
        if (target.Id < 0x400) score += target.Id == 59 ? 8 : 4; // first enemy slot in S_00
        if (score < 75 && unit.Family is 8 or 9 or 10 or 18) return 0;
        return score;
    }
}
