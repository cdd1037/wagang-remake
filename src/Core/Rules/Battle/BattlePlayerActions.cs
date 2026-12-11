using System.Collections.Generic;
using System.Linq;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    private Dictionary<Cell,List<Cell>> paths = new();
    private IReadOnlyCollection<Cell> reachableCells = [];
    private Cell origin;
    private IReadOnlyList<Cell> commandPath = [];
    private int startingFacing;
    private BattleActor? commandActor;
    private bool playerCommandStarted;
    private bool controlAllies;

    internal void SetAllyControl(bool enabled)
    {
        controlAllies = enabled;
        if (Selected is {} actor && Input is PlayerInput.Move or PlayerInput.PreviewRange)
            Input = CanActManually(actor) ? PlayerInput.Move : PlayerInput.PreviewRange;
    }

    internal bool AcceptsPlayerOrders(BattleActor actor)
    {
        if (actor.Data.Slot >= 35 || HasScriptedMove(actor)) return false;
        if (actor.AiMode == 7) return true;

        // Let the selected ally finish its command if assistance is disabled after movement.
        bool finishingOrder = actor == Selected && Input is not (PlayerInput.SelectUnit or PlayerInput.Move or PlayerInput.PreviewRange);
        return actor.Data.Side == 1 && (controlAllies || finishingOrder);
    }

    private bool HasScriptedMove(BattleActor actor) => (LiveField(actor,31).GetValueOrDefault() & 0x80) != 0;

    private bool AwaitsPlayerOrder(BattleActor actor) =>
        actor.Active && Map.Contains(actor.Position) && !actor.Acted && AcceptsPlayerOrders(actor);

    internal bool CanActManually(BattleActor actor) => AwaitsPlayerOrder(actor) && (actor.Status & (8|0x40)) == 0;

    internal IEnumerable<BattleActor> UnitsAwaitingOrders => Actors.Where(CanActManually);
    internal bool HasUnactedPlayerUnits => Actors.Any(AwaitsPlayerOrder);

    internal void StartPlayerCommand()
    {
        if (!playerCommandStarted) World.Memory.Set(10,0);
        playerCommandStarted = true;
    }
    public bool HasPendingMove(BattleActor actor) => Input != PlayerInput.RepeatMove && Selected == actor && actor.Position != origin;
    public bool ShowsMovementRange => Input is PlayerInput.Move or PlayerInput.RepeatMove or PlayerInput.PreviewRange;
    public IEnumerable<Cell> MovementCells => ShowsMovementRange ? reachableCells : Enumerable.Empty<Cell>();

    internal IEnumerable<(Cell Cell,int? EntryCost,int TerrainPercent)> MovementCellDetails(
        BattleActor actor,IEnumerable<Cell> cells)
    {
        var mover = MovementFor(actor);
        var start = actor.Position;
        foreach (var cell in cells)
        {
            int? entryCost = cell == start ? null : movement.TerrainCost(Map,cell,mover);
            yield return (cell,entryCost,TerrainPercent(actor,cell));
        }
    }

    public IEnumerable<Cell> AttackCells
    {
        get
        {
            if (Input == PlayerInput.CommandTarget)
            {
                foreach (var cell in CommandTargetCells()) yield return cell;
                yield break;
            }
            if (Selected == null || (!ShowsMovementRange && Input is not (PlayerInput.Target or PlayerInput.RepeatAttack))) yield break;
            foreach (var cell in PhysicalRangeCells(Selected)) yield return cell;
        }
    }

    private IEnumerable<Cell> PhysicalRangeCells(BattleActor actor)
    {
        if ((actor.Status & 0x20) != 0) yield break;
        for (int y = 0; y < Map.Rows; y++)
            for (int x = 0; x < Map.Columns; x++)
                if (InRange(actor,(x,y))) yield return (x,y);
    }

    private MovementProfile MovementFor(BattleActor actor)
    {
        int id = actor.Data.BattleId;
        return new(actor.Data.Family,IgnoreControl:combat.EquipmentEffect(id,33).HasValue,
            UniformCost:combat.EquipmentEffect(id,34).HasValue ||
                (id == 4 && actor.Equipment(2) == 47 && World.Spirit.ShanMountUpgradeUnlocked),
            EasierTerrain:combat.EquipmentEffect(id,86).HasValue || (id == 25 && actor.Data.ClassId == 41),
            WaterMovement:id == 6);
    }

    private (Dictionary<Cell,List<Cell>> Destinations, IReadOnlyCollection<Cell> Reachable) MovesFor(
        BattleActor actor,int budget,MovementProfile mover)
    {
        bool enemy(BattleActor other) => (actor.Data.Side >= 2) != (other.Data.Side >= 2);
        return movement.Find(Map, actor.Position, mover, budget,
            Actors.Where(a => a.Active && a != actor && !enemy(a)).Select(a => a.Position).ToHashSet(),
            Actors.Where(a => a.Active && enemy(a)).Select(a => a.Position).ToHashSet());
    }

    public void Select(BattleActor actor)
    {
        if (Stopped || Phase != BattlePhase.Player || Input != PlayerInput.SelectUnit || !actor.Active) return;
        Selected = actor;
        World.RememberRangeUnit(actor);
        origin = actor.Position;
        startingFacing = actor.Facing;
        (paths,reachableCells) = MovesFor(actor,actor.Movement,MovementFor(actor));
        Input = CanActManually(actor) ? PlayerInput.Move : PlayerInput.PreviewRange;
    }

    public List<Cell>? PickDestination(Cell destination)
    {
        if (Input is not (PlayerInput.Move or PlayerInput.RepeatMove) || Selected == null ||
            !paths.TryGetValue(destination, out var path) || (Selected.Status & (8|0x40)) != 0) return null;
        if (Input == PlayerInput.RepeatMove)
        {
            // Staying or cancelling leaves the last recorded path in place for the second end-action hook.
            if (path.Count > 0) { origin = Selected.Position; commandPath = path; }
            Place(Selected,path);
            return path;
        }
        commandPath = path;
        Place(Selected, path);
        Input = PlayerInput.Command;
        return path;
    }

    private static void Place(BattleActor actor, IReadOnlyList<Cell> path)
    {
        if (path.Count == 0) return;
        actor.Face(path.Count > 1 ? path[^2] : actor.Position, path[^1]);
        actor.Position = path[^1];
    }

    private bool InRange(BattleActor actor, Cell cell) => (actor.Status & 0x20) == 0
        && combat.CanReach(actor.Data.BattleId, cell.X - actor.Position.X, cell.Y - actor.Position.Y);
    public bool CanAttack(BattleActor attacker, BattleActor? target) => target is { Active: true }
        && (attacker.Data.Side >= 2) != (target.Data.Side >= 2) && InRange(attacker, target.Position);
    public void PickAttack()
    {
        if (Input == PlayerInput.Command && Selected != null && Actors.Any(a => CanAttack(Selected, a)))
        {
            StartPlayerCommand();
            Input = PlayerInput.Target;
        }
    }

    public void Cancel()
    {
        if (Input is PlayerInput.Target or PlayerInput.CommandTarget)
        {
            Input = pendingCommand?.Kind == BattleCommandKind.Strategy && World.Tables.SecondCast
                ? PlayerInput.RepeatStrategy : PlayerInput.Command;
            pendingCommand = null;
            return;
        }
        if (Selected == null) return;
        if (Input is PlayerInput.RepeatStrategy or PlayerInput.RepeatAttack or PlayerInput.RepeatMove) { FinishPlayerAction(); return; }
        if (Input == PlayerInput.Command) SettleCommandKills();
        Selected.Position = origin;
        Selected.Facing = startingFacing;
        ClearSelection();
    }

    public IReadOnlyList<PathSkillEffect> FinishPlayerAction(bool endingBattle = false)
    {
        if (Selected == null || Input is not (PlayerInput.Command or PlayerInput.Target or PlayerInput.RepeatStrategy or PlayerInput.RepeatAttack or PlayerInput.RepeatMove)) return [];
        StartPlayerCommand(); // Standby also starts a command.
        if (Input == PlayerInput.RepeatStrategy) World.Tables.SecondCast = false;
        int person = Selected.Data.PersonId;
        WriteLiveField(Selected,31,LiveField(Selected,31).GetValueOrDefault() | 6);
        variables[ScriptWorld.ActingPerson] = person;
        var effects = ApplyPathSkill(Selected);
        if (!endingBattle && Input != PlayerInput.RepeatMove && Selected.Active && combat.EquipmentEffect(Selected.Data.BattleId,82).HasValue)
        {
            ResetActionFlags(Selected);
            (paths,reachableCells) = MovesFor(Selected,Selected.Movement,MovementFor(Selected));
            Input = PlayerInput.RepeatMove;
            return effects;
        }
        commandActor = Selected;
        SettleCommandKills();
        ClearSelection();
        return effects;
    }

    private void ClearSelection()
    {
        playerCommandStarted = false;
        Selected = null;
        pendingCommand = null;
        paths.Clear();
        reachableCells = [];
        commandPath = [];
        Input = PlayerInput.SelectUnit;
    }
}
