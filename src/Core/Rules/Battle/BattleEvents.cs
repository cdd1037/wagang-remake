using System;
using System.Collections.Generic;
using System.Linq;
using Wagang.Original;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    private static readonly EexSection Timeout = new("超时撤退",[],[]);
    // The original interpreter latches these until the battle is left or loaded.
    private bool victoryConditionMet;
    private bool defeatConditionMet;

    internal bool ScriptDefeat(int leader)
    {
        if (defeatConditionMet) return true;
        defeatConditionMet = Actors.Any(u => u.Data.Slot <= 35 && u.Data.PersonId == leader && u.Presence == UnitPresence.Retired) ||
            (Actors.Any(u => u.Data.Slot == 0 && u.Data.PersonId == 0)
                ? !Actors.Any(u => u.Data.Slot < 16 && u.Presence is UnitPresence.Hidden or UnitPresence.OnMap)
                : !Actors.Any(u => u.Data.Side == 0 && u.Presence == UnitPresence.OnMap));
        return defeatConditionMet;
    }

    internal bool ScriptVictory(IReadOnlyList<EventUnit> units)
    {
        if (victoryConditionMet) return true;
        victoryConditionMet = !units.Any(u => u.OnMap && u.Side >= 2) ||
            ScriptActor(Setup.BossId) is { Data.Slot: >= 35, Presence: UnitPresence.Retired };
        return victoryConditionMet;
    }

    public EventUnit[] EventUnits() => Actors.Select(a => new EventUnit(a.Data.PersonId,a.Data.BattleId,
        a.Position.X,a.Position.Y,a.Data.Side,a.HP,a.Presence)).ToArray();
    public BattleEventContext Checkpoint() => new(Turn,Phase,EventUnits(),Flags,Setup.LeaderId,this);
    private bool TimedOut => TurnLimit > 0 && Turn > TurnLimit;
    public EexSection? PendingEvent() => Stopped ? null : TimedOut ? Timeout : Events.Check(Checkpoint());

    public IEnumerable<SceneStep> Scene(EexSection section, Func<int> choice)
    {
        if (ReferenceEquals(section,Timeout))
        {
            yield return new(SceneOp.Say,Text:"因为战斗时间过长，撤退。");
            var retreating = Actors.FirstOrDefault(u => u.Data.PersonId == 0 && u.Presence == UnitPresence.OnMap) ??
                Actors.FirstOrDefault(u => u.Data.Slot == 0 && u.Presence == UnitPresence.OnMap);
            if (retreating != null) yield return new(SceneOp.Retire,retreating.Data.BattleId,Value:2);
            yield return new(SceneOp.Defeat,Text:"因为战斗时间过长，撤退。");
            yield break;
        }
        foreach (var step in BattleScript.Run(section,this,choice)) yield return step;
    }

    public void ApplyStep(SceneStep step)
    {
        switch (step.Kind)
        {
            case SceneOp.FinishAttack: FinishPlayerAction(endingBattle:true); break;
            case SceneOp.ResultBonus: ResultBonus(); break;
            case SceneOp.Spoils: AwardSpoils(step.Spoils!); break;
            case SceneOp.Move:
                var mover = Actor(step.Person);
                MoveForScene(mover,(step.X,step.Y));
                if (step.Value is >= 0 and < 4) mover.Facing = step.Value;
                break;
            case SceneOp.ChangeTerrain:
                var cellChanged = (step.X,step.Y);
                var change = step.TerrainEdit!.Value;
                byte patch = change.Patch, terrain = change.Terrain;
                if (!change.Undo)
                {
                    if (patch >= 4 && (byte)World.Memory.Variable(0) == 1) patch = 255;
                    TerrainChanges.Add(new(cellChanged,patch,Terrain(cellChanged),terrain));
                    World.SetTerrain(step.X,step.Y,terrain);
                }
                else
                {
                    if (change.WriteOnUndo) World.SetTerrain(step.X,step.Y,terrain);
                    int index = TerrainChanges.FindIndex(t => t.Cell == cellChanged && t.Patch == patch);
                    if (index >= 0)
                    {
                        World.SetTerrain(step.X,step.Y,TerrainChanges[index].Before);
                        TerrainChanges.RemoveAt(index);
                    }
                }
                break;
            case SceneOp.Defeat:
                Outcome = BattleOutcome.Defeat;
                VictoryText = step.Text.Length == 0 ? "战斗失败" : step.Text;
                break;
            case SceneOp.Music: Music = step.Value; break;
            case SceneOp.StageDamage:
                var changed = Actor(step.Person);
                int[] spec = step.Items!;
                if ((uint)spec[8] < 6) combat.SetBuff(step.Person,spec[8],spec[9] switch { 0 => 0, 2 => 6, _ => 3 });
                if (step.X != 65535) changed.Status = (step.X & 128) == 0 ? changed.Status | step.X :
                    changed.Status & ~step.X & 127;
                if (step.Value is not (0 or 65535))
                {
                    int damage = (ushort)step.Value;
                    combat.LoseHealth(step.Person,changed.HP-damage <= 1 ? changed.HP : damage);
                    if (changed.HP == 0) World.Memory.Set(10,1);
                }
                if (spec[12] is not (0 or 65535))
                    combat.ChangeMagic(step.Person,Math.Max(1,changed.MP-(byte)spec[12])-changed.MP);
                break;
            case SceneOp.DuelClose:
                if (step.Value > 0) combat.AwardDuel(step.Person,step.Value);
                break;
            case SceneOp.Reveal:
            case SceneOp.Revive:
                var entry = Actor(step.Person);
                var cell = step.X < 0 ? (entry.Data.X,entry.Data.Y) : (step.X,step.Y);
                entry.Position = FreeEntryCell(entry,cell,MovementFor(entry));
                entry.Presence = UnitPresence.OnMap;
                if (step.Kind == SceneOp.Revive)
                {
                    combat.RestoreHealth(step.Person);
                    combat.ResetMagicAndBuffs(step.Person);
                    entry.Status = 0;
                    entry.Facing = step.Value is >= 0 and < 4 ? step.Value : 2;
                }
                break;
            case SceneOp.Retire:
                var departing = Actor(step.Person);
                if (departing.Presence != UnitPresence.OnMap) break;
                World.CancelAssassinations(departing.Data.Slot);
                departing.Presence = UnitPresence.Retired;
                departing.Status = 0;
                foreach (var pursuer in Actors.Where(u => u.AiMode is 0 or 4 && World.AiTarget(u) == departing))
                {
                    World.SetAiTarget(pursuer,null);
                    pursuer.AiMode = 1;
                }
                int departingPerson = departing.Data.PersonId;
                if (step.Value != 1 && World.Field(departingPerson,16) == 0)
                    World.SetField(departingPerson,15,Math.Min(255,World.Field(departingPerson,15)!.Value+1));
                break;
            case SceneOp.SetAi:
                var ordered = Actor(step.Person);
                ordered.AiMode = step.Value;
                WriteLiveField(ordered,31,LiveField(ordered,31).GetValueOrDefault() & ~0x80);
                if (step.Items is {} ai && ai[7] is 3 or 5 && ScriptActor(ai[8]) is {} person)
                    World.SetAiTarget(ordered,person);
                else if (step.X >= 0)
                {
                    World.SetAiTarget(ordered,null);
                    ordered.Destination = (step.X,step.Y);
                }
                break;
            case SceneOp.Face:
                Actor(step.Person).Facing = step.X;
                break;
            case SceneOp.SetFlag: Flags.Add(step.Value); break;
            case SceneOp.ClearFlag: Flags.Remove(step.Value); break;
            case SceneOp.TurnLimit: TurnLimit = step.Value; break;
            case SceneOp.Conditions: Conditions = step.Text; break;
            case SceneOp.Goal: Goal = step.Text; break;
            case SceneOp.FlashArea:
                var area = step.Items!;
                int left = Math.Min((byte)area[0],Map.Columns-1), right = Math.Min((byte)area[2],Map.Columns-1);
                int top = Math.Min((byte)area[1],Map.Rows-1), bottom = Math.Min((byte)area[3],Map.Rows-1);
                ExitCells.Clear();
                for (int y = top; y <= bottom; y++)
                    for (int x = left; x <= right; x++) ExitCells.Add((x,y));
                RepeatGoalFlash = area[4] is 0 or 0xffff;
                break;
            case SceneOp.Chronicle: ChronicleEntry.FromScript(step.Value,step.Text).ApplyTo(Chronicle); break;
            case SceneOp.Reward: World.GrantItem(step.Value,step.ItemLevel); break;
            case SceneOp.RestoreParty:
                foreach (var a in Actors.Where(a => a.Presence == UnitPresence.OnMap))
                {
                    combat.RestoreHealth(a.Data.BattleId);
                    a.Status &= ~0x7e;
                    ResetActionFlags(a);
                }
                break;
            case SceneOp.Victory: Outcome = BattleOutcome.Victory; break;
        }
    }

    private Cell FreeEntryCell(BattleActor actor, Cell dest,MovementProfile mover)
    {
        bool Available(Cell c) => (uint)c.X < Map.Columns && (uint)c.Y < Map.Rows && (At(c) is not { } occupied || occupied == actor)
            && movement.TerrainCost(Map,c,mover) != 255;
        if (Available(dest)) return dest;
        Cell[] adjacent = [(dest.X,dest.Y-1),(dest.X+1,dest.Y),(dest.X,dest.Y+1),(dest.X-1,dest.Y)];
        foreach (var cell in adjacent)
            if (Available(cell)) return cell;
        return (from y in Enumerable.Range(0,Map.Rows) from x in Enumerable.Range(0,Map.Columns)
                where Available((x,y)) orderby Math.Abs(x-dest.X)+Math.Abs(y-dest.Y) select (x,y)).First();
    }

    public List<Cell> MoveForScene(BattleActor actor, Cell target)
    {
        var mover = MovementFor(actor);
        var destination = FreeEntryCell(actor,target,mover);
        if (!PathsFor(actor,255,mover).TryGetValue(destination, out var path))
        {
            // This is a forced scene relocation, independent of tactical movement and zones of control.
            actor.Position = destination;
            return [];
        }
        Place(actor,path);
        return path;
    }

    public IEnumerable<EexSection> CheckEvents()
    {
        foreach (var (section,retiring) in CheckEventsWithRetirements())
        {
            if (section != null) yield return section;
            else ApplyStep(new(SceneOp.Retire,retiring!.Data.BattleId));
        }
    }

    internal IEnumerable<(EexSection? Section,BattleActor? Retiring)> CheckEventsWithRetirements(BattleActor? cancelledCommand = null)
    {
        var actor = cancelledCommand ?? commandActor;
        commandActor = null;
        if (Stopped) yield break;
        if (cancelledCommand != null)
        {
            if (cancelledCommand.Presence != UnitPresence.OnMap) yield break;
            variables[ScriptWorld.ActingPerson] = cancelledCommand.Data.PersonId;
        }
        if (TimedOut)
        {
            yield return (Timeout,null);
            yield break;
        }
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
        foreach (var section in Poll()) yield return (section,null);
        if (Stopped || cancelledCommand != null) yield break;
        // 0x44cc03 removes casualties still on the map after their scripted retreat events.
        bool removed = false;
        foreach (var unit in Actors.Where(u => u.Presence == UnitPresence.OnMap && u.HP == 0).OrderBy(u => u.Data.Slot))
        {
            yield return (null,unit);
            removed = true;
        }
        if (removed)
            foreach (var section in Poll()) yield return (section,null);
    }
}
