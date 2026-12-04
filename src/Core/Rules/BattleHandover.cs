using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal sealed partial class BattleSession
{
    public static bool UsesHandoverBag(BattleActor actor) => actor.Data.PersonId == 11;

    public bool CanHandover(BattleActor actor) => actor.Available && (UsesHandoverBag(actor)
        ? rewards.Any(p => p.Key is >= 53 and <= 86 && p.Value > 0)
        : actor.Equipment(2) >= 0);

    public IEnumerable<int> HandoverItems(BattleActor actor)
    {
        if (UsesHandoverBag(actor))
            return rewards.Where(p => p.Value > 0 && (p.Key is 47 or >= 53 and <= 86)).Select(p => p.Key).Order();
        int equipped = actor.Equipment(2);
        return equipped >= 0 ? [equipped] : [];
    }

    private string? TryHandover(BattleActor giver,BattleActor recipient,int item)
    {
        if (!CanHandover(giver) || !HandoverItems(giver).Contains(item)) return "没有可交出的辅助装备。";
        if (UsesHandoverBag(recipient))
        {
            // 0x4D2A39 ignores the failed insertion on a full 200-slot equipment bag.
            if (rewards.Where(p => p.Key is >= 0 and < 87).Sum(p => (long)p.Value) >= 200)
                return "仓库已满。";
            rewards[item] = rewards.GetValueOrDefault(item)+1;
        }
        else
        {
            if (recipient.Equipment(2) >= 0) return "该武将辅助装备不为空";
            if (!World.CanEquip(recipient.Data.PersonId,recipient.Data.ClassId,item,2)) return "该武将不能装备该辅助";
            World.SetField(recipient.Data.PersonId,26,item);
        }
        if (UsesHandoverBag(giver))
        {
            if (--rewards[item] == 0) rewards.Remove(item);
        }
        else World.SetField(giver.Data.PersonId,26,255);
        return null;
    }
}
