using System;
using Wagang.Original;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal enum UnitPresence : byte { Hidden = 1, OnMap, Retired }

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
