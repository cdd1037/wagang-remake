using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed partial class BattleSession
{
    internal static bool SupportedCampaignBattle(int number) => number is 3 or 5 or 7;
    public bool CanEnterBattle => Outcome == BattleOutcome.Victory && !Aftermath.Ended &&
        Aftermath.NextFile is int number && SupportedCampaignBattle(number);
    public string BattleLabel { get; }

    public async Task<BattleSession?> EnterBattle(string directory,Func<SortiePlan,Task<int[]?>> choose)
    {
        if (!CanEnterBattle) throw new InvalidOperationException("当前没有待进入的战场。");
        int number = Aftermath.NextFile!.Value;
        var events = OpeningEvents.Load(directory,number);
        var prepare = events.Introduction.Body.FirstOrDefault(i => i.Code == 0x4a);
        int[] persons;
        if (prepare == null) persons = World.ReadSortie();
        else
        {
            var staging = World.Fork(new(variables));
            staging.ConfigureBattleSortie(prepare.Resolve(World.Memory.Variable).Args);
            var plan = staging.SortiePlan();
            int[]? optional = plan.Optional.Length == 0 ? [] : await choose(plan);
            if (optional == null) return null;
            persons = plan.Select(optional) ?? throw new InvalidDataException("选择的出战队列无效。");
        }
        if (persons.Length == 0) throw new InvalidDataException("进入战场时出战队列为空。");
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
        if (ScriptActor(leader) is {} protectedUnit && protectedUnit.Data.Slot <= 35 && protectedUnit.Defeated) return true;
        return Actors.Any(u => u.Data.Slot == 0 && u.Data.PersonId == 0)
            ? !Actors.Any(u => u.Data.Slot < 16 && !u.Defeated)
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
            if (key is ActingPerson or CombatPerson or ScenarioCounter || (uint)(key-Units) < 115*36 || (uint)(key-AttackSlots) < 5 ||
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
                next.SetField(id,14,Math.Min(255,Field(id,14)!.Value+1));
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
        next.SetSortie(party);
    }
}
