using Wagang.Rules;
using static BattleFixture;

internal static class AttackTechniqueChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory,7,[new(4,15),new(32,15),new(43,15),new(33,15),new(44,15),new(3,15),
            new(34,15),new(14,15),new(101,15)]);
        var foes = battle.Actors.Where(u => u.Data.Slot >= 35).Take(3).ToArray();
        var target = foes[0];
        int defender = target.Data.PersonId;
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        foreach (var unit in foes)
        {
            int id = unit.Data.PersonId;
            battle.World.SetField(id,17,0);
            battle.World.SetField(id,26,255);
            battle.World.SetField(id,7,9999);
            battle.World.SetField(id,6,1);
            battle.combat.RestoreHealth(id);
            unit.Presence = UnitPresence.OnMap;
        }
        target.Position = (6,5);
        foes[1].Position = (6,4);
        foes[2].Position = (6,6);
        battle.Map.ScriptTerrain = (_,_) => 0;

        IReadOnlyList<CombatHit> Attack(int id)
        {
            var unit = battle.Actor(id);
            unit.Presence = UnitPresence.OnMap;
            unit.Position = (5,5);
            battle.World.SetField(id,17,0);
            battle.World.SetField(id,6,500);
            battle.World.Tables.SecondStrike = false;
            battle.combat.RandomState = 1;
            var hits = battle.Strike(unit,target);
            unit.Presence = UnitPresence.Hidden;
            return hits;
        }

        battle.World.SetField(4,20,29); // 北极箭 seals a target taking either HP or MP damage.
        battle.World.SetField(4,21,1);
        battle.World.SetField(4,22,0);
        battle.World.SetField(4,5,1);
        battle.World.SetField(defender,5,9999);
        int mp = target.MP;
        target.Facing = 2;
        var glare = Attack(4)[0];
        Check(glare.Technique == AttackTechnique.Glare && glare.Damage == 0 && mp > 0 && glare.MagicLoss == mp &&
            target.MP == 0 && (glare.StatusAfter & 4) != 0 && battle.combat.Reading(4).WeaponExperience >= 2,
            "a blocked glare drains MP and qualifies for weapon effects and damage experience");
        Check(!glare.TurnsDefender && glare.Facing is { DefenderBefore:2, ReactionDirection:3 },
            "an MP-only reaction uses the attack direction without turning the target");

        battle.World.Memory.Write(0x409191,1,1);
        battle.World.SetField(defender,21,3);
        battle.World.SetField(defender,22,255);
        battle.World.SetField(defender,24,3);
        battle.World.SetField(defender,25,255);
        var roar = Attack(32)[0];
        var gear = battle.combat.Reading(defender);
        Check(roar.Technique == AttackTechnique.DragonRoar && gear.WeaponLevel+gear.ArmorLevel == 4 &&
            (gear.WeaponExperience == 0 || gear.ArmorExperience == 0),"dragon roar lowers the primary twice and unseals capped experience");
        battle.World.SetField(foes[1].Data.PersonId,26,59); // 小乖
        var blade = Attack(43);
        Check(blade[0].Technique == AttackTechnique.GhostBlade && blade[0].MovementLowered && target.Buff(5) == 0 &&
            (target.Status & 0x20) != 0 && foes[1].Buff(5) == 3 && foes[2].Buff(5) == 3,
            "ghost blade follows the previous-target pointer and respects protection");

        battle.World.Memory.Write(0x409191,0,1);
        var phoenix = Attack(33);
        Check(phoenix[0].Technique == AttackTechnique.PhoenixDance && phoenix[1].Defender == foes[1].Data.PersonId &&
            phoenix[2].Defender == foes[2].Data.PersonId,"phoenix gathers the target's neighbours");
        var sweep = Attack(44);
        Check(sweep[0].Technique == AttackTechnique.BroadSweep && sweep[1].Defender == foes[1].Data.PersonId &&
            sweep[2].Defender == foes[2].Data.PersonId,"broad sweep uses the two flanking cells in attack order");

        var unanswered = Attack(3);
        Check(unanswered[0].Technique == AttackTechnique.BloodBattle && unanswered.Count(h => !h.Secondary) == 1,
            "blood battle stops after the first unanswered attack");
        target.Status = 0;
        battle.World.SetField(3,7,9999);
        battle.combat.RestoreHealth(3);
        Check(Attack(3).Count(h => h.Attacker == defender && !h.Secondary) == 3,"blood battle repeats after each counter up to three rounds");

        var thunder = Attack(101).Where(h => !h.Secondary).ToArray();
        Check(thunder[0].Attacker == defender && thunder[^2].Attacker == 101 && thunder[^2].Technique == AttackTechnique.TwinThunder &&
            thunder[^1].Attacker == 101,"twin thunder invites a preemptive attack and then forces a double counter");
        var spear = battle.Actor(14);
        spear.Position = (5,5);
        spear.Presence = UnitPresence.OnMap;
        battle.World.SetField(14,17,0);
        battle.World.SetField(14,6,500);
        battle.World.SetField(14,5,1);
        foes[1].Position = (4,5);
        foes[1].Acted = false;
        battle.combat.RandomState = 1;
        var broken = battle.Siege(target,spear);
        Check(broken.Count >= 2 && broken[0].Technique == AttackTechnique.DrawerSpear && broken[0].Attacker == 14 &&
            broken[1].Attacker == 14 && !foes[1].Acted,"drawer spear breaks the siege and leaves the helper's action available");
        spear.Status = 8;
        battle.World.SetField(14,7,9999);
        battle.combat.RestoreHealth(14);
        var unbroken = battle.Siege(target,spear);
        Check(unbroken.Any(h => h.Attacker == foes[1].Data.PersonId) && foes[1].Acted &&
            (byte)battle.World.Memory.Read(ScriptWorld.AttackSlots) == target.Data.Slot &&
            (byte)battle.World.Memory.Read(ScriptWorld.HelperAttackSlots) == foes[1].Data.Slot,
            "a confused defender lets helpers attack while script conditions retain the siege leader");
        spear.Presence = UnitPresence.Hidden;

        foes[1].Position = (8,5); // within the seal radius, protected by 小乖
        foes[2].Position = (9,5);
        target.Status = 8;
        battle.combat.LoseHealth(defender,target.HP-1);
        battle.World.Memory.Set(10,0);
        var hammer = Attack(34);
        Check(hammer.Count == 1 && hammer[0].Defender == defender && hammer[0].RemainingHP == 0 &&
            battle.World.Memory.Variable(10) == 1 && (foes[2].Status & 0x24) == 0x24 && (foes[1].Status & 0x24) == 0,
            "three draws from one lethal target trigger one defeat and seal unprotected enemies four cells away");
        var li = battle.Actor(34);
        li.Presence = UnitPresence.OnMap;
        target.Presence = UnitPresence.Retired;
        battle.World.SetField(34,17,17);
        battle.World.SetField(34,26,77); // 强化间谍 extends the weapon range beyond the adjacent ring.
        foes[2].Status = 0;
        battle.Select(li);
        battle.PickDestination(li.Position);
        battle.PickAttack();
        battle.World.Tables.SecondStrike = true;
        var distant = battle.ResolveAttack(li,foes[2]).Single();
        Check(distant.Barrage != null && distant.Hits.Count == 0 && (foes[2].Status & 0x24) == 0x24,
            "player selection clears the previous double and a barrage without adjacent units still seals at range");
    }
}
