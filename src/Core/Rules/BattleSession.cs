using System;
using System.Collections.Generic;
using System.Linq;
using Wagang.Original;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal sealed record BattleSpoils(int Gold,StoredItem[] Items);

internal readonly record struct TerrainChange(Cell Cell,byte Patch,byte Before,byte After);

internal enum PhaseEffect { YunxiuPose, HealthAura, MagicAura, PoisonAura, AttackAura, MoraleAura,
    Mingjing, StatusRecovery, Poison, Regeneration, BuffExpired, Assassination }
internal readonly record struct AuraImpact(BattleActor Target,int Amount);
internal readonly record struct PhaseChange(BattleActor Actor, PhaseEffect Effect, int Value,
    IReadOnlyList<AuraImpact>? AuraImpacts = null, GrowthChange? Regeneration = null);

internal enum UnitPresence : byte { Hidden = 1, OnMap, Retired }

internal enum BattleOutcome { InProgress, Victory, Defeat }

internal enum PlayerInput { SelectUnit, Move, Command, Target, CommandTarget, RepeatStrategy, RepeatAttack, RepeatMove }

internal sealed class BattleActor(OpeningUnit data, OpeningCombat combat)
{
    public OpeningUnit Data { get; internal set; } = data;
    public Cell Position { get; internal set; } = (data.X, data.Y);
    public int Portrait { get; internal set; } = data.Portrait;
    public int Facing { get; internal set; } = data.Facing;
    public int Status { get => combat.Status(Data.PersonId); internal set => combat.SetStatus(Data.PersonId,value); }
    public bool Acted { get; internal set; }
    public UnitPresence Presence { get; internal set; } = data.Hidden ? UnitPresence.Hidden : UnitPresence.OnMap;
    public int AiMode { get; internal set; } = data.AiMode;
    public Cell? Destination { get; internal set; } = data.Destination;
    public int[]? LevelChanges(int level) => combat.LevelChanges(Data.PersonId,level);
    public CombatReading Reading => combat.Reading(Data.PersonId);
    public int HP => combat.Health(Data.PersonId);
    public int MaxHP => combat.MaxHealth(Data.PersonId);
    public int MP => combat.Magic(Data.PersonId);
    public int MaxMP => combat.MaxMagic(Data.PersonId);
    public int Level => combat.Level(Data.PersonId);
    public int Experience => combat.Experience(Data.PersonId);
    public int Stat(int stat) => combat.Stat(Data.PersonId,stat);
    public int RawStat(int stat) => combat.RawStat(Data.PersonId,stat);
    public int BaseStat(int stat) => combat.BaseStat(Data.PersonId,stat);
    public int Buff(int stat) => combat.Buff(Data.PersonId,stat);
    public int EquipmentExperience(int slot) => combat.EquipmentExperience(Data.PersonId,slot);
    public int EquipmentNextLevel(int slot) => combat.EquipmentNextLevel(Data.PersonId,slot);
    public int Equipment(int slot) => combat.Equipment(Data.PersonId,slot);
    public int EquipmentLevel(int slot) => combat.EquipmentLevel(Data.PersonId,slot);
    public int BaseMovement => combat.BaseMovement(Data.PersonId);
    public int Movement => (Status & 2) != 0 ? 0 : Math.Clamp(BaseMovement +
        (combat.Buff(Data.PersonId,5) switch { > 3 => 2, < 3 => -2, _ => 0 }),0,255);
    public bool Active => HP > 0 && Presence == UnitPresence.OnMap;
    // Combat settles HP before the script or presentation finishes removing the actor.
    public bool Defeated => Presence == UnitPresence.Retired || (Presence == UnitPresence.OnMap && HP <= 0);
    public bool Available => Active && Data.Slot < 35 && AiMode == 7 && !Acted && (Status & (8 | 0x40)) == 0;
    public OpeningAiUnit Ai => new(Data.PersonId, Data.Side, Position, AiMode, Status, HP, MaxHP, Data.Family,Data.ClassId);

