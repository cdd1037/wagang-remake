using System;
using System.Collections.Generic;

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    internal const int BunItem = 87;

    private int EatBunAfterStrike(int person) => EatBun(Actor(person),ItemValue(BunItem));

    private int EatBun(BattleActor unit,int amount)
    {
        if (unit.Data.Side == 0 && !World.RemoveItem(BunItem)) return 0;
        return combat.ChangeHealth(unit.Data.BattleId,amount);
    }

    // Range strategies allocate shared inventory in native row/column settlement order.
    private void PlanStrategyBuns(BattleStrategy spell,StrategyPass pass)
    {
        if (spell.Id == 62) return; // 暝思 pays HP as a cost.
        int stock = World.Inventory.Stacks.GetValueOrDefault(BunItem);
        foreach (var hit in pass.SettlementOrder)
        {
            var unit = hit.Unit;
            int hp = unit.HP + hit.HealthChange;
            if (hit.HealthChange >= 0 || hp <= 0 || combat.EquipmentEffect(unit.Data.BattleId,62) == null) continue;
            if (unit.Data.Side == 0)
            {
                if (stock == 0 || hp + 100 > unit.MaxHP) continue;
                stock--;
            }
            hit.BunHealing = Math.Min(ItemValue(BunItem),unit.MaxHP-hp);
        }
    }
}

internal sealed partial class CombatEngine
{
    internal Func<int,int>? EatBunAfterStrike { private get; set; }
}
