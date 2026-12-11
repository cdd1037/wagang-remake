using System;
using System.Collections.Generic;
using System.Linq;
using Wagang.Original;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    private const byte FireTerrain = 26;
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
        // Scripts can change saved state even when they yield no presentation steps.
        AwaitingProgressAfterLoad = false;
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
                ApplyTerrainEdit((step.X,step.Y),step.TerrainEdit!.Value);
                break;
            case SceneOp.DrawTerrainPatch:
                var picture = step.TerrainEdit!.Value;
                SetTerrainPictures((step.X,step.Y),picture.Patch,picture.Undo);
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
                    combat.ChangeMagic(step.Person,Math.Clamp(changed.MP-(byte)spec[12],1,changed.MaxMP)-changed.MP);
                break;
            case SceneOp.DuelClose:
                if (step.Value > 0) combat.AwardDuel(step.Person,step.Value);
                break;
            case SceneOp.Reveal:
            case SceneOp.Revive:
                var entry = Actor(step.Person);
                var cell = step.X < 0 ? (entry.Data.X,entry.Data.Y) : (step.X,step.Y);
                if (FreeEntryCell(entry,cell) is not {} free) break;
                entry.Position = free;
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
                AwaitingProgressAfterLoad = false;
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

    internal int FindTerrainChange(Cell cell,int patch) =>
        TerrainChanges.FindIndex(change => change.Cell == cell && change.Patch == patch);

    private void ApplyTerrainEdit(Cell cell,TerrainEdit edit)
    {
        byte patch = edit.Patch, terrain = edit.Terrain;
        if (edit.Undo)
        {
            if (edit.WriteOnUndo) World.SetTerrain(cell.X,cell.Y,terrain);
            int index = FindTerrainChange(cell,patch);
            if (index < 0) return;
            terrain = TerrainChanges[index].Before;
            TerrainChanges.RemoveAt(index);
        }
        else
        {
            if (patch == 0)
            {
                terrain = FireTerrain;
                TerrainChanges.RemoveAll(change => change.Cell == cell && change.Patch == patch);
            }
            TerrainChanges.Add(new(cell,patch,Terrain(cell),terrain));
        }
        World.SetTerrain(cell.X,cell.Y,terrain);
    }

    // Native apply and undo both overwrite the same 3×3 footprint in the map bitmap.
    private void SetTerrainPictures(Cell center,byte patch,bool undo)
    {
        if (patch is < 4 or 255) return;
        const int size = BattleMap.PatchSize;
        for (int row = 0; row < size; row++)
        for (int column = 0; column < size; column++)
        {
            Cell cell = (center.X+column-size/2,center.Y+row-size/2);
            if (Map.Contains(cell)) terrainPictures[cell] = new(patch,undo,size*row+column);
        }
    }

    private Cell? FreeEntryCell(BattleActor actor,Cell dest)
    {
        var profile = new MovementProfile(actor.Data.Family,false,false,false,false);
        bool Available(Cell c) => Map.Contains(c) && (World.OccupantAt(c) is not {} other || other == actor) &&
            movement.TerrainCost(Map,c,profile) != 255;
        // 0x4359F5 returns a byte pair with X=FF on crossing a map edge.
        Cell Neighbor(Cell c,int direction)
        {
            var d = AttackNeighbors[direction];
            Cell next = ((byte)(c.X+d.X),(byte)(c.Y+d.Y));
            return Map.Contains(next) ? next : (255,next.Y);
        }
        Cell center = dest;
        for (int round = 0; round < 4; round++)
        {
            if (center.X != 255)
            {
                if (Available(center)) return center;
                for (int direction = 0; direction < 4; direction++)
                {
                    var cell = Neighbor(center,direction);
                    if (Available(cell)) return cell;
                }
            }
            center = Neighbor(center,round);
        }
        return (from y in Enumerable.Range(0,Map.Rows) from x in Enumerable.Range(0,Map.Columns)
                where Available((x,y)) orderby Math.Abs(x-dest.X)+Math.Abs(y-dest.Y) select (Cell?)(x,y)).FirstOrDefault();
    }

    internal List<Cell> MoveForScene(BattleActor actor,Cell target)
    {
        World.Memory.Set(10,0);
        if (Map.Contains(target)) World.SetAiTarget(actor,null);
        if ((actor.Status & 0x48) != 0 || !Map.Contains(actor.Position)) return [];
        Cell? destination = World.OccupantAt(target) is {} other && other != actor ? FreeEntryCell(actor,target) : target;
        if (destination == null) return [];
        var enemies = Actors.Where(u => u.Presence == UnitPresence.OnMap &&
            (u.Data.Side >= 2) != (actor.Data.Side >= 2)).Select(u => u.Position).ToHashSet();
        var path = movement.ScriptedPath(Map,actor.Position,destination.Value,MovementFor(actor),enemies);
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

    internal IEnumerable<(EexSection? Section,BattleActor? Retiring)> CheckEventsWithRetirements(
        BattleActor? cancelledCommand = null,BattleActor? automaticActor = null,bool phaseEntry = false)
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
        bool changingAttackTarget = Input == PlayerInput.RepeatAttack;
        if (automaticActor == null || automaticActor.Acted)
            foreach (var section in Poll()) yield return (section,null);
        // Phase entry polls once. Friend-phase cleanup belongs to the dispatch tail.
        if (Stopped || cancelledCommand != null || phaseEntry && Phase == BattlePhase.Friend) yield break;
        // 0x44cc03 removes casualties still on the map after their scripted retreat events.
        bool removed = false;
        foreach (var unit in Actors.Where(u => u.Presence == UnitPresence.OnMap && u.HP == 0).OrderBy(u => u.Data.Slot))
        {
            yield return (null,unit);
            removed = true;
        }
        if (!phaseEntry && !changingAttackTarget && (automaticActor?.Acted ?? (actor != null || removed)))
            foreach (var section in Poll()) yield return (section,null);
    }
}