    internal void Face(Cell from, Cell to)
    {
        int x = to.X - from.X, y = to.Y - from.Y;
        if (x == 0 && y == 0) return;
        Facing = Math.Abs(x) >= Math.Abs(y) ? (x > 0 ? 1 : 3) : (y > 0 ? 2 : 0);
    }
}

internal sealed partial class BattleSession
{
    public OpeningBattle Opening { get; }
    public BattleMap Map { get; }
    public IReadOnlyList<BattleActor> Actors { get; }
    public OpeningEvents Events { get; }
    internal List<TerrainChange> TerrainChanges { get; } = [];
    public HashSet<Cell> ExitCells { get; } = new();
    public int TurnLimit { get; private set; }
    public string Conditions { get; private set; }
    public string Goal { get; private set; }
    public string? VictoryText { get; private set; }
    public int Gold { get; private set; }
    public List<ChronicleEntry> Chronicle { get; } = new();
    public bool RepeatGoalFlash { get; private set; }
    private readonly byte[] itemRecords;
    private readonly Dictionary<int,int> variables = new();
    public int Turn { get; private set; } = 1;
    public OpeningPhase Phase { get; private set; } = OpeningPhase.Player;
    public PlayerInput Input { get; private set; }
    public BattleActor? Selected { get; private set; }
    public BattleOutcome Outcome { get; private set; }
    public bool Stopped => Outcome != BattleOutcome.InProgress;
    public HashSet<int> Flags { get; } = new();
    public IReadOnlyDictionary<int,int> Rewards => World.Inventory.Counts();
    private readonly MovementRange movement;
    internal readonly OpeningCombat combat;
    private readonly Dictionary<int,BattleActor> byId;
    private Dictionary<Cell,List<Cell>> paths = new();
    private Cell origin;
    private IReadOnlyList<Cell> commandPath = [];
    private int startingFacing;
    private BattleActor? commandActor;
    public bool HasPendingMove(BattleActor actor) => Input != PlayerInput.RepeatMove && Selected == actor && actor.Position != origin;
    public IEnumerable<Cell> MovementCells => Input is PlayerInput.Move or PlayerInput.RepeatMove ? paths.Keys : Enumerable.Empty<Cell>();
    public IEnumerable<Cell> AttackCells
    {
        get
        {
            if (Input == PlayerInput.CommandTarget)
            {
                foreach (var cell in CommandTargetCells()) yield return cell;
                yield break;
            }
            if (Selected == null || Input is not (PlayerInput.Move or PlayerInput.RepeatMove or PlayerInput.Target or PlayerInput.RepeatAttack)) yield break;
            for (int y = 0; y < Map.Rows; y++)
                for (int x = 0; x < Map.Columns; x++)
                    if (InRange(Selected, (x,y))) yield return (x,y);
        }
    }

    internal int BattleNumber { get; }
    private readonly SortieMember[] sortie;
    internal SystemRecordFile? SystemFile { get; set; }
    public BattleSession(string directory,SystemRecordFile? systemFile = null) : this(directory,1,[],systemFile:systemFile) {}

