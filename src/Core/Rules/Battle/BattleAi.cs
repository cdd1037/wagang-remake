using System;
using System.Collections.Generic;
using System.Linq;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal readonly record struct AiUnit(
    int Id, int Side, (int X, int Y) Position, int Mode, int Status, int Hp, int MaxHp, int Family, int ClassId,int PersonId = -1)
{
    public int CharacterId => PersonId < 0 ? Id : PersonId;
}

internal readonly record struct AiDecision((int X, int Y) Destination, int? TargetId, int? StrategyId = null);
internal readonly record struct AiCast(int Target, int Strategy, int Score);

internal static class BattleAi
{
    private const int Paralysis = 0x02;
    private const int Confusion = 0x08;
    private const int Poison = 0x10;
    private const int Fear = 0x20;
    private const int Lost = 0x40;

    public static int RecoverStatus(AiUnit unit, int rawMorale, Func<int> roll, bool alwaysRecover = false)
    {
        int status = unit.Status;
        foreach (int bit in RecoveringAilments(unit,rawMorale,roll,alwaysRecover)) status &= ~bit;
        return status;
    }

    internal static IEnumerable<int> RecoveringAilments(AiUnit unit,int rawMorale,Func<int> roll,bool alwaysRecover)
    {
        if (unit.Hp <= 0) yield break;
        // 0x43C767 asks 0x41DEF0 for the half-strength byte (0x40710A).
        int morale = alwaysRecover ? 100 : rawMorale / 2;
        foreach (int bit in new[]{Paralysis,4,Fear,Lost})
        {
            int chance = bit is Fear or Lost ? morale - morale/10 : morale;
            if ((unit.Status & bit) != 0 && (morale == 100 && bit is Fear or Lost || roll() < chance)) yield return bit;
        }
        if ((unit.Status & Confusion) != 0 && (morale == 100 || roll() < Math.Max(morale - 15, 10)))
            yield return Confusion;
        if ((unit.Status & Poison) != 0 && roll() < morale) yield return Poison;
    }

    // Supply units in deployment slot order. The sort is stable within each native priority pass.
    public static IEnumerable<AiUnit> ActionOrder(
        IEnumerable<AiUnit> units, Func<(int X, int Y), int> terrain)
    {
        return units.OrderBy(unit =>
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

    public static AiDecision Choose(
        AiUnit unit,
        IReadOnlyList<AiUnit> hostiles,
        IEnumerable<Cell> reachable,
        Func<AiUnit, (int X, int Y), AiUnit, bool> inRange,
        Func<AiUnit,int> physicalScore,int attackRange,
        Func<Cell,int> terrain, Func<Cell,AiCast?> bestCast, IReadOnlyDictionary<Cell,int> bonuses,
        int terrainBonus, Cell? forbidden)
    {
        AiUnit? AttackTarget((int X, int Y) cell, out int score)
        {
            score = -1;
            AiUnit? chosen = null;
            if (unit.Mode == 4 || (unit.Status & Fear) != 0)
                return chosen;

            foreach (var target in hostiles)
            {
                if (!inRange(unit, cell, target))
                    continue;

                int value = physicalScore(target);
                if (value == 0) continue;
                if (value > 1 && (target.Status & Fear) == 0
                    && inRange(target, target.Position, unit with { Position = cell }))
                    value--;
                if (value > score || (value == score && chosen is {} current &&
                    CombatEngine.PrecedesInRange(attackRange,cell,target.Position,current.Position)))
                {
                    score = value;
                    chosen = target;
                }
            }

            return chosen;
        }

        AiDecision Decide((int X,int Y) pos, out int score)
        {
            var target = AttackTarget(pos,out int physical);
            score = Math.Max(0,physical);
            var decision = new AiDecision(pos,target?.Id);
            if (unit.Mode != 4 && bestCast(pos) is { } cast && cast.Score > score)
            {
                score = cast.Score;
                decision = new(pos,cast.Target,cast.Strategy);
            }
            bool healing = IsHealingTerrain(terrain(pos));
            int approach = bonuses.GetValueOrDefault(pos);
            int priority = healing && IsWounded(unit) && unit.Mode is not (2 or 4) ? 50 : approach;
            score = Math.Min(255,score + priority + (healing ? 8 : terrainBonus) + (pos == unit.Position && physical <= 0 ? 1 : 0));
            if (pos == forbidden) { score = 0; return new(pos,null); }
            return decision;
        }

        var best = Decide(unit.Position, out int bestScore);
        if (unit.Mode == 2 || (unit.Status & Paralysis) != 0)
            return best;

        foreach (var cell in reachable)
        {
            if (cell == unit.Position)
                continue;

            var action = Decide(cell,out int score);
            if (score > bestScore)
            {
                best = action;
                bestScore = score;
            }
        }

        return best;
    }

    private static bool IsHealingTerrain(int terrain) => terrain is >= 18 and <= 22;

    internal static bool IsWounded(AiUnit unit) => unit.Hp > 0 && (unit.CharacterId < 0x400
        ? unit.Hp <= unit.MaxHp*2/5 : unit.ClassId != 0x31 && unit.Family != 0x32 && unit.Hp <= unit.MaxHp/5);

    internal static int PhysicalScore(
        AiUnit unit, AiUnit target, int expected,bool commander)
    {
        int score = unit.Mode == 1 ? 10 : 2;
        if (expected >= target.Hp)
            score = 80;
        else if (expected * 10 >= target.MaxHp || target.Hp * 100 / target.MaxHp <= 40)
            score = 16;
        if ((target.Status & Confusion) != 0)
            score += 8;
        if (target.CharacterId < 0x400) score += commander ? 8 : 4;
        if (score < 75 && unit.Family is 8 or 9 or 10 or 18) return 0;
        return score;
    }
}
