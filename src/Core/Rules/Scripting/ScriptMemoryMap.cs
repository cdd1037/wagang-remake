using System.Collections.Generic;
using System.IO;

namespace Wagang.Rules;

internal sealed partial class ScriptWorld
{
    private byte ReadByte(int at)
    {
        if ((uint)(at-ScriptTables.GrudgeCounters) < 115 || at == ScriptTables.GrudgeCounters+255 ||
            (uint)(at-ScriptTables.StrikeTargetIndex) < 4) return (byte)values.GetValueOrDefault(at);
        if ((uint)(at-ReactivationUsed) < 115) return (byte)values.GetValueOrDefault(at);
        if ((uint)(at-AssassinationMark) < 115) return (byte)AssassinationTurns(at-AssassinationMark);
        if ((uint)(at-AssassinationLink) < 115) return (byte)AssassinationCaster(at-AssassinationLink);
        if (at >= EexMemory.ByteVars && at < EexMemory.EV)
            return (byte)values.GetValueOrDefault(at,at-EexMemory.ByteVars < sprites.Length ? sprites[at-EexMemory.ByteVars] : native.ByteAt(at));
        if ((uint)(at-0x4aeb44) < 4) return (byte)(MapBuffer >> ((at-0x4aeb44)*8));
        if ((uint)(at-0x4b422c) < 4)
            return at == 0x4b422c ? (byte)battle.Map.Columns : at == 0x4b422d ? (byte)battle.Map.Rows : (byte)0;
        if (Tables.Contains(at)) return Tables.Read(at);
        if ((uint)(at-GoldAddress) < 4) return (byte)(Gold >> (8*(at-GoldAddress)));
        if ((uint)(at-PartyInventory.Address) < PartyInventory.Capacity*3)
            return Inventory.ReadByte(at-PartyInventory.Address);
        if ((uint)(at-0x4b09db) < 17) return (byte)Inventory.Stacks.GetValueOrDefault(0x57+at-0x4b09db);
        if ((uint)(at-0x4b09ec) < 64) return (byte)values.GetValueOrDefault(at,
            at == 0x4b09ec ? 1 : at >= 0x4b09f0 && (at & 3) < 2 ? 255 : 0);
        if ((uint)(at-AttackSlots) < 5 || (uint)(at-HelperAttackSlots) < 5)
            return (byte)values.GetValueOrDefault(at);
        if ((uint)(at-SortieAddress) < SortieEntries*4)
            return (byte)values.GetValueOrDefault(at,((at-SortieAddress)%4 < 2) ? 255 : 0);
        int tile = at-(MapBuffer+1600);
        if ((uint)tile < battle.Map.Rows*battle.Map.Columns) return (byte)values.GetValueOrDefault(at,
            battle.Map.BaseTerrain(tile%battle.Map.Columns,tile/battle.Map.Columns));
        // EEX reads a dword even when the script only needs the last terrain byte.
        if ((uint)(tile-battle.Map.Rows*battle.Map.Columns) < 3) return (byte)values.GetValueOrDefault(at);
        if (at >= 0x44c2de && at <= 0x44c2e2) return (byte)values.GetValueOrDefault(at,0x90);
        // Some shipped events calculate the person field from a cleared contact slot (0xFF).
        // Return the same empty-person marker as an unused slot, without mapping other out-of-range fields.
        if ((uint)(at-(Units+255*36)) < 4) return (byte)(at-(Units+255*36) < 2 ? 255 : 0);
        if ((uint)(at-Units) < 115*36)
        {
            int slot = (at-Units)/36, offset = (at-Units)%36;
            var u = slots[slot];
            int pid = u?.Data.PersonId ?? 65535;
            if (offset < 4) return (byte)(pid >> (8*offset));
            if (offset == 4) return (byte)slot;
            if (offset == 32) return (byte)values.GetValueOrDefault(at,1);
            if (u == null) return (byte)values.GetValueOrDefault(at,offset is >= 6 and <= 8 ? 255 : 0);
            return offset switch
            {
                5 => (byte)u.Data.Side,
                6 => (byte)u.Position.X, 7 => (byte)u.Position.Y,
                8 => (byte)(AiTarget(u)?.Data.Slot ?? 255),
                9 => (byte)(u.Destination?.X ?? 0), 10 => (byte)(u.Destination?.Y ?? 0),
                12 => (byte)u.Presence,
                13 => (byte)battle.LiveField(u,31)!.Value, 14 => (byte)u.AiMode, 15 => (byte)u.Facing,
                >= 16 and < 20 => (byte)(u.HP >> (8*(offset-16))),
                20 => (byte)u.MP, >= 24 and <= 30 => (byte)battle.LiveField(u,35+offset-24)!.Value,
                _ => (byte)values.GetValueOrDefault(at)
            };
        }
        throw new InvalidDataException($"未映射的剧本地址 0x{at:X8}。");
    }

