using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal sealed partial class ScriptWorld
{
    private const int AssassinationMark = 0x569f00, AssassinationLink = 0x569f73;
    internal int AssassinationTurns(int slot) => values.GetValueOrDefault(AssassinationMark+slot);
    private int AssassinationCaster(int slot) => values.GetValueOrDefault(AssassinationLink+slot,255);
    internal bool HasPendingAssassination(int slot) => AssassinationTurns(slot) != 0 && AssassinationCaster(slot) != 255;

    internal void MarkAssassination(int targetSlot,int casterSlot)
    {
        values[AssassinationMark+targetSlot] = 2;
        values[AssassinationLink+targetSlot] = casterSlot;
    }

    internal bool AdvanceAssassination(int slot)
    {
        int turns = AssassinationTurns(slot);
        if (turns == 0) return false;
        if (turns > 1)
        {
            values[AssassinationMark+slot] = turns-1;
            return false;
        }
        values.Remove(AssassinationMark+slot);
        bool linked = AssassinationCaster(slot) != 255;
        values.Remove(AssassinationLink+slot);
        return linked;
    }

    internal void CancelAssassinations(int departingSlot)
    {
        values.Remove(AssassinationMark+departingSlot);
        values.Remove(AssassinationLink+departingSlot);
        // 0x4DBFF3 invalidates the assassin link. The other unit's visible mark counts down normally.
        for (int slot = 0; slot < 115; slot++)
            if (AssassinationCaster(slot) == departingSlot) values.Remove(AssassinationLink+slot);
    }
}

internal sealed partial class CampaignSession
{
    private IEnumerable<PhaseChange> AdvanceAssassinations(bool enemyTargets)
    {
        foreach (var actor in Actors.OrderBy(a => a.Data.Slot))
        {
            int slot = actor.Data.Slot;
            if ((slot >= 35) != enemyTargets || actor.Presence != UnitPresence.OnMap ||
                !World.AdvanceAssassination(slot)) continue;
            int before = actor.HP;
            combat.ChangeHealth(actor.Data.BattleId,1-before);
            World.Memory.Set(10,1);
            yield return new(actor,PhaseEffect.Assassination,before);
        }
    }
}
