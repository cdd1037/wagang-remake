using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed partial class BattleSession
{
    private readonly string sourceDirectory;
    private (string Path,DateTime Modified,long Size,OpeningEvents? Events)? nextBattleFile;
    public bool CanEnterBattle => Outcome == BattleOutcome.Victory && !Aftermath.Ended &&
        Aftermath.NextFile is int number && CampaignEvents(sourceDirectory,number)?.Deployment?.Select(Flags,World.Memory,combat.RandomState) != null;
    public string BattleLabel { get; }

    private OpeningEvents? CampaignEvents(string directory,int number)
    {
        if (number <= 1 || number >= 200 || (number & 1) == 0) return null;
        var file = new FileInfo(Path.Combine(directory,EexScenario.FileName(number)));
        if (!file.Exists) return null;
        if (nextBattleFile is {} cached && cached.Path == file.FullName &&
            cached.Modified == file.LastWriteTimeUtc && cached.Size == file.Length) return cached.Events;

        OpeningEvents? events;
        try { events = OpeningEvents.LoadCampaign(directory,number); }
        catch (InvalidDataException) { events = null; }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        nextBattleFile = (file.FullName,file.LastWriteTimeUtc,file.Length,events);
        return events;
    }

    public async Task<BattleSession?> EnterBattle(string directory,Func<SortiePlan,Task<int[]?>> choose)
    {
        if (Outcome != BattleOutcome.Victory || Aftermath.Ended || Aftermath.NextFile is not int number ||
            CampaignEvents(directory,number) is not {} events || events.Deployment?.Select(Flags,World.Memory,combat.RandomState) is not {} deployment)
            throw new InvalidOperationException("当前没有待进入的战场。");
        var prepare = deployment.Layout.Body.FirstOrDefault(i => i.Code == 0x4a);
        int[] persons;
        if (prepare == null) persons = World.ReadSortie();
        else
        {
            var staging = World.Fork(new(variables));
            staging.ConfigureBattleSortie(prepare.Args);
            var plan = staging.SortiePlan();
            int[]? optional = plan.Optional.Length == 0 ? [] : await choose(plan);
            if (optional == null) return null;
            persons = plan.Select(optional) ?? throw new InvalidDataException("选择的出战队列无效。");
        }
        if (persons.Length == 0) throw new InvalidDataException("进入战场时出战队列为空。");
        var deployed = persons.Take(15).ToArray();
        var party = deployed.Select(p => new SortieMember(p,World.Field(p,18)!.Value)).ToArray();
        var next = new BattleSession(directory,number,party,events,SystemFile,deployment);
        World.CopyCampaignTo(next.World,deployed,persons);
        next.Flags.UnionWith(Flags.Where(flag => flag >= 256));
        next.Gold = Gold;
        next.Chronicle.AddRange(Chronicle);
        next.combat.RandomState = deployment.EntryRandomState ?? combat.RandomState;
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
        var actor = commandActor;
        commandActor = null;
        var landing = actor?.Position;
        var unlocked = new HashSet<EexSection>();
        IEnumerable<EexSection> Poll()
        {
            // 0x44c601 bounds each poll because some maintenance sections always qualify.
            for (int i = 0; i < Events.PollCount && !Stopped; i++)
            {
                var cell = actor is { Active: true, Data.Side: < 2 } && actor.Position == landing ? landing : null;
                var section = Events.Check(Checkpoint(),cell,unlocked);
                if (section == null) yield break;
                var flag = Events.PickupFlag(section,cell);
                unlocked.Remove(section);
                yield return section;
                if (flag is int written && Flags.Contains(written))
                    unlocked.UnionWith(Events.UnlockedByPickup(Checkpoint(),written));
            }
        }
        foreach (var section in Poll()) yield return section;
        if (Stopped) yield break;
        // 0x44cc03 removes casualties still on the map after their scripted retreat events.
        bool removed = false;
        foreach (var unit in Actors.Where(u => u.Presence == UnitPresence.OnMap && u.HP == 0).OrderBy(u => u.Data.Slot))
        {
            ApplyStep(new(SceneOp.Retire,unit.Data.PersonId));
            removed = true;
        }
        if (removed)
            foreach (var section in Poll()) yield return section;
    }
}

internal sealed partial class ScriptWorld
{
    internal void CopyCampaignTo(ScriptWorld next,IReadOnlyList<int> party,IReadOnlyList<int>? sortieList = null)
    {
        bool KeepsPerson(int id) => party.Contains(id) ||
            next.battle.ScriptActor(id) is { Data.Side: 1 } && Field(id,16) == 0;
        next.Inventory.CopyFrom(Inventory);
        foreach (var (key,value) in values)
        {
            if (key is ActingPerson or CombatPerson or ScenarioCounter or ReorderAi || (uint)(key-Units) < 115*36 ||
                (uint)(key-AttackSlots) < 5 || (uint)(key-HelperAttackSlots) < 5 ||
                (uint)(key-MapBuffer) < 1600+85*85+3 || (uint)(key-ScriptTables.GrudgeCounters) < 115 ||
                (uint)(key-ReactivationUsed) < 115 || (uint)(key-AssassinationMark) < 230) continue;
            next.values[key] = value;
        }
        foreach (var previous in battle.Actors)
        {
            int id = previous.Data.PersonId;
            // Generated enemies and allies are rebuilt from the new scenario's deployment.
            if (next.battle.ScriptActor(id) != null && !KeepsPerson(id)) continue;
            for (int f = 0; f <= 26; f++) next.values[FieldKey(id,f)] = Field(id,f)!.Value;
        }
        foreach (var actor in next.battle.Actors)
        {
            int id = actor.Data.PersonId;
            if (KeepsPerson(id))
            {
                for (int f = 1; f <= 26; f++) next.SetField(id,f,Field(id,f)!.Value);
                next.SetField(id,16,0);
                next.SetField(id,14,Math.Min(255,Field(id,14)!.Value+1));
                int sprite = values.GetValueOrDefault(EexMemory.ByteVars+id,
                    battle.ScriptActor(id)?.Data.SpriteOverride ?? sprites[id]);
                next.SetField(id,27,sprite);
                next.battle.RestoreDeployment(actor);
                if (actor.Data.Side == 1)
                {
                    // SetAI refuses a party member. Unit reset clears its target but keeps the slot's target point.
                    actor.AiMode = 0;
                    next.SetAiTarget(actor,null);
                    actor.Destination = slots[actor.Data.Slot]?.Destination is {} point && next.battle.Map.Contains(point) ? point : null;
                }
            }
            else
            {
                for (int f = 1; f <= 26; f++) next.values.Remove(FieldKey(id,f));
                next.RefreshActor(actor);
            }
        }
        next.Memory.ResetBattleVariables();
        next.SetSortie(sortieList ?? party);
    }
}