    // 0x44AF9C clears moved and acted in every slot before the phase banner uncovers the map.
    internal void ResetPhaseActionFlags()
    {
        for (int slot = 0; slot < slots.Length; slot++)
        {
            int address = Units + slot*36 + 13;
            int flags = ReadByte(address);
            if ((flags & 6) != 0) WriteUnitBytes(address,1,flags & ~6);
        }
    }

    private void WriteUnitBytes(int address,int width,int value)
    {
        // A 4-byte poke can straddle several fields. Validate and merge before applying them.
        var fields = new Dictionary<(BattleActor Unit,int Field),int>();
        var bytes = new List<(int Address,byte Value)>();
        for (int i = 0; i < width; i++)
        {
            int at = address+i, b = (byte)(value >> (8*i));
            if (ReadByte(at) == b) continue;
            int offset = (at-Units)%36;
            var unit = slots[(at-Units)/36];
            int field = offset switch { 6 => 29, 7 => 30, 13 => 31, 14 => 32,
                >= 16 and <= 19 => 33, 20 => 34, >= 24 and <= 30 => 35+offset-24, _ => -1 };
            if (offset is 31 or 32 || (unit == null && field >= 0))
            {
                bytes.Add((at,(byte)b));
                continue;
            }
            if (unit == null || field < 0) throw new InvalidDataException($"未映射的部队写入 0x{at:X8}。");
            var key = (unit,field);
            int current = fields.TryGetValue(key,out int part) ? part : battle.LiveField(unit,field)!.Value;
            int shift = field == 33 ? 8*(offset-16) : 0;
            fields[key] = (current & ~(255 << shift)) | (b << shift);
        }
        foreach (var ((unit,field),v) in fields)
        {
            if (pending != null) SetField(unit.Data.PersonId,field,v);
            else battle.WriteLiveField(unit,field,v);
        }
        foreach (var (at,b) in bytes) values[at] = b;
    }

    internal void SetTerrain(int x,int y,byte value) => Write(MapBuffer+1600+y*battle.Map.Columns+x,1,value);
    internal byte Terrain(int x,int y) => ReadByte(MapBuffer+1600+y*battle.Map.Columns+x);

    private void Write(int at,int width,int value)
    {
        if (at == GoldAddress && width == 4) { Gold = value; return; }
        if ((uint)(at-Units) < 115*36 && (long)at+width <= Units+115*36)
        {
            WriteUnitBytes(at,width,value);
            return;
        }
        if ((Tables.Contains(at) && Tables.Contains(at+width-1)) ||
            (at >= AttackSlots && (long)at+width <= AttackSlots+5) ||
            (at >= HelperAttackSlots && (long)at+width <= HelperAttackSlots+5) ||
            (at >= AssassinationMark && (long)at+width <= AssassinationLink+115) ||
            (at >= SortieAddress && (long)at+width <= SortieAddress+SortieEntries*4) ||
            (at >= PartyInventory.Address && (long)at+width <= 0x4b09ec+64) ||
            (at >= EexMemory.ByteVars && (long)at+width <= EexMemory.EV) ||
            (at >= 0x44c2de && (long)at+width <= 0x44c2e3) ||
            ((uint)(at-(MapBuffer+1600)) < battle.Map.Rows*battle.Map.Columns && width is >= 1 and <= 4))
        {
            for (int i = 0; i < width; i++)
            {
                int offset = at+i-PartyInventory.Address;
                if ((uint)offset < PartyInventory.Capacity*3 && offset%3 == 0 && (byte)(value >> (8*i)) is >= 87 and < 255)
                    throw new InvalidDataException("剧本写入的仓库武具编号无效。");
            }
            for (int i = 0; i < width; i++)
            {
                int b = (byte)(value >> (8*i));
                if ((uint)(at+i-PartyInventory.Address) < PartyInventory.Capacity*3)
                    Inventory.WriteByte(at+i-PartyInventory.Address,b);
                else if ((uint)(at+i-0x4b09db) < 17)
                {
                    var bag = Inventory.Stacks;
                    int item = 0x57+at+i-0x4b09db;
                    if (b == 0) bag.Remove(item); else bag[item] = b;
                }
                else values[at+i] = b;
                if (pending == null && at+i >= EexMemory.ByteVars && at+i < EexMemory.ByteVars+1024 &&
                    battle.ScriptActor(at+i-EexMemory.ByteVars) is {} actor) RefreshActor(actor);
            }
            return;
        }
        throw new InvalidDataException($"未映射的剧本写入 0x{at:X8}（{width} 字节）。");
    }
}
