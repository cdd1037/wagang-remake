using System.Collections.Generic;

namespace Wagang.Rules;

internal sealed partial class OpeningCombat
{
    // 0x405889 resolves ordinary ailments after rolling damage for the whole swing.
    private void ApplyStrikeStatuses(Combatant attacker,List<CombatHit> hits,int first,AttackTechnique? technique)
    {
        bool nightmare = false;
        for (int i = first; i < hits.Count; i++)
        {
            ApplyTechniqueEffect(technique,hits,first,i);
            var hit = hits[i];
            var target = units[hit.Defender];
            if ((hit.Damage > 0 || hit.MagicLoss > 0) && !target.Gear.Effect(57).HasValue)
            {
                target.Status |= RollStrikeAilments(attacker);
                nightmare |= attacker.Deployment.PersonId == 67;
            }
            // 0x4D568D also runs on a miss and against 小乖.
            if (attacker.Deployment.PersonId == 204 && (byte)mapId <= 34)
                target.Status |= 0x10;
        }

        // 梦魇 walks the target list from the beginning, stopping at the first higher level.
        for (int i = first; i < hits.Count; i++)
        {
            var target = units[hits[i].Defender];
            nightmare &= target.Level <= attacker.Level;
            if (nightmare) target.Status |= 0x40;
            hits[i] = hits[i] with { StatusAfter = target.Status };
        }
    }

    private int RollStrikeAilments(Combatant attacker)
    {
        int status = 0;
        var gear = attacker.Gear;
        int cls = attacker.Deployment.ClassId;
        if (gear.Effect(35).HasValue && RollPercent() < 60) status |= 8;
        if (cls == 50 && RollPercent() < 60) status |= 8;
        if (gear.Effect(36).HasValue) status |= 0x10;
        if (cls == 45 && RollPercent() < 60) status |= 2;
        if (gear.Effect(37).HasValue)
        {
            // 0x4D0C6E takes the low byte of each chance and rolls even for existing ailments.
            int level = gear.Level(0);
            if (RollPercent() < (byte)(5 * level + 15)) status |= 2;
            if (RollPercent() < (byte)(4 * level + 4)) status |= 4;
            if (RollPercent() < (byte)(level + 1)) status |= 8;
            if (RollPercent() < (byte)(level + 6)) status |= 0x10;
            if (RollPercent() < (byte)(2 * level + 2)) status |= 0x20;
            if (RollPercent() < (byte)(3 * level + 3)) status |= 0x40;
        }
        if (cls == 38 && RollPercent() < 60) status |= 0x40;
        if (gear.Effect(34).HasValue && RollPercent() < 60) status |= 2;
        if (gear.Effect(38).HasValue) status |= 4;
        return status;
    }
}
