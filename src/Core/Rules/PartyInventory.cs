using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Wagang.Rules;

internal readonly record struct StoredItem(int Id,int Level,int Experience)
{
    internal static readonly StoredItem Empty = new(255,255,255);
}

internal sealed class PartyInventory
{
    internal const int Capacity = 200;
    internal const int Address = 0x4b0783;
    private readonly List<StoredItem> slots = [];
    internal Dictionary<int,int> Stacks { get; } = [];
    internal IEnumerable<StoredItem> Equipment => slots.Where(piece => piece.Id != 255);
    internal IEnumerable<(int Slot,StoredItem Piece)> OccupiedSlots =>
        slots.Select((piece,index) => (Slot:index,Piece:piece)).Where(row => row.Piece.Id != 255);
    internal StoredItem At(int slot) => (uint)slot < slots.Count ? slots[slot] : StoredItem.Empty;
    internal void ClearSlot(int slot) => slots[slot] = StoredItem.Empty;
    internal void ReplaceSlot(int slot,StoredItem piece) => slots[slot] = piece;
    internal IReadOnlyDictionary<int,int> Counts()
    {
        var counts = new Dictionary<int,int>(Stacks);
        foreach (var piece in Equipment) counts[piece.Id] = counts.GetValueOrDefault(piece.Id)+1;
        return counts;
    }

    internal void CopyFrom(PartyInventory source)
    {
        slots.Clear();
        slots.AddRange(source.slots);
        Stacks.Clear();
        foreach (var pair in source.Stacks) Stacks.Add(pair.Key,pair.Value);
    }

    internal void Receive(StoredItem item)
    {
        if (item.Id >= 87)
        {
            int count = Stacks.GetValueOrDefault(item.Id);
            if (count < 255) Stacks[item.Id] = count+1;
            return;
        }
        int free = slots.FindIndex(piece => piece.Id == 255);
        if (free < 0) slots.Add(item);
        else slots[free] = item;
    }

    internal bool TryReceive(StoredItem item)
    {
        if (item.Id < 87 && Equipment.Count() >= Capacity) return false;
        Receive(item);
        return true;
    }

    internal bool RemoveFirst(int id)
    {
        if (id >= 87)
        {
            int count = Stacks.GetValueOrDefault(id);
            if (count <= 0) return false;
            if (count == 1) Stacks.Remove(id); else Stacks[id] = count-1;
            return true;
        }
        int index = slots.FindIndex(item => item.Id == id);
        if (index < 0) return false;
        // Script op 0x6F clears only the ID byte. A later insertion overwrites all three.
        slots[index] = slots[index] with { Id = 255 };
        return true;
    }

    internal byte ReadByte(int offset)
    {
        var piece = At(offset/3);
        return (byte)((offset%3) switch { 0 => piece.Id,1 => piece.Level,_ => piece.Experience });
    }

    internal void WriteByte(int offset,int value)
    {
        int index = offset/3;
        while (slots.Count <= index) slots.Add(StoredItem.Empty);
        var piece = slots[index];
        slots[index] = (offset%3) switch
        {
            0 => piece with { Id = value },1 => piece with { Level = value },_ => piece with { Experience = value }
        };
    }

    internal void WriteEquipment(BinaryWriter writer)
    {
        writer.Write(slots.Count);
        foreach (var piece in slots)
        {
            writer.Write((byte)piece.Id);
            writer.Write((byte)piece.Level);
            writer.Write((byte)piece.Experience);
        }
    }

    internal void ReadEquipment(BinaryReader reader)
    {
        int count = reader.ReadInt32();
        if (count < 0 || count > (reader.BaseStream.Length-reader.BaseStream.Position)/3)
            throw new InvalidDataException("存档中的武具库存长度无效。");
        for (int i=0;i<count;i++)
        {
            var piece = new StoredItem(reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
            if (piece.Id is >= 87 and < 255) throw new InvalidDataException("存档中的武具编号无效。");
            slots.Add(piece);
        }
    }

    // Version 8 stored counts without individual levels or experience.
    internal void ImportEquipment(StoredItem piece,int count)
    {
        if (count < 0 || (long)slots.Count+count > 4*1024*1024/3)
            throw new InvalidDataException("旧存档中的武具数量无效。");
        slots.AddRange(Enumerable.Repeat(piece,count));
    }
}
