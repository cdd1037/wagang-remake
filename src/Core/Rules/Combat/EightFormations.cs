using System;

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    // 0x423EDC records the result for each target before playing or applying any of them.
    private StrategyImpact RollEightFormations(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        int outcome = combat.Roll(8);
        StrategyImpact impact;
        switch (outcome)
        {
            case 0:
            case 4:
                var damageSpell = outcome == 4 ? strategies[33] : spell;
                int loss = Math.Min(target.HP,RolledStrategyDamage(caster,damageSpell,target));
                bool poison = outcome == 4 && loss < target.HP;
                string text = loss > 0 ? $"血量 −{loss}" : poison ? "中毒" : "未命中";
                if (loss > 0 && poison) text += "　中毒";
                impact = new(target,-loss,text,AppliedStatus:poison ? 16 : 0);
                break;
            case 1: impact = new(target,0,"混乱",AppliedStatus:8); break;
            case 2: impact = new(target,0,"麻痹",AppliedStatus:2); break;
            case 3: impact = new(target,0,"穷计",AppliedStatus:4); break;
            case 5:
                int mask = (1 << OffensiveStat(target)) | (1 << 1) | (1 << 3) | (1 << 4);
                impact = new(target,0,"能力下降",LoweredStats:mask);
                break;
            case 6: impact = StatImpact(63,target); break;
            default:
                int gain = target.MaxHP-target.HP;
                impact = new(target,gain,$"血量 +{gain}");
                break;
        }
        return impact with { FormationOutcome = outcome };
    }
}
