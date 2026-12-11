using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    internal BattleActor? ScriptUnit(int mode,int person,int slot) => mode switch
    {
        0 or 65535 => ScriptActor(person), 1 when (uint)slot < 15 => Actors.FirstOrDefault(u => u.Data.Slot == slot),
        _ => null
    };

    internal IEnumerable<BattleActor> ScriptTargets(int mode,int person,int slot,int x1,int y1,int x2,int y2,int side)
    {
        if (mode is 0 or 1 or 65535)
        {
            if (ScriptUnit(mode,person,slot) is {} u && u.Presence == UnitPresence.OnMap) yield return u;
            yield break;
        }
        foreach (var u in Actors.Where(u => u.Presence == UnitPresence.OnMap && BattleEventContext.SideMatches(u.Data.Side,side) &&
            u.Position.X >= x1 && u.Position.X <= x2 && u.Position.Y >= y1 && u.Position.Y <= y2)
            .OrderBy(u => u.Position.Y).ThenBy(u => u.Position.X)) yield return u;
    }

    internal void SetNextScript(int value)
    {
        variables[ScriptWorld.ScenarioCounter] = (byte)value;
        Story.NextFile = (byte)value+1;
    }

    internal void SetScriptGold(int value) => Gold = Math.Clamp(value,0,9999999);

    private void RememberAttack(IReadOnlyList<CombatHit> hits,bool siegeHelper = false)
    {
        foreach (var hit in hits)
            if (!hit.Secondary && Actor(hit.Attacker).Data.Slot < 35)
                variables[ScriptWorld.CombatPerson] = Actor(hit.Attacker).Data.PersonId;
        for (int i = hits.Count-1; i >= 0; i--)
        {
            if (hits[i].Secondary) continue;
            RememberAttackPair(Actor(hits[i].Attacker),Actor(hits[i].Defender),siegeHelper);
            return;
        }
    }

    private void RememberAttackPair(BattleActor attacker,BattleActor defender,bool siegeHelper = false)
    {
        if (attacker.Data.Slot < 35) variables[ScriptWorld.CombatPerson] = attacker.Data.PersonId;
        int address = siegeHelper ? ScriptWorld.HelperAttackSlots : ScriptWorld.AttackSlots;
        variables[address] = attacker.Data.Slot;
        variables[address+1] = defender.Data.Slot;
    }

    internal void RunSpecial(int id)
    {
        if (id is 0 or 4) World.Memory.Set(4088,combat.Roll(World.Memory.Variable(4088)));
        else if (id == 5) World.WriteSystemRecord(Story);
    }

    internal void SetRetreatLine(BattleActor unit,bool enabled) =>
        variables[0x4b2c50+unit.Data.Slot*36+0x20] = enabled ? 1 : 0;
    internal bool HasRetreatLine(BattleActor unit) => unit.Data.Side == 0 && unit.Data.PersonId < 49 &&
        variables.GetValueOrDefault(0x4b2c50+unit.Data.Slot*36+0x20,1) != 0;

    internal bool ScriptChance(int percent) => combat.RollPercent() < percent;
    internal BattleActor? RewardRecipient(int selector) => selector switch
    {
        >= 0 and < 0x200 => AtPerson(selector),
        >= 0x400 and <= 0x402 => AtPerson(variables.GetValueOrDefault(ScriptWorld.ActingPerson,-1)),
        0x403 => AtPerson(variables.GetValueOrDefault(ScriptWorld.CombatPerson,-1)),
        _ => null
    };
    internal int? LiveField(BattleActor a,int f) => f switch
    {
        1 => a.Portrait, 17 => a.Data.ClassId, 28 => a.Data.Slot, 29 => a.Position.X, 30 => a.Position.Y,
        31 => (variables.GetValueOrDefault(0x4b2c50+a.Data.Slot*36+13) & ~2) | (a.Acted ? 2 : 0),
        32 => a.AiMode, 33 => a.HP, 34 => a.MP, >= 35 and <= 40 => a.Buff(f-35), 41 => a.Status,
        _ => combat.ScriptField(a.Data.BattleId,f)
    };

    internal bool WriteLiveField(BattleActor a,int f,int v)
    {
        switch (f)
        {
            case 1: a.Portrait = v; break;
            case 28 when a.Data.Slot == v: break;
            case 28: throw new InvalidDataException("剧本试图更换已部署单位的槽位。");
            case 29: a.Position = (v,a.Position.Y); break;
            case 30: a.Position = (a.Position.X,v); break;
            case 31: variables[0x4b2c50+a.Data.Slot*36+13] = v; a.Acted = (v & 2) != 0; break;
            case 32: a.AiMode = v; break;
            case 33: combat.ChangeHealth(a.Data.BattleId,Math.Clamp(v,0,a.MaxHP)-a.HP); break;
            case 34: combat.ChangeMagic(a.Data.BattleId,Math.Clamp(v,0,a.MaxMP)-a.MP); break;
            case >= 35 and <= 40: combat.SetBuff(a.Data.BattleId,f-35,v); break;
            case 41: a.Status = v; break;
            default: return combat.SetScriptField(a.Data.BattleId,f,v);
        }
        return true;
    }
}
