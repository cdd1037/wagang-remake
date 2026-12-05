using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal enum PhaseEffect { YunxiuPose, HealthAura, MagicAura, PoisonAura, AttackAura, MoraleAura,
    Mingjing, StatusRecovery, Poison, Regeneration, BuffExpired, Assassination }
internal readonly record struct AuraImpact(BattleActor Target,int Amount);
internal readonly record struct PhaseChange(BattleActor Actor, PhaseEffect Effect, int Value,
    IReadOnlyList<AuraImpact>? AuraImpacts = null, GrowthChange? Regeneration = null);

internal sealed partial class BattleSession
{
    internal bool StartsActionPhase => !Stopped && !TimedOut && Phase != OpeningPhase.Friend;

    public void AdvancePhase(bool deferActionReset = false)
    {
        if (Stopped || Selected != null) return;
        Phase = Phase switch { OpeningPhase.Player => OpeningPhase.Friend, OpeningPhase.Friend => OpeningPhase.Enemy, _ => OpeningPhase.Player };
        if (Phase == OpeningPhase.Player)
        {
            Turn++;
            if (Turn <= TurnLimit) UpdateWeather();
        }
        if (StartsActionPhase && !deferActionReset) World.ResetPhaseActionFlags();
    }

    private bool UsedReactivation(BattleActor caster) => variables.GetValueOrDefault(ScriptWorld.ReactivationUsed+caster.Data.Slot) != 0;

    private void ResetActionFlags(BattleActor unit)
    {
        int flags = LiveField(unit,31).GetValueOrDefault();
        if ((flags & 6) != 0) WriteLiveField(unit,31,flags & ~6);
    }

    public IEnumerable<PhaseChange> StartPhaseEffects()
    {
        if (Stopped || Phase == OpeningPhase.Friend) yield break;
        int firstSlot = Phase == OpeningPhase.Player ? 0 : 35;
        int pastLastSlot = Phase == OpeningPhase.Player ? 35 : 115;
        var ownSide = Actors.Where(a => a.Active && Map.Contains(a.Position) && a.Data.Slot >= firstSlot && a.Data.Slot < pastLastSlot)
            .OrderBy(a => a.Data.Slot).ToArray();
        foreach (var actor in ownSide)
        {
            // 0x401118 runs per deployment slot, before that slot's own recovery and buff decay.
            variables[ScriptWorld.CombatPerson] = actor.Data.PersonId;
            foreach (var change in PhaseAuras(actor)) yield return change;
            World.Memory.Set(3968,World.Memory.Variable(3969));
            // 0x43C80A checks Wei Zheng against the deployment slot groups, including allied guests.
            if (actor.Status != 0 && AdjacentAlly(23,actor,actor.Position))
            {
                yield return new(actor,PhaseEffect.Mingjing,actor.Status & 0xfe);
                actor.Status &= 1;
            }
            else
            {
                foreach (int bit in OpeningAi.RecoveringAilments(actor.Ai,combat.RawMorale(actor.Data.BattleId),
                    combat.RollPercent,combat.EquipmentEffect(actor.Data.BattleId,20).HasValue))
                {
                    yield return new(actor,PhaseEffect.StatusRecovery,bit);
                    actor.Status &= ~bit;
                }
            }
            foreach (int stat in combat.DecayBuffs(actor.Data.BattleId))
                yield return new(actor,PhaseEffect.BuffExpired,stat);
        }
        if (Phase == OpeningPhase.Player) World.Tables.ClearGrudge(35,115);
        else World.Tables.ClearGrudge(0,35);
        for (int slot = firstSlot; slot < pastLastSlot; slot++) variables.Remove(ScriptWorld.ReactivationUsed+slot);
        foreach (var change in AdvanceAssassinations(enemyTargets:Phase == OpeningPhase.Player))
            yield return change;
        // Later slots may heal or poison an earlier unit. Read HP and status at the poison pass.
        foreach (var actor in ownSide.Where(a => (a.Status & 0x10) != 0 && a.HP > 1))
        {
            int before = actor.HP;
            int divisor = actor.Data.Slot >= 35 && actor.Data.PersonId < 210 ? 10 : 5;
            int damage = Math.Min(before-1,Math.Max(1,actor.MaxHP/divisor));
            combat.ChangeHealth(actor.Data.BattleId,-damage);
            yield return new(actor,PhaseEffect.Poison,before);
        }
        foreach (var actor in ownSide)
        {
            var before = actor.Reading;
            if (actor.Data.Side == 0) World.Memory.Set(3969,0);
            var gear = combat.Regenerate(actor,Terrain(actor.Position));
            var after = actor.Reading;
            if (before != after) yield return new(actor,PhaseEffect.Regeneration,0,
                Regeneration:new(actor.Data.BattleId,before,after,gear.Weapon,gear.Armor));
        }
    }
}