    internal BattleSession(string directory,int number,SortieMember[] party,OpeningEvents? events = null,SystemRecordFile? systemFile = null)
    {
        SystemFile = systemFile;
        sourceDirectory = System.IO.Path.GetFullPath(directory);
        BattleNumber = number;
        sortie = party;
        originalDigest = OriginalDigest(directory,number);
        itemRecords = StoredArchive.ReadEntry(System.IO.Path.Combine(directory,"data.wa"),1,104*25);
        Events = events ?? OpeningEvents.Load(directory,number);
        Opening = OpeningBattle.Load(directory,Events.Introduction,party);
        BattleLabel = OfficerRecords.BattleName(directory,Opening.MapId);
        strategies = BattleStrategy.Load(directory);
        currentWeatherLevel = Opening.WeatherLevel;
        Map = BattleMap.Load(directory, Opening.MapId);
        var engine = new NativeResources(System.IO.Path.Combine(directory,"wagan.wa"));
        // 0x4359F5 reads the low byte of each coordinate. Area 3 visits all twelve pairs.
        for (int i = 0; i < strategyAreaOffsets.Length; i++)
            strategyAreaOffsets[i] = (engine.ByteAt(0x48df68+8*i),engine.ByteAt(0x48df6c+8*i));
        LoadKillWeights(engine);
        var scriptTables = new ScriptTables(engine,variables);
        scriptTables.FillUnassignedSkillHolders();
        combat = OpeningCombat.Load(directory,Opening,scriptTables);
        movement = MovementRange.Load(directory);
        Conditions = Events.VictoryConditions;
        Goal = Events.Goal;
        TurnLimit = Opening.TurnLimit;
        Actors = Opening.Units.Select(data => new BattleActor(data, combat)).ToArray();
        byId = Actors.ToDictionary(a => a.Data.PersonId);
        World = new(this,directory,variables,engine,scriptTables);
        combat.World = World;
        combat.PartyGrowthContext = GrowthContext;
        combat.CollectAreaTargets = CollectPhysicalTargets;
        combat.EatBunAfterStrike = EatBunAfterStrike;
        combat.FormationMembers = CountFormationMembers;
        combat.ChargeDistance = ChargeDistance;
        if (number == 1) World.Memory.Set(4093,1); // R_00 opens the chronicle in chronological order.
        // 0x48 supplies the final equipment codes for each generated deployment.
        foreach (var group in Events.Introduction.Body.Where(i => i.Code == 0x48).GroupBy(i => i.Args[0]))
            if (ScriptActor(group.Key) is { Data.Slot: >= 15 }) World.Equip(group.Last().Args,true);
        Map.ScriptTerrain = World.Terrain;
    }

    private (bool Member,int AverageLevel) GrowthContext(int person)
    {
        // Player deployment slots are contiguous, and the original average rounds up.
        int sum = 0, count = 0;
        foreach (var unit in Actors)
            if (unit.Data.Slot < 15 && unit.Presence == UnitPresence.OnMap)
            {
                sum += unit.Level;
                count++;
            }
        return (World.Field(person,16) == 0,count == 0 ? Actor(person).Level : (sum+count-1)/count);
    }

    public BattleActor Actor(int id) => byId[id];
    internal BattleActor? AtPerson(int id) => byId.TryGetValue(id,out var actor) && actor.Active ? actor : null;
    private bool AdjacentAlly(int person,BattleActor unit,Cell from) =>
        unit.Active && AtPerson(person) is {} ally && ally != unit && (unit.Data.Slot < 35) == (ally.Data.Slot < 35) &&
        Math.Max(Math.Abs(from.X-ally.Position.X),Math.Abs(from.Y-ally.Position.Y)) == 1;
    public BattleActor? At(Cell cell) => Actors.FirstOrDefault(a => a.Active && a.Position == cell);
    public byte Terrain(Cell cell) => Map.TerrainAt(cell.X,cell.Y);

    private MovementProfile MovementFor(BattleActor actor)
    {
        int id = actor.Data.PersonId;
        return new(actor.Data.Family,IgnoreControl:combat.EquipmentEffect(id,33).HasValue,
            UniformCost:combat.EquipmentEffect(id,34).HasValue ||
                (id == 4 && actor.Equipment(2) == 47 && (byte)World.Memory.Variable(3190) >= 3),
            EasierTerrain:combat.EquipmentEffect(id,86).HasValue || (id == 25 && actor.Data.ClassId == 41),
            WaterMovement:id == 6);
    }

    private Dictionary<Cell,List<Cell>> PathsFor(BattleActor actor, int budget,MovementProfile mover)
    {
        bool enemy(BattleActor other) => (actor.Data.Side >= 2) != (other.Data.Side >= 2);
        return movement.Find(Map, actor.Position, mover, budget,
            Actors.Where(a => a.Active && a != actor && !enemy(a)).Select(a => a.Position).ToHashSet(),
            Actors.Where(a => a.Active && enemy(a)).Select(a => a.Position).ToHashSet());
    }

