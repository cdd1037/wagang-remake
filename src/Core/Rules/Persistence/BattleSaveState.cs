using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    private void WriteBattleProgress(BinaryWriter w)
    {
        w.Write(Turn);
        w.Write(TurnLimit);
        w.Write(currentWeatherLevel);
        w.Write(Music);
        w.Write(Gold);
        w.Write(Conditions);
        w.Write(Goal);
        w.Write(RepeatGoalFlash);
    }

    private void ReadBattleProgress(BinaryReader r)
    {
        Turn = ReadIntInRange(r,1,9999);
        TurnLimit = ReadIntInRange(r,Turn,9999);
        currentWeatherLevel = ReadIntInRange(r,0,5);
        Music = ReadIntInRange(r,0,65535);
        Gold = ReadIntInRange(r,0,9999999);
        Conditions = r.ReadString();
        Goal = r.ReadString();
        RepeatGoalFlash = r.ReadBoolean();
    }

    private void WriteBattleMap(BinaryWriter w)
    {
        w.Write(ExitCells.Count);
        foreach (var (x,y) in ExitCells.Order()) { w.Write(x); w.Write(y); }
        w.Write(TerrainChanges.Count);
        foreach (var change in TerrainChanges)
        {
            w.Write(change.Cell.X); w.Write(change.Cell.Y);
            w.Write(change.Patch); w.Write(change.Before); w.Write(change.After);
        }
    }

    private void ReadBattleMap(BinaryReader r)
    {
        int exits = ReadIntInRange(r,0,Map.Columns*Map.Rows);
        for (int i = 0; i < exits; i++) ExitCells.Add(ReadMapCell(r));
        int changes = ReadIntInRange(r,0,65536);
        var oldFireTerrain = new Dictionary<Cell,byte>();
        for (int i = 0; i < changes; i++)
        {
            var cell = ReadMapCell(r);
            byte patch = r.ReadByte(), before = r.ReadByte(), after = r.ReadByte();
            if (oldFireTerrain.Remove(cell,out byte previous) && before == previous) before = FireTerrain;
            if (patch == 0 && after != FireTerrain)
            {
                oldFireTerrain.Add(cell,after);
                after = FireTerrain;
            }
            TerrainChanges.Add(new(cell,patch,before,after));
            SetTerrainPictures(cell,patch,undo:false);
        }
        foreach (var (cell,oldTerrain) in oldFireTerrain)
            if (Terrain(cell) == oldTerrain) World.SetTerrain(cell.X,cell.Y,FireTerrain);
        // Older saves can contain multiple fire records for one cell. Keep the latest write.
        var fireCells = new HashSet<Cell>();
        TerrainChanges.Reverse();
        TerrainChanges.RemoveAll(change => change.Patch == 0 && !fireCells.Add(change.Cell));
        TerrainChanges.Reverse();
    }

    private void WriteCombatState(BinaryWriter w)
    {
        w.Write(Actors.Count);
        foreach (var a in Actors)
        {
            w.Write(a.Data.PersonId);
            w.Write(a.Position.X);
            w.Write(a.Position.Y);
            w.Write(a.Facing);
            w.Write(a.Status);
            w.Write(a.Portrait);
            w.Write(a.Acted);
            w.Write((byte)a.Presence);
            w.Write(a.AiMode);
            w.Write(a.Destination.HasValue);
            if (a.Destination is {} target) { w.Write(target.X); w.Write(target.Y); }
            combat.WriteUnit(w,a.Data.BattleId);
        }
        w.Write(combat.RandomState);
    }

    private void ReadCombatState(BinaryReader r)
    {
        ReadIntInRange(r,Actors.Count,Actors.Count);
        foreach (var a in Actors)
        {
            ReadIntInRange(r,a.Data.PersonId,a.Data.PersonId);
            Cell position = (r.ReadInt32(),r.ReadInt32());
            a.Position = position;
            a.Facing = ReadIntInRange(r,0,3);
            a.Status = ReadIntInRange(r,0,255);
            a.Portrait = ReadIntInRange(r,0,65535);
            a.Acted = r.ReadBoolean();
            a.Presence = (UnitPresence)r.ReadByte();
            if (!Enum.IsDefined(a.Presence)) throw new InvalidDataException("存档单位出场状态无效。");
            // Some deployments start off-map. A retired slot can also retain scripted byte coordinates.
            if (position != (a.Data.X,a.Data.Y) && !Map.Contains(position) &&
                !(a.Presence == UnitPresence.Retired && (uint)position.X <= 255 && (uint)position.Y <= 255))
                throw new InvalidDataException("存档中的单位位置超出地图范围。");
            a.AiMode = ReadIntInRange(r,0,255);
            a.Destination = r.ReadBoolean() ? ReadMapCell(r) : null;
            combat.ReadUnit(r,a.Data.BattleId);
            World.RefreshActor(a);
            // Older S_15 saves can contain the interval between the base reduction and the delayed refresh.
            if (BattleNumber == 31 && a.Data.PersonId == 1 && Flags.Contains(24) && !Flags.Contains(25))
            {
                if (a.HP > a.MaxHP) WriteLiveField(a,33,a.MaxHP);
                if (a.MP > a.MaxMP) WriteLiveField(a,34,a.MaxMP);
            }
        }
        combat.RandomState = r.ReadUInt32();
    }

    private Cell ReadMapCell(BinaryReader r) =>
        (ReadIntInRange(r,0,Map.Columns-1),ReadIntInRange(r,0,Map.Rows-1));
}

internal sealed partial class CombatEngine
{
    internal void WriteUnit(BinaryWriter w,int person)
    {
        var u = units[person];
        w.Write(u.Level);
        w.Write(u.Experience);
        w.Write(u.BaseHealth);
        w.Write(u.BaseMagic);
        w.Write(u.Health);
        w.Write(u.Magic);
        foreach (int value in u.Raw) w.Write(value);
        foreach (int value in u.Stats) w.Write(value);
        foreach (int value in u.Buffs) w.Write(value);
        u.Gear.Write(w);
    }

    internal void ReadUnit(BinaryReader r,int person)
    {
        var u = units[person];
        u.Level = r.ReadInt32();
        u.Experience = r.ReadInt32();
        u.BaseHealth = r.ReadInt32();
        u.BaseMagic = r.ReadInt32();
        u.Health = r.ReadInt32();
        u.Magic = r.ReadInt32();
        foreach (var values in new[] {u.Raw,u.Stats,u.Buffs})
            for (int i = 0; i < values.Length; i++) values[i] = r.ReadInt32();
        u.Gear.Read(r);
        if (u.Level is < 1 or > 70 || u.Health < 0 || u.Magic is < 0 or > 255)
            throw new InvalidDataException("存档中的武将能力无效。");
    }
}
