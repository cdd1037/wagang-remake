using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    public static bool UsesHandoverBag(BattleActor actor) => actor.Data.PersonId == 11;

    public bool CanHandover(BattleActor actor) => actor.Available && (UsesHandoverBag(actor)
        ? World.Inventory.Equipment.Any(piece => piece.Id is >= 53 and <= 86)
        : actor.Equipment(2) >= 0);

    public IEnumerable<int> HandoverItems(BattleActor actor)
    {
        if (UsesHandoverBag(actor))
            return World.Inventory.Equipment.Select(piece => piece.Id).Where(id => id is 47 or >= 53 and <= 86).Distinct().Order();
        int equipped = actor.Equipment(2);
        return equipped >= 0 ? [equipped] : [];
    }

    private string? TryHandover(BattleActor giver,BattleActor recipient,int item)
    {
        if (!CanHandover(giver) || !HandoverItems(giver).Contains(item)) return "没有可交出的辅助装备。";
        if (UsesHandoverBag(recipient))
        {
            // 0x4D2A39 ignores the failed insertion on a full 200-slot equipment bag.
            if (World.Inventory.Equipment.Count() >= PartyInventory.Capacity)
                return "仓库已满。";
            World.Inventory.Receive(new(item,255,255));
        }
        else
        {
            if (recipient.Equipment(2) >= 0) return "该武将辅助装备不为空";
            if (!World.CanEquip(recipient.Data.PersonId,recipient.Data.ClassId,item,2)) return "该武将不能装备该辅助";
            World.SetField(recipient.Data.PersonId,26,item);
        }
        if (UsesHandoverBag(giver))
            World.Inventory.RemoveFirst(item);
        else World.SetField(giver.Data.PersonId,26,255);
        return null;
    }
}
