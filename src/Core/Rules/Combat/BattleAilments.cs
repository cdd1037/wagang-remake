using System;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    private static int StrategyAilment(int spell) => spell switch
    {
        31 or 32 => 8, 33 or 34 => 16, 35 or 36 => 2, 37 => 4, _ => 0
    };

    private int RolledStrategyDamage(BattleActor caster,BattleStrategy spell,BattleActor target,Cell? from = null)
    {
        if (!SpellHits(caster,spell,target,from)) return 0;
        int roll = combat.Roll(7);
        return Math.Max(1,StrategyDamage(caster,spell,target) + (roll > 2 ? roll-2 : -roll));
    }

    private StrategyImpact RollOffensiveImpact(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        // 0x42363D rolls the ailment first. Poison and paralysis then roll damage independently at 0x4236B6.
        int status = StrategyAilment(spell.Id);
        if (status != 0 && !SpellHits(caster,spell,target)) status = 0;
        int loss = 0;
        if (spell.Id is not (31 or 32 or 37))
        {
            loss = Math.Min(target.HP,RolledStrategyDamage(caster,spell,target));
            if (loss == target.HP) status = 0;
        }
        string description = status switch { 2 => "麻痹", 4 => "穷计", 8 => "混乱", 16 => "中毒", _ => "" };
        if (loss > 0) description = description.Length == 0 ? $"血量 −{loss}" : $"血量 −{loss}　{description}";
        if (description.Length == 0) description = "未命中";
        return new(target,-loss,description,AppliedStatus:status);
    }

    private int ScoreOffensiveArea(BattleActor caster,Cell from,BattleStrategy spell,BattleActor target,int score)
    {
        if (StrategyArea(caster,spell) == 0) return score;
        bool hasExtra = false;
        foreach (var unit in ExtraStrategyTargets(caster,from,spell,target))
        {
            hasExtra = true;
            if (SuitableStrategyTerrain(caster,spell,unit) && EligibleStrategyTarget(caster,spell,unit))
                score += unit == World.AiTarget(caster) ? 6 : 3;
        }
        return hasExtra ? score : Math.Max(0,score-4);
    }
}
