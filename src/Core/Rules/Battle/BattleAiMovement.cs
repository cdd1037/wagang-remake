using System;
using System.Collections.Generic;
using System.Linq;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal sealed record AiMovement(List<Cell> Path, IReadOnlyCollection<Cell>? MovementCells, AiDecision Decision,
    bool EndsGoalOrder);

internal sealed partial class CampaignSession
{
    public (List<Cell> Path,BattleActor? Target) PlanAndMove(BattleActor actor)
    {
        var move = PlanAiMovement(actor);
        return move == null ? ([],null) : (move.Path,CommitAiMovement(actor,move));
    }

    public AiMovement? PlanAiMovement(BattleActor actor)
    {
        PlannedStrategy = null;
        if (!CanDispatchAutomatically(actor)) return null;
        // 0x43AD2B clears the previous defeat signal even if this dispatch cannot act.
        World.Memory.Set(10,0);
        if (!CanExecuteAutomaticAction(actor)) return null;
        var target = World.AiTarget(actor);
        if (actor.Data.TargetPerson >= 0 && target?.Presence != UnitPresence.OnMap)
        {
            World.SetAiTarget(actor,null);
            actor.AiMode = 1;
            target = null;
        }
        var mover = MovementFor(actor);
        var enemies = Actors.Where(a => a.Active && Map.Contains(a.Position) && (a.Data.Side < 2) != (actor.Data.Side < 2))
            .OrderBy(a => a.Data.Slot).ToArray();
        var occupied = enemies.Select(a => a.Position).ToHashSet();
        Cell point = actor.Destination ?? (0,0);
        bool scripted = HasScriptedMove(actor);
        List<Cell> path;
        var choice = new AiDecision(actor.Position,null);
        IReadOnlyCollection<Cell>? movementCells = null;
        if (scripted)
            path = actor.AiMode is 0 or 4 ? movement.ScriptedPath(Map,actor.Position,target?.Position ?? point,mover,occupied) : [];
        else
        {
            var (destinations,reachable) = MovesFor(actor,actor.AiMode == 2 ? 0 : actor.Movement,mover);
            choice = ChooseAiMove(actor,target,point,mover,enemies,occupied,destinations);
            path = destinations[choice.Destination];
            movementCells = reachable;
        }
        var destination = path.Count > 0 ? path[^1] : actor.Position;
        return new(path,movementCells,choice,target == null && actor.AiMode is 0 or 4 && destination == point);
    }

    public BattleActor? CommitAiMovement(BattleActor actor,AiMovement move)
    {
        Place(actor,move.Path);
        // 0x440252 runs before the physical attack gate. A fleeing unit can fight on arrival.
        if (move.EndsGoalOrder) actor.AiMode = 3;
        if (move.MovementCells == null) return null;

        PlannedStrategy = move.Decision.StrategyId;
        var victim = move.Decision.TargetId is int id ? Actor(id) : null;
        if (PlannedStrategy == null && actor.AiMode != 4) victim = FindPhysicalTarget(actor,actor.Position,victim);
        if (move.Path.Count != 0 || victim != null)
        {
            commandActor = actor;
            variables[ScriptWorld.ActingPerson] = actor.Data.PersonId;
            WriteLiveField(actor,31,LiveField(actor,31).GetValueOrDefault() | 2 | (move.Path.Count == 0 ? 0 : 4));
        }
        return victim;
    }

