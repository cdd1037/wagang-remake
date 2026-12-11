using System;
using System.Collections.Generic;

namespace Wagang.Rules;

internal enum AttackTechnique { Glare, DragonRoar, GhostBlade, PhoenixDance, BroadSweep, BloodBattle, HammerBarrage, DrawerSpear, TwinThunder }

internal static class AttackTechniqueNames
{
    internal static string Name(this AttackTechnique technique) => technique switch
    {
        AttackTechnique.Glare => "怒目", AttackTechnique.DragonRoar => "龙吟", AttackTechnique.GhostBlade => "鬼门刀",
        AttackTechnique.PhoenixDance => "凤舞九天", AttackTechnique.BroadSweep => "横推八马倒", AttackTechnique.BloodBattle => "煞",
        AttackTechnique.HammerBarrage => "盖马三锤", AttackTechnique.DrawerSpear => "抽屉枪", AttackTechnique.TwinThunder => "双雷引",
        _ => throw new ArgumentOutOfRangeException(nameof(technique))
    };
}

internal sealed partial class CombatEngine
{
    private void FaceBeforePreemption(int source,int target)
    {
        if (battlefield == null) return;
        var attacker = battlefield.Actor(source);
        var defender = battlefield.Actor(target);
        attacker.Face(attacker.Position,defender.Position);
        defender.Face(defender.Position,attacker.Position);
    }

    private StrikeFacing? ApplyStrikeFacing(CombatHit hit)
    {
        if (battlefield == null) return null;
        var attacker = battlefield.Actor(hit.Attacker);
        var defender = battlefield.Actor(hit.Defender);
        int before = attacker.Facing;
        attacker.Face(attacker.Position,defender.Position);
        int reaction = BattleActor.Direction(defender.Position,attacker.Position,defender.Facing);
        var facing = new StrikeFacing(before,attacker.Facing,defender.Facing,reaction);
        // 0x404EE2 and 0x405130 only commit the direction on a guard with no HP or MP loss.
        if (hit.TurnsDefender) defender.Facing = reaction;
        return facing;
    }

    internal bool RollXuanyuanMiss(int attacker,int defender,(int X,int Y)? from = null)
    {
        if (battlefield == null) return false;
        var target = battlefield.Actor(defender);
        int stage = scriptTables.Spirit.GuanYiOffering;
        if (target.Data.PersonId != 0 || stage == 0) return false;
        var source = from ?? battlefield.Actor(attacker).Position;
        if (Math.Max(Math.Abs(source.X-target.Position.X),Math.Abs(source.Y-target.Position.Y)) > 1) return false;
        int threshold = scriptTables.Spirit.XuanyuanMissBaseChance*(stage >= 3 ? 2 : 1);
        return RollPercent() < threshold && target.Equipment(0) == 23;
    }

    private sealed class Initiative
    {
        internal int ThunderPhase;
        internal bool SpearFollowup;
    }

    private bool RollTechnique(Combatant source,Combatant defender) =>
        RollPercent() < Math.Min(100,source.Morale*50/Math.Max(1,defender.Morale));

    internal AttackTechnique? RollCommandTechnique(int person,int target)
    {
        if (scriptTables.SecondStrike) return null;
        AttackTechnique? technique = units[person].Deployment.PersonId switch
        {
            4 => AttackTechnique.Glare, 32 => AttackTechnique.DragonRoar, 43 => AttackTechnique.GhostBlade,
            33 => AttackTechnique.PhoenixDance, 44 => AttackTechnique.BroadSweep, 3 => AttackTechnique.BloodBattle,
            34 => AttackTechnique.HammerBarrage, 101 or 136 => AttackTechnique.TwinThunder,
            _ => null
        };
        return technique.HasValue && RollTechnique(units[person],units[target]) ? technique : null;
    }

    // 0x4D7808 wraps an ordinary attack command. Individual siege blows and counters bypass it.
    internal IReadOnlyList<CombatHit> CommandStrike(int person,int target,byte terrainA,byte terrainD,int dx,int dy,AttackTechnique? technique)
    {
        var source = units[person];
        var defender = units[target];
        if (!source.CanStrike || defender.Health == 0 || !CanReach(person,dx,dy)) return [];
        var hits = new List<CombatHit>();
        var initiative = new Initiative { ThunderPhase = technique == AttackTechnique.TwinThunder ? 1 : 0 };
        if (!scriptTables.SecondStrike && (technique == null || initiative.ThunderPhase == 1) &&
            CanPreempt(defender,source,-dx,-dy,initiative,out var banner))
        {
            FaceBeforePreemption(person,target);
            Exchange(defender,source,terrainD,terrainA,-dx,-dy,hits,true,banner,initiative);
            return hits;
        }
        if (technique == AttackTechnique.TwinThunder) technique = null; // its banner belongs to the counter
        for (int round=0; round<3; round++)
        {
            bool countered = Exchange(source,defender,terrainA,terrainD,dx,dy,hits,true,round == 0 ? technique : null,initiative);
            if (technique != AttackTechnique.BloodBattle || !countered || source.Health == 0 || defender.Health == 0) break;
        }
        return hits;
    }

    private bool CanPreempt(Combatant defender,Combatant source,int dx,int dy,Initiative initiative,out AttackTechnique? banner)
    {
        int id = defender.Deployment.PersonId;
        banner = id switch { 14 => AttackTechnique.DrawerSpear, 101 or 136 or 0x400 => AttackTechnique.TwinThunder, _ => null };
        if (defender.Health == 0 || (defender.Status & 8) != 0) return false;
        bool succeeds = defender.Gear.Effect(60).HasValue;
        if (!succeeds && id is 14 or 101 or 136)
        {
            succeeds = RollTechnique(defender,source);
            initiative.SpearFollowup = succeeds && id == 14;
        }
        else if (!succeeds) succeeds = initiative.ThunderPhase == 1;
        if (succeeds && defender.CanStrike && CanReach(defender.Deployment.BattleId,dx,dy)) return true;
        initiative.SpearFollowup = false;
        return false;
    }

    internal bool TryBreakSiege(int leader,int target,byte terrainA,byte terrainD,int dx,int dy,List<CombatHit> hits)
    {
        var initiative = new Initiative();
        if (!CanPreempt(units[target],units[leader],-dx,-dy,initiative,out var banner)) return false;
        FaceBeforePreemption(leader,target);
        if (banner.HasValue)
            Exchange(units[target],units[leader],terrainD,terrainA,-dx,-dy,hits,true,banner,initiative);
        return true;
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
