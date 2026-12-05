using System;
using Wagang.Original;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal enum UnitPresence : byte { Empty, Hidden, OnMap, Retired }

internal sealed class BattleActor(DeployedUnit data, CombatEngine combat)
{
    public DeployedUnit Data { get; internal set; } = data;
    public Cell Position { get; internal set; } = (data.X, data.Y);
    public int Portrait { get; internal set; } = data.Portrait;
    public int Facing { get; internal set; } = data.Facing;
    public int Status { get => combat.Status(Data.BattleId); internal set => combat.SetStatus(Data.BattleId,value); }
    public bool Acted { get; internal set; }
    public UnitPresence Presence { get; internal set; } = data.Hidden ? UnitPresence.Hidden : UnitPresence.OnMap;
    public int AiMode { get; internal set; } = data.AiMode;
    public Cell? Destination { get; internal set; } = data.Destination;
    public int[]? LevelChanges(int level) => combat.LevelChanges(Data.BattleId,level);
    public CombatReading Reading => combat.Reading(Data.BattleId);
    public int HP => combat.Health(Data.BattleId);
    public int MaxHP => combat.MaxHealth(Data.BattleId);
    public int MP => combat.Magic(Data.BattleId);
    public int MaxMP => combat.MaxMagic(Data.BattleId);
    public int Level => combat.Level(Data.BattleId);
    public int Experience => combat.Experience(Data.BattleId);
    public int Stat(int stat) => combat.Stat(Data.BattleId,stat);
    public int RawStat(int stat) => combat.RawStat(Data.BattleId,stat);
    public int BaseStat(int stat) => combat.BaseStat(Data.BattleId,stat);
    public int Buff(int stat) => combat.Buff(Data.BattleId,stat);
    public int EquipmentExperience(int slot) => combat.EquipmentExperience(Data.BattleId,slot);
    public int EquipmentNextLevel(int slot) => combat.EquipmentNextLevel(Data.BattleId,slot);
    public int Equipment(int slot) => combat.Equipment(Data.BattleId,slot);
    public int EquipmentLevel(int slot) => combat.EquipmentLevel(Data.BattleId,slot);
    public int BaseMovement => combat.BaseMovement(Data.BattleId);
    public int Movement => (Status & 2) != 0 ? 0 : Math.Clamp(BaseMovement +
        (combat.Buff(Data.BattleId,5) switch { > 3 => 2, < 3 => -2, _ => 0 }),0,255);
    public bool Active => HP > 0 && Presence == UnitPresence.OnMap;
    // Combat settles HP before the script or presentation finishes removing the actor.
    public bool Defeated => Presence == UnitPresence.Retired || (Presence == UnitPresence.OnMap && HP <= 0);
    public bool Available => Active && Data.Slot < 35 && AiMode == 7 && !Acted && (Status & (8 | 0x40)) == 0;
    public AiUnit Ai => new(Data.BattleId, Data.Side, Position, AiMode, Status, HP, MaxHP, Data.Family,Data.ClassId,Data.PersonId);

    internal void Face(Cell from, Cell to) => Facing = Direction(from,to,Facing);

    internal static int Direction(Cell from,Cell to,int fallback)
    {
        int x = to.X - from.X, y = to.Y - from.Y;
        if (x == 0 && y == 0) return fallback;
        return Math.Abs(x) >= Math.Abs(y) ? (x > 0 ? 1 : 3) : (y > 0 ? 2 : 0);
    }
}
