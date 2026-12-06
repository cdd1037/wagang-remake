using System;

namespace Wagang.Rules;

internal sealed partial class ScriptWorld
{
    internal const int LastRangeUnit = 0x4dc7dd;

    internal void RememberRangeUnit(BattleActor unit) => Memory.Write(LastRangeUnit,(uint)(Units+36*unit.Data.Slot));

    private int PairDistance(int person,int partner)
    {
        var holder = battle.ScriptActor(person);
        var other = battle.ScriptActor(partner);
        if (holder?.Presence != UnitPresence.OnMap || other?.Presence != UnitPresence.OnMap) return -1;
        return Math.Abs(holder.Position.X-other.Position.X)+Math.Abs(holder.Position.Y-other.Position.Y);
    }

    internal int PairedStat(int person,int stat,int value)
    {
        if (InStory)
        {
            if (stat == 0) Memory.Set(3969,0);
            return value;
        }
        var (slot,partner) = stat switch { 0 => (3970,0), 1 => (3971,0), 3 => (3971,12), 4 => (3970,29), _ => (-1,-1) };
        if (slot >= 0 && person == Memory.Variable(slot))
        {
            int distance = PairDistance(person,partner);
            if (distance >= 0) return distance < 5 ? value*(100+5*(5-distance))/100 : value;
        }
        if (stat == 0 && person == (ushort)Memory.Variable(3972))
            return value*(100+8*(byte)(Memory.Variable(3968)>>16))/100;
        return value;
    }

    internal void RecordCriticalCheck(int defender,int morale,int targetMorale)
    {
        int holder = Memory.Variable(3972);
        if ((defender == holder || defender == 0) && PairDistance(holder,0) is >= 0 and < 154)
        {
            int address = defender == holder ? 0x55ee04 : 0x55ee06;
            Memory.Write(address,(byte)(Memory.Read(address)+1),1);
        }
        Memory.Set(3210,morale*15/Math.Max(1,targetMorale));
    }

    internal bool HasPairedCritical(int person,int depth)
    {
        if (depth == 1 || person != Memory.Variable(3972)) return false;
        int offset = unchecked((int)Memory.Read(LastRangeUnit))-Units;
        return (uint)offset < slots.Length*36 && offset%36 == 0 && slots[offset/36]?.Data.PersonId == 0;
    }

    internal int MountedMovement(int person,int accessory,int points)
    {
        int holder = Memory.Variable(3977);
        if (accessory is 47 or >= 59 and <= 63 && (uint)holder < 1024 && Field(holder,16) == 0 && Field(person,16) == 0)
            return (byte)(points+1);
        return points;
    }
}