    private AiDecision ChooseAiMove(BattleActor actor,BattleActor? target,Cell point,MovementProfile mover,
        BattleActor[] enemies,HashSet<Cell> occupied,Dictionary<Cell,List<Cell>> reachable)
    {
        if (actor.AiMode is < 0 or > 4) return new(actor.Position,null);
        var bonuses = new Dictionary<Cell,int>();
        Cell? forbidden = null;
        int budget = actor.Movement;
        void Mark(Cell centre,int value)
        {
            foreach (var cell in reachable.Keys)
            {
                int distance = Math.Abs(cell.X-centre.X)+Math.Abs(cell.Y-centre.Y);
                if (distance != 0 && actor.Data.ClassId is 15 or 16) continue;
                int bonus = distance switch { 0 => value, 1 => value == 20 ? 10 : 9, 2 when value == 20 => 9, _ => 0 };
                if (bonus > 0) bonuses.TryAdd(cell,bonus);
            }
        }
        bool Approach(Cell goal)
        {
            var step = movement.Approach(Map,actor.Position,goal,mover,budget,occupied);
            if (step is {} stop && stop != goal) Mark(stop,At(stop) == null ? 10 : 20);
            return step.HasValue;
        }
        Dictionary<Cell,int>? attackCells = null;
        int? FindEnemy(int distance)
        {
            attackCells ??= AiAttackCells(actor,enemies);
            return movement.FirstAttackable(Map,actor.Position,mover,distance,occupied,attackCells);
        }
        var nearby = new Lazy<int?>(() => FindEnemy(budget));
        bool evaluate = actor.AiMode == 2;
        bool retreat = actor.AiMode is 0 or 1 or 3 && actor.Data.Slot != 35 && BattleAi.IsWounded(actor.Ai);
        if (retreat)
        {
            var leader = Actors.FirstOrDefault(a => a.Data.Slot == (actor.Data.Side < 2 ? 0 : 35));
            if (leader != null && (actor.Data.Side < 2 || leader.Presence == UnitPresence.OnMap))
            {
                Mark(leader.Position,10);
                evaluate = Approach(leader.Position);
            }
        }
        else if (actor.AiMode is 0 or 4)
        {
            if (target?.AiMode is 0 or 4) forbidden = target.Destination ?? (0,0);
            Cell goal = target?.Position ?? point;
            bool canReachTarget = target != null && nearby.Value == target.Data.BattleId;
            Mark(goal,canReachTarget ? 20 : 10);
            evaluate = canReachTarget || Approach(goal);
        }
        if (!evaluate)
        {
            evaluate = nearby.Value.HasValue;
            if (!evaluate && (retreat || actor.AiMode != 3) && FindEnemy(255) is int person)
                evaluate = Approach(Actor(person).Position);
        }
        if (!evaluate) return new(actor.Position,null);

        var spells = LearnedStrategies(actor);
        var scores = new Dictionary<int,int>();
        int Score(AiUnit unit)
        {
            if (!scores.TryGetValue(unit.Id,out int score))
                scores[unit.Id] = score = PhysicalAttackScore(actor,Actor(unit.Id));
            return score;
        }
        return BattleAi.Choose(actor.Ai,enemies.Select(a => a.Ai).ToArray(),reachable.Keys,
            (a,pos,d) => combat.CanReach(a.Id,d.Position.X-pos.X,d.Position.Y-pos.Y),
            Score,combat.RangeCode(actor.Data.BattleId),pos => Terrain(pos),
            pos => (actor.Status & 4) == 0 ? ChooseSpell(actor,pos,spells) : null,bonuses,
            Math.Max(0,TerrainPercent(actor)/10-10),forbidden);
    }

    // Prepare (0x43a28a) writes each opponent over the previous one on overlapping attack cells.
    private Dictionary<Cell,int> AiAttackCells(BattleActor actor,BattleActor[] enemies)
    {
        var cells = new Dictionary<Cell,int>();
        if ((actor.Status & 0x20) != 0) return cells;
        int code = combat.RangeCode(actor.Data.BattleId);
        foreach (var enemy in enemies)
        {
            if (code == 10)
            {
                for (int y = 0; y < Map.Rows; y++)
                    for (int x = 0; x < Map.Columns; x++)
                        if ((x,y) != enemy.Position) cells[(x,y)] = enemy.Data.BattleId;
            }
            else foreach (var (dx,dy) in CombatEngine.OrderedOffsets(code))
                cells[(enemy.Position.X+dx,enemy.Position.Y+dy)] = enemy.Data.BattleId;
        }
        return cells;
    }
}
