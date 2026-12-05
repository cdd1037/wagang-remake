using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal sealed record BattleSpoils(int Gold,StoredItem[] Items);

internal sealed partial class BattleSession
{
    public string? ResultBonus()
    {
        var hero = Actor(Opening.LeaderId);
        var bonus = OpeningResultBonus.Roll(hero.Data.ClassId,combat.Roll,hero.HP > 0);
        if (bonus.Stat < 0) return null;
        combat.AddStat(hero.Data.BattleId,bonus.Stat,bonus.Amount);
        string[] names = ["攻击","防御","精神","反应","士气"];
        return $"{hero.Data.Name}　{names[bonus.Stat]}提升 {bonus.Amount}";
    }

    public BattleSpoils PrepareSpoils(int baseGold,(int Id,int Level)[] slots) =>
        new(baseGold + 700 + 100 * World.PartyLevel(),slots.Where(slot => (uint)slot.Id < 104)
            .Select(slot => World.RewardItem(slot.Id,slot.Level,World.Field(0,18)!.Value)).ToArray());

    // Without a sale window, continue with the same outcome as closing each offer.
    private void AwardSpoils(BattleSpoils spoils)
    {
        foreach (var _ in DistributeSpoils(spoils)) { }
    }

    public IEnumerable<StoredItem> DistributeSpoils(BattleSpoils spoils)
    {
        Gold = Math.Min(9999999, Gold + spoils.Gold);
        var lines = new List<string>{ $"酬金　{spoils.Gold}" };
        foreach (var piece in spoils.Items)
        {
            if (!World.Inventory.TryReceive(piece)) yield return piece;
            World.RecordCollection(piece.Id);
            lines.Add(ItemName(piece.Id) + "　×1");
        }
        VictoryText = string.Join("\n",lines);
    }
}
