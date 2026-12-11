using System;
using System.Collections.Generic;
using System.Linq;
using Wagang.Original;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal readonly record struct TerrainChange(Cell Cell,byte Patch,byte Before,byte After);
internal readonly record struct TerrainPicture(byte Patch,bool Undo,int TileIndex);

internal enum BattleOutcome { InProgress, Victory, Defeat }

internal enum PlayerInput { SelectUnit, Move, Command, Target, CommandTarget, RepeatStrategy, RepeatAttack, RepeatMove, PreviewRange }

internal sealed partial class CampaignSession
{
    public BattleSetup Setup { get; }
    public BattleMap Map { get; }
    public IReadOnlyList<BattleActor> Actors { get; }
    public BattleScenario Events { get; }
    internal List<TerrainChange> TerrainChanges { get; } = [];
    internal IReadOnlyDictionary<Cell,TerrainPicture> TerrainPictures => terrainPictures;
    private readonly Dictionary<Cell,TerrainPicture> terrainPictures = [];
    public HashSet<Cell> ExitCells { get; } = new();
    public int TurnLimit { get; private set; }
    public string Conditions { get; private set; }
    public string Goal { get; private set; }
    public string? VictoryText { get; private set; }
    public int Gold { get; private set; }
    public List<ChronicleEntry> Chronicle { get; } = new();
    public bool RepeatGoalFlash { get; private set; }
    internal OriginalData Data { get; }
    public ScriptWorld World { get; }
    internal BattleActor? ScriptActor(int id) => (uint)id < 1024 ? byId.GetValueOrDefault(id) : null;
    private readonly Dictionary<int,int> variables = new();
    public int Turn { get; private set; } = 1;
    public BattlePhase Phase { get; private set; } = BattlePhase.Player;
    public PlayerInput Input { get; private set; }
    public BattleActor? Selected { get; private set; }
    public BattleOutcome Outcome { get; private set; }
    public bool Stopped => Outcome != BattleOutcome.InProgress;
    public HashSet<int> Flags { get; } = new();
    public IReadOnlyDictionary<int,int> Rewards => World.Inventory.Counts();
    private readonly MovementRange movement;
    internal readonly CombatEngine combat;
    private readonly Dictionary<int,BattleActor> byId;
    internal int BattleNumber { get; }
    private readonly SortieMember[] sortie;
    private readonly BattleDeployment deployment;
    internal SystemRecordFile? SystemFile { get; set; }
    public CampaignSession(string directory,SystemRecordFile? systemFile = null) : this(directory,1,[],systemFile:systemFile) {}

    internal CampaignSession(string directory,int number,SortieMember[] party,BattleScenario? events = null,SystemRecordFile? systemFile = null,
        BattleDeployment? formation = null)
    {
        SystemFile = systemFile;
        Data = new OriginalData(directory);
        BattleNumber = number;
        Story = new() { ScriptNumber = number+1 };
        sortie = party;
        originalDigest = OriginalDigest(directory,number);
        Events = events ?? BattleScenario.Load(directory,number);
        deployment = formation ?? Events.Deployment?.Select(randomState:(uint)Environment.TickCount) ??
            throw new System.IO.InvalidDataException("当前条件无法生成战场部署。");
        int? focus = Events.Introduction.Body.FirstOrDefault(i => i.Code == 0x5c)?.Args[0];
        Setup = BattleSetup.Load(Data,deployment.Layout,party,focus,number);
        BattleLabel = OfficerRecords.BattleName(directory,Setup.MapId);
        strategies = BattleStrategy.Load(Data.Strategies);
        currentWeatherLevel = Setup.WeatherLevel;
        Map = BattleMap.Load(directory, Setup.MapId);
        var engine = Data.Engine;
        // 0x4359F5 reads the low byte of each coordinate. Area 3 visits all twelve pairs.
        for (int i = 0; i < strategyAreaOffsets.Length; i++)
            strategyAreaOffsets[i] = (engine.ByteAt(0x48df68+8*i),engine.ByteAt(0x48df6c+8*i));
        LoadKillWeights(engine);
        var scriptTables = new ScriptTables(engine,variables);
        scriptTables.FillUnassignedSkillHolders();
        combat = CombatEngine.Load(Data,Setup,scriptTables,deployment.EntryRandomState);
        movement = new MovementRange(Data.Families);
        Conditions = Events.VictoryConditions;
        Goal = Events.Goal;
        TurnLimit = Setup.TurnLimit;
        Actors = Setup.Units.Select(data => new BattleActor(data, combat)).ToArray();
        foreach (var actor in Actors)
            if (actor.Destination is {} point && ((uint)point.X >= Map.Columns || (uint)point.Y >= Map.Rows))
                actor.Destination = null;
        byId = Actors.ToDictionary(a => a.Data.BattleId);
        World = new(this,variables,scriptTables);
        combat.World = World;
        combat.CriticalText = person => OfficerRecords.CriticalTextId(engine,Data,person,combat.Roll);
        combat.PartyGrowthContext = GrowthContext;
        combat.CollectAreaTargets = CollectPhysicalTargets;
        combat.EatBunAfterStrike = EatBunAfterStrike;
        combat.FormationMembers = CountFormationMembers;
        combat.ChargeDistance = ChargeDistance;
        if (number == 1) World.Memory.Set(4093,1); // R_00 opens the chronicle in chronological order.
        // 0x48 supplies the final equipment codes for each generated deployment.
        foreach (var group in deployment.Layout.Body.Where(i => i.Code == 0x48).GroupBy(i => i.Args[0]))
            if (ScriptActor(group.Key) is { Data.Slot: >= 15 } actor)
            {
                World.Equip(group.Last().Args);
                RestoreDeployment(actor);
            }
        Map.ScriptTerrain = World.Terrain;
        var deployed = Actors.Where(a => a.Presence == UnitPresence.OnMap && Map.Contains(a.Position)).OrderBy(a => a.Data.Slot).ToArray();
        foreach (var actor in deployed) actor.Presence = UnitPresence.Hidden;
        foreach (var actor in deployed)
            ApplyStep(new(SceneOp.Reveal,actor.Data.BattleId));
    }

    private (bool Member,int AverageLevel) GrowthContext(int battleId)
    {
        // Player deployment slots are contiguous, and the original average rounds up.
        int sum = 0, count = 0;
        foreach (var unit in Actors)
            if (unit.Data.Slot < 15 && unit.Presence == UnitPresence.OnMap)
            {
                sum += unit.Level;
                count++;
            }
        var actor = Actor(battleId);
        return (World.Field(actor.Data.PersonId,16) == 0,count == 0 ? actor.Level : (sum+count-1)/count);
    }

    public BattleActor Actor(int id) => byId[id];
    internal BattleActor? AtPerson(int id) => ScriptActor(id) is { Active: true } actor ? actor : null;
    private bool AdjacentAlly(int person,BattleActor unit,Cell from) =>
        unit.Active && AtPerson(person) is {} ally && ally != unit && (unit.Data.Slot < 35) == (ally.Data.Slot < 35) &&
        Math.Max(Math.Abs(from.X-ally.Position.X),Math.Abs(from.Y-ally.Position.Y)) == 1;
    public BattleActor? At(Cell cell) => Actors.FirstOrDefault(a => a.Active && a.Position == cell);
    public byte Terrain(Cell cell) => Map.TerrainAt(cell.X,cell.Y);
}
