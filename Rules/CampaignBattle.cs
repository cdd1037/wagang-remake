using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed partial class BattleSession
{
    public bool CanEnterBattle => Outcome == BattleOutcome.Victory && !Aftermath.Ended && Aftermath.NextFile == 3;
    public string BattleLabel => BattleNumber == 1 ? "落风麓之战" : EexScenario.FileName(BattleNumber)[..4];

    public BattleSession EnterBattle(string directory)
    {
        if (!CanEnterBattle) throw new InvalidOperationException("当前没有待进入的战场。");
        int number = Aftermath.NextFile!.Value;
        var events = OpeningEvents.Load(directory,number);
        var prepare = events.Introduction.Body.First(i => i.Code == 0x4a).Resolve(World.Memory.Variable).Args;
        // S_01 fixes the protagonist and the five forced-person fields. R_01 recruits 柴绍 and 樊虎.
        var persons = new List<int> {0};
        foreach (int person in prepare.Skip(1).Take(5))
            if (person != 65535 && Aftermath.Recruits.Contains(person) && !persons.Contains(person)) persons.Add(person);
        var party = persons.Select(p => new SortieMember(p,World.Field(p,18)!.Value)).ToArray();
        var next = new BattleSession(directory,number,party,events);
        World.CopyCampaignTo(next.World,persons);
        next.Flags.UnionWith(Flags.Where(flag => flag >= 256));
        next.Gold = Gold;
        foreach (var p in rewards) next.rewards.Add(p.Key,p.Value);
        next.Chronicle.AddRange(Chronicle);
        next.combat.RandomState = combat.RandomState;
        next.Aftermath = new AftermathProgress
        {
            ScriptNumber = number+1, Alignment = Aftermath.Alignment, SystemRecord = Aftermath.SystemRecord
        };
        next.Aftermath.Recruits.UnionWith(Aftermath.Recruits);
        return next;
    }

    internal bool ScriptDefeat(int leader)
    {
        bool Gone(BattleActor u) => u.Presence == UnitPresence.Retired || (u.Presence == UnitPresence.OnMap && u.HP <= 0);
        if (ScriptActor(leader) is {} protectedUnit && protectedUnit.Data.Slot <= 35 && Gone(protectedUnit)) return true;
        return Actors.Any(u => u.Data.Slot == 0 && u.Data.PersonId == 0)
            ? !Actors.Any(u => u.Data.Slot < 16 && !Gone(u))
            : !Actors.Any(u => u.Data.Side == 0 && u.Active);
    }

    internal void RestoreDeployment(BattleActor actor)
    {
        combat.RestoreHealth(actor.Data.PersonId);
        combat.ResetMagicAndBuffs(actor.Data.PersonId);
    }

    public IEnumerable<EexSection> CheckEvents()
    {
        // 0x44c601 polls at most once per section. Some low-priority maintenance sections always qualify.
        for (int poll = 0; poll < Events.PollCount && PendingEvent() is {} section; poll++)
            yield return section;
    }
}

internal sealed partial class ScriptWorld
{
    internal void CopyCampaignTo(ScriptWorld next,IReadOnlyList<int> party)
    {
        foreach (var (key,value) in values)
        {
            if ((uint)(key-Units) < 115*36 || (uint)(key-AttackSlots) < 5 ||
                (uint)(key-MapBuffer) < 1600+85*85 || (uint)(key-0x55a500) < 115) continue;
            next.values[key] = value;
        }
        foreach (var previous in battle.Actors)
        {
            int id = previous.Data.PersonId;
            // Generated enemies and allies are rebuilt from the new scenario's deployment.
            if (next.battle.ScriptActor(id) != null && !party.Contains(id)) continue;
            for (int f = 0; f <= 26; f++) next.values[FieldKey(id,f)] = Field(id,f)!.Value;
        }
        foreach (var actor in next.battle.Actors)
        {
            int id = actor.Data.PersonId;
            if (party.Contains(id))
            {
                for (int f = 1; f <= 26; f++) next.SetField(id,f,Field(id,f)!.Value);
                next.SetField(id,16,0);
                int sprite = values.GetValueOrDefault(EexMemory.ByteVars+id,
                    battle.ScriptActor(id)?.Data.SpriteOverride ?? sprites[id]);
                next.SetField(id,27,sprite);
                next.battle.RestoreDeployment(actor);
            }
            else
            {
                for (int f = 1; f <= 26; f++) next.values.Remove(FieldKey(id,f));
                next.RefreshActor(actor);
            }
        }
        next.Memory.Set(10,0);
        next.Memory.Write(0x55e9d4,0);
        for (int k = 0; k < party.Count; k++) next.Memory.Write(0x48b350+4*k,(uint)party[k]);
        next.Memory.Write(0x48b350+4*party.Count,65535);
    }
}