    public void Select(BattleActor actor)
    {
        if (Stopped || Phase != OpeningPhase.Player || Input != PlayerInput.SelectUnit || !actor.Available) return;
        Selected = actor;
        World.RememberRangeUnit(actor);
        origin = actor.Position;
        startingFacing = actor.Facing;
        paths = PathsFor(actor, actor.Movement,MovementFor(actor));
        Input = PlayerInput.Move;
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
        World.Memory.Set(10,0);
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
        && combat.CanReach(actor.Data.PersonId, cell.X - actor.Position.X, cell.Y - actor.Position.Y);
    public bool CanAttack(BattleActor attacker, BattleActor? target) => target is { Active: true }
        && (attacker.Data.Side >= 2) != (target.Data.Side >= 2) && InRange(attacker, target.Position);
    public void PickAttack()
    {
        if (Input == PlayerInput.Command && Selected != null && Actors.Any(a => CanAttack(Selected, a)))
            Input = PlayerInput.Target;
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
        if (Input == PlayerInput.RepeatStrategy) World.Tables.SecondCast = false;
        int person = Selected.Data.PersonId;
        World.SetField(person,31,World.Field(person,31).GetValueOrDefault() | 6);
        variables[ScriptWorld.ActingPerson] = person;
        var effects = ApplyPathSkill(Selected);
        if (!endingBattle && Input != PlayerInput.RepeatMove && Selected.Active && combat.EquipmentEffect(person,82).HasValue)
        {
            ResetActionFlags(Selected);
            paths = PathsFor(Selected,Selected.Movement,MovementFor(Selected));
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
        Selected = null;
        pendingCommand = null;
        paths.Clear();
        commandPath = [];
        Input = PlayerInput.SelectUnit;
    }

    private bool CanActAutomatically(BattleActor actor) => actor.Active && actor.AiMode != 7 &&
        (actor.Status & (8|0x40)) == 0 && (LiveField(actor,31).GetValueOrDefault() & 6) == 0;

    public IEnumerable<BattleActor> AutomaticOrder()
    {
        if (Phase == OpeningPhase.Player) yield break;
        bool friends = Phase == OpeningPhase.Friend;
        do
        {
            var units = Actors.Where(a => a.Presence == UnitPresence.OnMap && (a.Data.Slot < 35) == friends)
                .OrderBy(a => a.Data.Slot).Select(a => a.Ai);
            var order = OpeningAi.ActionOrder(units,pos => Terrain(pos)).ToArray();
            variables.Remove(ScriptWorld.ReorderAi);
            foreach (var unit in order)
            {
                if (Stopped) yield break;
                var actor = Actor(unit.Id);
                if (CanActAutomatically(actor)) yield return actor;
                if (variables.GetValueOrDefault(ScriptWorld.ReorderAi) != 0) break;
            }
        } while (!Stopped && variables.GetValueOrDefault(ScriptWorld.ReorderAi) != 0);
    }

    public int? PlannedStrategy { get; private set; }

    public StrategyCast? ExecutePlannedStrategy(BattleActor caster, BattleActor target)
    {
        var spell = LearnedStrategies(caster).FirstOrDefault(s => s.Id == PlannedStrategy);
        PlannedStrategy = null;
        if (spell == null || !CanCastAt(caster,caster.Position,spell,target)) return null;
        caster.Face(caster.Position,target.Position);
        if (spell.Id == 57) variables[ScriptWorld.ReorderAi] = 1;
        return CastStrategy(caster,spell,target);
    }

    private AiCast? ChooseSpell(BattleActor caster, Cell from, IReadOnlyList<BattleStrategy> spells)
    {
        AiCast? best = null;
        foreach (var spell in spells)
        foreach (var target in Actors)
        {
            if (!target.Active || !CanCastAt(caster,from,spell,target)) continue;
            int score;
            if (spell.Id is 39 or 40 or 41 or 42 or 43)
            {
                score = OpeningAi.IsWounded(target.Ai) ? spell.Id switch { 40 => 55, 43 => 60, _ => 50 } : 0;
            }
            else if (spell.Id == 22)
                score = caster.MP <= caster.MaxMP/5 && target.MP >= 30 ? 20 : 0;
            else if (spell.Id is 44 or 45 or 62)
            {
                // 0x4395AE uses the undiscounted MP cost again when scoring these spells.
                if (target.MP > target.MaxMP/5 || caster.MP < BaseStrategyCost(spell)) continue;
                if (target.Data.Family == 9) score = 1;
                else if (OffensiveStat(target) == 2 || combat.EquipmentEffect(target.Data.PersonId,64).HasValue) score = 12;
                else score = target.Data.Family == 0 ? 6 : 0;
            }
            else if (spell.Id is 46 or 47)
            {
                score = target.Status switch
                {
                    2 when target.AiMode is not (2 or 3) => 30,
                    4 when OffensiveStat(target) == 2 => 35,
                    8 => 40,
                    _ => 5
                };
                if (StrategyArea(caster,spell) != 0)
                {
                    var nearby = ExtraStrategyTargets(caster,from,spell,target).ToArray();
                    score += nearby.Length == 0 ? -4 : 3 * nearby.Count(unit => unit.Status != 0);
                }
            }
            else if (spell.Id is >= 0 and <= 8 or >= 10 and <= 13 or >= 15 and <= 20 or >= 33 and <= 36)
            {
                int damage = PreviewStrategyAmount(caster,spell,target);
                score = damage >= target.HP ? 76 : damage*10 >= target.MaxHP*3 ? 30 : damage*10 >= target.MaxHP ? 10 : 1;
                if (damage < target.HP && spell.Id is 33 or 34 && target.HP*100/target.MaxHP >= 40) score += 8;
                if (damage < target.HP && spell.Id is 35 or 36 &&
                    Math.Max(Math.Abs(target.Position.X-caster.Position.X),Math.Abs(target.Position.Y-caster.Position.Y)) > 1) score += 10;
                score = ScoreOffensiveArea(caster,from,spell,target,score);
            }
            else if (spell.Id is 21 or 31 or 32)
            {
                if (SpellHitChance(caster,spell,target) < 35) continue;
                score = ScoreOffensiveArea(caster,from,spell,target,target.HP*5 >= target.MaxHP*4 ? 30 : 15);
            }
            else if (spell.Id == 37)
            {
                if (target.Data.Family is not (8 or 9 or 10 or 11 or 18 or 19 or 20) || SpellHitChance(caster,spell,target) < 60) continue;
                score = target.HP*5 >= target.MaxHP*4 ? 22 : 15;
            }
            else if (spell.Id == 57)
            {
                if (target.AiMode is 2 or 3) continue;
                score = target.Data.Family switch { 9 => 0, 0 or 19 => 15, 5 => 10+combat.Roll(4), 8 => 10, _ => combat.Roll(5) };
            }
            else continue; // 说词 and 聚气 are outside the native AI's scored strategy set.
            if (score <= 0) continue;
            if (caster.Data.TargetPerson == target.Data.PersonId) score += 10;
            if (!best.HasValue || score > best.Value.Score) best = new(target.Data.PersonId,spell.Id,score);
        }
        return best;
    }

    private AiRetreat? PlanRetreat(BattleActor actor,MovementProfile mover,IEnumerable<Cell> reachable)
    {
        if (actor.AiMode is not (0 or 1 or 3) || actor.Data.Slot == 35 || !OpeningAi.IsWounded(actor.Ai) ||
            (LiveField(actor,31).GetValueOrDefault() & 0x80) != 0) return null;

        var bonuses = new Dictionary<Cell,int>();
        bool playerSide = actor.Data.Side < 2;
        var leader = Actors.FirstOrDefault(a => a.Data.Slot == (playerSide ? 0 : 35));
        if (leader == null || !playerSide && leader.Presence != UnitPresence.OnMap ||
            (uint)leader.Position.X >= Map.Columns || (uint)leader.Position.Y >= Map.Rows) return new(false,bonuses);

        // 0x438178 fills only previously unscored cells. Classes 15 and 16 mark only the centre.
        void Mark(Cell centre,int value)
        {
            foreach (var cell in reachable)
            {
                int distance = Math.Abs(cell.X-centre.X)+Math.Abs(cell.Y-centre.Y);
                if (distance != 0 && actor.Data.ClassId is 15 or 16) continue;
                int bonus = distance switch { 0 => value, 1 => value == 20 ? 10 : 9, 2 when value == 20 => 9, _ => 0 };
                if (bonus > 0) bonuses.TryAdd(cell,bonus);
            }
        }
        var goal = leader.Position;
        Mark(goal,10);
        var enemies = Actors.Where(a => a.Active && (a.Data.Side < 2) != playerSide).Select(a => a.Position).ToHashSet();
        var step = movement.Approach(Map,actor.Position,goal,mover,actor.Movement,enemies);
        if (step is {} stop && stop != goal) Mark(stop,At(stop) == null ? 10 : 20);
        return new(step.HasValue,bonuses);
    }

    public (List<Cell> Path, BattleActor? Target) PlanAndMove(BattleActor actor)
    {
        if (!CanActAutomatically(actor))
        {
            PlannedStrategy = null;
            return ([],null);
        }
        commandActor = actor;
        World.Memory.Set(10,0);
        variables[ScriptWorld.ActingPerson] = actor.Data.PersonId;
        if (actor.AiMode == 0 && actor.Destination == null && AtPerson(actor.Data.TargetPerson) == null)
            actor.AiMode = 1;
        var mover = MovementFor(actor);
        var reachable = PathsFor(actor, actor.Movement,mover);
        var retreat = PlanRetreat(actor,mover,reachable.Keys);
        var longRange = retreat?.HasRoute != true && (retreat != null || actor.AiMode is 0 or 1 or 4) ? PathsFor(actor,255,mover) : null;
        var active = Actors.Where(a => a.Active).Select(a => a.Ai).ToArray();
        var spells = LearnedStrategies(actor);
        var scores = new Dictionary<int,int>();
        int Score(OpeningAiUnit target)
        {
            if (!scores.TryGetValue(target.Id,out int score))
                scores[target.Id] = score = PhysicalAttackScore(actor,Actor(target.Id));
            return score;
        }
        AiCast? SpellsAt(Cell pos) => (actor.Status & (4|8|0x40)) != 0 ? null : ChooseSpell(actor,pos,spells);
        var choice = OpeningAi.Choose(actor.Ai, active, reachable,
            (a,pos,d) => combat.CanReach(a.Id, d.Position.X-pos.X, d.Position.Y-pos.Y),
            Score, pos => Terrain(pos),
            longRange, pos => movement.TerrainCost(Map,pos,mover), SpellsAt,retreat,Math.Max(0,TerrainPercent(actor)/10-10));
        if (retreat == null && actor.AiMode is 0 or 4 && longRange != null && (actor.Status & (2|8|0x40)) == 0)
        {
            var target = actor.Data.TargetPerson >= 0 ? AtPerson(actor.Data.TargetPerson) : null;
            var goal = actor.Destination ?? target?.Position;
            if (goal is Cell g)
            {
                int Cost(List<Cell> p) => p.Sum(c => movement.TerrainCost(Map,c,mover));
                // A blocked goal may be a live target. Approach the nearest accessible square from the cost field.
                var route = longRange.OrderBy(p => Math.Abs(p.Key.X-g.X) + Math.Abs(p.Key.Y-g.Y))
                    .ThenBy(p => Cost(p.Value)).First().Value;
                var stop = actor.Position;
                foreach (var step in route)
                    if (reachable.ContainsKey(step)) stop = step;
                choice = new OpeningAiChoice(stop,null);
                if (actor.AiMode == 0 && (actor.Status & 0x20) == 0)
                {
                    var victim = FindPhysicalTarget(actor,stop,target);
                    choice = choice with { TargetId = victim?.Data.PersonId };
                }
                if (actor.AiMode == 0 && SpellsAt(stop) is { } cast)
                {
                    int physical = choice.TargetId is int id
                        ? Score(Actor(id).Ai) : 0;
                    if (cast.Score > physical) choice = new(stop,cast.Target,cast.Strategy);
                }
            }
        }
        var path = reachable[choice.Destination];
        PlannedStrategy = choice.StrategyId;
        Place(actor,path);
        WriteLiveField(actor,31,LiveField(actor,31).GetValueOrDefault() | 6);
        return (path, choice.TargetId.HasValue ? Actor(choice.TargetId.Value) : null);
    }

    public void AdvancePhase()
    {
        if (Stopped || Selected != null) return;
        Phase = Phase switch { OpeningPhase.Player => OpeningPhase.Friend, OpeningPhase.Friend => OpeningPhase.Enemy, _ => OpeningPhase.Player };
        if (Phase == OpeningPhase.Player)
        {
            Turn++;
            if (Turn <= TurnLimit) UpdateWeather();
        }
    }

    private bool UsedReactivation(BattleActor caster) => variables.GetValueOrDefault(ScriptWorld.ReactivationUsed+caster.Data.Slot) != 0;

    private void ResetActionFlags(BattleActor unit)
    {
        int flags = LiveField(unit,31).GetValueOrDefault();
        if ((flags & 6) != 0) WriteLiveField(unit,31,flags & ~6);
    }

    public IEnumerable<PhaseChange> StartPhaseEffects()
    {
        if (Stopped || Phase == OpeningPhase.Friend) yield break;
        int firstSlot = Phase == OpeningPhase.Player ? 0 : 35;
        int pastLastSlot = Phase == OpeningPhase.Player ? 35 : 115;
        var ownSide = Actors.Where(a => a.Active && a.Data.Slot >= firstSlot && a.Data.Slot < pastLastSlot)
            .OrderBy(a => a.Data.Slot).ToArray();
        foreach (var actor in ownSide)
        {
            ResetActionFlags(actor);
            // 0x401118 runs per deployment slot, before that slot's own recovery and buff decay.
            variables[ScriptWorld.CombatPerson] = actor.Data.PersonId;
            foreach (var change in PhaseAuras(actor)) yield return change;
            World.Memory.Set(3968,World.Memory.Variable(3969));
            // 0x43C80A checks Wei Zheng against the deployment slot groups, including allied guests.
            if (actor.Status != 0 && AdjacentAlly(23,actor,actor.Position))
            {
                yield return new(actor,PhaseEffect.Mingjing,actor.Status & 0xfe);
                actor.Status &= 1;
            }
            int status = OpeningAi.RecoverStatus(actor.Ai, combat.RawMorale(actor.Data.PersonId), combat.RollPercent,
                combat.EquipmentEffect(actor.Data.PersonId,20).HasValue);
            int removed = actor.Status & ~status;
            actor.Status = status;
            if (removed != 0) yield return new(actor,PhaseEffect.StatusRecovery,removed);
            int expired = combat.DecayBuffs(actor.Data.PersonId);
            if (expired != 0) yield return new(actor,PhaseEffect.BuffExpired,expired);
        }
        if (Phase == OpeningPhase.Player) World.Tables.ClearGrudge(35,115);
        else World.Tables.ClearGrudge(0,35);
        for (int slot = firstSlot; slot < pastLastSlot; slot++) variables.Remove(ScriptWorld.ReactivationUsed+slot);
        foreach (var change in AdvanceAssassinations(enemyTargets:Phase == OpeningPhase.Player))
            yield return change;
        // Later slots may heal or poison an earlier unit. Read HP and status at the poison pass.
        foreach (var actor in ownSide.Where(a => (a.Status & 0x10) != 0 && a.HP > 1))
        {
            int before = actor.HP;
            int divisor = actor.Data.Slot >= 35 && actor.Data.PersonId < 210 ? 10 : 5;
            int damage = Math.Min(before-1,Math.Max(1,actor.MaxHP/divisor));
            combat.ChangeHealth(actor.Data.PersonId,-damage);
            yield return new(actor,PhaseEffect.Poison,before);
        }
        foreach (var actor in ownSide)
        {
            var before = actor.Reading;
            if (actor.Data.Side == 0) World.Memory.Set(3969,0);
            combat.Regenerate(actor,Terrain(actor.Position));
            var after = actor.Reading;
            if (before != after) yield return new(actor,PhaseEffect.Regeneration,0,
                Regeneration:new(actor.Data.PersonId,before,after));
        }
    }

    public OpeningEventUnit[] EventUnits() => Actors.Select(a => new OpeningEventUnit(a.Data.PersonId,
        a.Position.X,a.Position.Y,a.Data.Side,a.HP,a.Presence == UnitPresence.OnMap)).ToArray();
    public ScriptCheckpoint Checkpoint() => new(Turn,Phase,EventUnits(),Flags,Opening.LeaderId,TurnLimit,this);
    public EexSection? PendingEvent() => Stopped ? null : Events.Check(Checkpoint());

    public IEnumerable<SceneStep> Scene(EexSection section, Func<int> choice)
    {
        if (Turn > TurnLimit && section.Conditions.Any(i => i.Code == 0x43))
        {
            yield return new(SceneOp.Say,Text:"因为战斗时间过长，撤退。");
            if (Actor(Opening.LeaderId).Active) yield return new(SceneOp.Retire,Opening.LeaderId,Value:2);
        }
        foreach (var step in BattleScript.Run(section,this,choice)) yield return step;
    }

    public void ApplyStep(SceneStep step)
    {
        switch (step.Kind)
        {
            case SceneOp.FinishAttack: FinishPlayerAction(endingBattle:true); break;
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
                if (step.Value != 1 && World.Field(step.Person,16) == 0)
                    World.SetField(step.Person,15,Math.Min(255,World.Field(step.Person,15)!.Value+1));
                break;
            case SceneOp.SetAi:
                var ordered = Actor(step.Person);
                ordered.AiMode = step.Value;
                if (step.Items is {} ai && ai[7] is 3 or 5 && ScriptActor(ai[8]) != null)
                {
                    variables[0x4b2c50+ordered.Data.Slot*36+8] = ScriptActor(ai[8])!.Data.Slot;
                    ordered.Data = ordered.Data with { TargetPerson = ai[8] };
                }
                ordered.Destination = step.X < 0 ? null : (step.X,step.Y);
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
                foreach (var a in Actors.Where(a=>a.Active))
                {
                    combat.RestoreHealth(a.Data.PersonId);
                    a.Status &= ~0x7e;
                    a.Acted = false;
                }
                break;
            case SceneOp.Victory: Outcome = BattleOutcome.Victory; break;
        }
    }

    public string? ResultBonus()
    {
        var hero = Actor(Opening.LeaderId);
        var bonus = OpeningResultBonus.Roll(hero.Data.ClassId,combat.Roll,hero.HP > 0);
        if (bonus.Stat < 0) return null;
        combat.AddStat(hero.Data.PersonId,bonus.Stat,bonus.Amount);
        string[] names = ["攻击","防御","精神","反应","士气"];
        return $"{hero.Data.Name}　{names[bonus.Stat]}提升 {bonus.Amount}";
    }

    public BattleSpoils PrepareSpoils(int baseGold,(int Id,int Level)[] slots) =>
        new(baseGold + 700 + 100 * World.PartyLevel(),slots.Where(slot => (uint)slot.Id < 104)
            .Select(slot => World.RewardItem(slot.Id,slot.Level,World.Field(0,18)!.Value)).ToArray());

    // Without a sale window, continue with the same outcome as closing each offer.
    public void AwardSpoils(BattleSpoils spoils)
    {
        foreach (var _ in DistributeSpoils(spoils)) { }
    }

    public IEnumerable<StoredItem> DistributeSpoils(BattleSpoils spoils)
    {
        Gold = Math.Min(9999999, Gold + spoils.Gold);
        var lines = new List<string>{ $"酬金　{spoils.Gold}" };
        foreach (var piece in spoils.Items)
        {
            if (!World.Inventory.TryReceive(piece)) yield return piece;
            World.RecordCollection(piece.Id);
            lines.Add(ItemName(piece.Id) + "　×1");
        }
        VictoryText = string.Join("\n",lines);
    }

    private Cell FreeEntryCell(BattleActor actor, Cell dest,MovementProfile mover)
    {
        bool Available(Cell c) => (uint)c.X < Map.Columns && (uint)c.Y < Map.Rows && (At(c) is not { } occupied || occupied == actor)
            && movement.TerrainCost(Map,c,mover) != 255;
        if (Available(dest)) return dest;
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
}
