using System;
using System.Collections.Generic;

namespace Wagang.Rules;

internal enum AttackTechnique { Glare, DragonRoar, GhostBlade, PhoenixDance, BroadSweep, BloodBattle }

internal static class AttackTechniqueNames
{
    internal static string Name(this AttackTechnique technique) => technique switch
    {
        AttackTechnique.Glare => "怒目", AttackTechnique.DragonRoar => "龙吟", AttackTechnique.GhostBlade => "鬼门刀",
        AttackTechnique.PhoenixDance => "凤舞九天", AttackTechnique.BroadSweep => "横推八马倒", AttackTechnique.BloodBattle => "煞",
        _ => throw new ArgumentOutOfRangeException(nameof(technique))
    };
}

internal sealed partial class OpeningCombat
{
    // 0x4D7808 wraps an ordinary attack command. Individual siege blows and counters bypass it.
    internal IReadOnlyList<CombatHit> CommandStrike(int person,int target,byte terrainA,byte terrainD,int dx,int dy)
    {
        var source = units[person];
        var defender = units[target];
        if (!source.CanStrike || defender.Health == 0 || !CanReach(person,dx,dy)) return [];
        AttackTechnique? technique = person switch
        {
            4 => AttackTechnique.Glare, 32 => AttackTechnique.DragonRoar, 43 => AttackTechnique.GhostBlade,
            33 => AttackTechnique.PhoenixDance, 44 => AttackTechnique.BroadSweep, 3 => AttackTechnique.BloodBattle,
            _ => null
        };
        if (technique.HasValue && (scriptTables.SecondStrike ||
            RollPercent() >= Math.Min(100,source.Morale*50/Math.Max(1,defender.Morale)))) technique = null;
        var hits = new List<CombatHit>();
        for (int round=0; round<3; round++)
        {
            bool countered = Exchange(source,defender,terrainA,terrainD,dx,dy,hits,true,round == 0 ? technique : null);
            if (technique != AttackTechnique.BloodBattle || !countered || !source.CanStrike || defender.Health == 0) break;
        }
        return hits;
    }

    // 0x4D72E0 reads the previous target pointer before the current slot is installed.
    private void ApplyTechniqueEffect(AttackTechnique? technique,List<CombatHit> hits,int first,int index)
    {
        if (technique is not (AttackTechnique.DragonRoar or AttackTechnique.GhostBlade)) return;
        int previous = Math.Max(first,index-1);
        var hit = hits[previous];
        var target = units[hit.Defender];
        if (target.Gear.Effect(57).HasValue) return;
        if (technique == AttackTechnique.DragonRoar)
        {
            target.Gear.LowerLevel(RollPercent() < 50 ? 0 : 1);
        }
        else
        {
            if (target.Buffs[5] != 0) hits[previous] = hit with { MovementLowered = true };
            target.Buffs[5] = 0;
            target.Status |= 0x20;
        }
    }
}
