using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    private IEnumerable<PhaseEffect> AuraEffects(BattleActor owner)
    {
        int person = owner.Data.PersonId;
        if (person == 29) yield return PhaseEffect.HealthAura;
        if (person == 31) yield return PhaseEffect.MagicAura;
        if (person == World.Memory.Read(0x55ac44)) yield return PhaseEffect.PoisonAura;
        if (person == 42) yield return PhaseEffect.AttackAura;
        if (owner.Data.Family == 16) yield return PhaseEffect.MoraleAura;
    }

    private IEnumerable<PhaseChange> PhaseAuras(BattleActor owner)
    {
        foreach (var effect in AuraEffects(owner))
        {
            if (effect == PhaseEffect.HealthAura) yield return new(owner,PhaseEffect.YunxiuPose,0);
            bool hostile = effect == PhaseEffect.PoisonAura;
            var targets = Actors.Where(a => a.Active &&
                Math.Max(Math.Abs(a.Position.X-owner.Position.X),Math.Abs(a.Position.Y-owner.Position.Y)) == 1 &&
                ((a.Data.Side >= 2) != (owner.Data.Side >= 2)) == hostile)
                .OrderBy(a => a.Position.Y).ThenBy(a => a.Position.X);
            var impacts = new List<AuraImpact>();
            foreach (var target in targets)
            {
                int id = target.Data.BattleId, amount = 0;
                switch (effect)
                {
                    case PhaseEffect.HealthAura: amount = combat.ChangeHealth(id,owner.Level+50); break;
                    case PhaseEffect.MagicAura: amount = combat.ChangeMagic(id,owner.Level/4+1); break;
                    case PhaseEffect.PoisonAura: target.Status |= 0x10; break;
                    case PhaseEffect.AttackAura: combat.SetBuff(id,0,6); break;
                    case PhaseEffect.MoraleAura: combat.SetBuff(id,4,6); break;
                }
                impacts.Add(new(target,amount));
            }
            if (impacts.Count > 0) yield return new(impacts[0].Target,effect,0,impacts);
        }
    }
}
