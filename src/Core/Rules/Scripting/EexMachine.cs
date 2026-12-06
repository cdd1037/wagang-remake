using System;
using System.Collections.Generic;
using System.IO;
using Wagang.Original;

namespace Wagang.Rules;

// EV keys retain their save-file numbering. Other script-owned bytes use their original addresses.
internal sealed class EexMemory(Dictionary<int,int> values, Func<int,byte> readExternal,
    Action<int,int,int> writeExternal)
{
    internal const int EV = 0x55b000, PT = 0x563000, ByteVars = 0x55a000;
    private const int MenuSelectionAddress = 0x494fc8;

    internal EexMemory() : this(new Dictionary<int,int>(),
        at => throw new InvalidDataException($"部署不能读取外部地址 0x{at:X}。"),
        (at,_,_) => throw new InvalidDataException($"部署不能写入外部地址 0x{at:X}。")) {}

    internal void ResetBattleVariables()
    {
        Set(10,0);
        Write(0x55e9d4,0);
    }

    internal int Variable(int i) => values.GetValueOrDefault(Index(i,4096));
    internal bool TryGetVariable(int i,out int value) => values.TryGetValue(Index(i,4096),out value);
    internal int MenuSelection
    {
        get => values.GetValueOrDefault(MenuSelectionAddress);
        set => values[MenuSelectionAddress] = value;
    }
    internal void Set(int i,int value) => values[Index(i,4096)] = value;
    internal int TakeChronicleCategory()
    {
        int category = Variable(4095);
        Set(4095,0);
        return category;
    }

    private static int Index(int i,int count) => (uint)i < count ? i :
        throw new InvalidDataException($"剧本变量编号 {i} 越界。");
    private static int VariableAddress(int i) => EV+4*Index(i,4096);
    private static int PointerAddress(int i) => PT+4*Index(i,2048);

    private static bool WordKey(int address,out int key)
    {
        if (address >= EV && address < EV+4*4096) { key = (address-EV)/4; return true; }
        if (address >= PT && address < PT+4*2048) { key = address & ~3; return true; }
        if ((uint)(address-MenuSelectionAddress) < 4) { key = MenuSelectionAddress; return true; }
        key = 0;
        return false;
    }

    internal uint Read(int address)
    {
        if ((address & 3) == 0 && WordKey(address,out int key))
            return (uint)values.GetValueOrDefault(key);
        uint value = 0;
        for (int i = 0; i < 4; i++)
        {
            int at = address+i;
            int b = WordKey(at,out key) ? (values.GetValueOrDefault(key) >> (8*(at & 3))) & 255 :
                readExternal(at);
            value |= (uint)b << (8*i);
        }
        return value;
    }

    internal void Write(int address,uint value,int width = 4)
    {
        if (width == 4 && (address & 3) == 0 && WordKey(address,out int key)) { values[key] = (int)value; return; }
        if (!WordKey(address,out _) && !WordKey(address+width-1,out _))
        {
            writeExternal(address,width,(int)value);
            return;
        }
        // Validate an unaligned access before changing either adjacent word.
        for (int i = 0; i < width; i++)
            if (!WordKey(address+i,out _)) readExternal(address+i);
        for (int i = 0; i < width; i++)
        {
            int at = address+i, b = (byte)(value >> (8*i));
            if (!WordKey(at,out key)) { writeExternal(at,1,b); continue; }
            int shift = 8*(at & 3);
            values[key] = (values.GetValueOrDefault(key) & ~(255 << shift)) | b << shift;
        }
    }

    private uint Source(int kind,int v) => kind switch
    {
        0 => (uint)v, 1 => Read((int)Read(PointerAddress(v))), 2 => Read(PointerAddress(v)),
        3 => (uint)PointerAddress(v), 4 => (uint)Variable(v), 5 => (uint)VariableAddress(v),
        _ => throw new InvalidDataException($"剧本寻址方式 {kind} 无效。")
    };

    internal bool Compare(int[] a)
    {
        uint left = Source(a[0],a[1]), right = Source(a[3],a[4]);
        return a[2] switch { 0 => left == right, 1 => left >= right, 2 => left < right,
            _ => throw new InvalidDataException($"剧本比较方式 {a[2]} 无效。") };
    }

    internal void Calculate(int[] a)
    {
        int address = a[0] switch { 0 => (int)Read(PointerAddress(a[1])), 1 => PointerAddress(a[1]),
            2 => VariableAddress(a[1]), _ => throw new InvalidDataException($"剧本赋值方式 {a[0]} 无效。") };
        uint src = Source(a[3],a[4]);
        if (a[2] == 2) { Write(address,src); return; }
        uint old = Read(address);
        uint value = a[2] switch { 0 => unchecked(old+src), 1 => old > src ? old-src : 0,
            3 => unchecked(old*src), 4 => src == 0 ? old : old/src, 5 => src == 0 ? old : old%src,
            _ => throw new InvalidDataException($"剧本运算方式 {a[2]} 无效。") };
        Write(address,value);
    }
}

internal static class EexMachine
{
    // Every header is evaluated in file order. Some headers change EVs or consume a pending event.
    internal static EexSection? Select(IEnumerable<EexSection> sections, Func<EexInstruction,bool> matches)
    {
        EexSection? selected = null;
        foreach (var section in sections)
        {
            bool ok = true;
            foreach (var condition in section.Conditions)
                ok &= matches(condition); // Later header commands can write variables or consume an event.
            if (ok) selected = section;
        }
        return selected;
    }

    // A new enumerator owns its branch history. Resuming after a choice reads the answer and live state.
    internal static IEnumerable<EexInstruction> Run(EexSection section,EexMemory memory,
        Func<EexInstruction,bool> test,Func<int>? answer = null,Func<EexInstruction,bool>? canRetry = null)
    {
        var last = new List<bool> {true};
        var finishing = new HashSet<int>();
        int ReadAnswer() => answer?.Invoke() ?? throw new InvalidOperationException("剧本菜单缺少应答。");
        for (int pc = 0; pc < section.Body.Length;)
        {
            var op = section.Body[pc++];
            if (op.Indirect != null) op = op.Resolve(memory.Variable);
            if (op.JumpTo >= 0)
            {
                if (op.Args[0] < 0 && canRetry != null && !canRetry(op)) continue;
                if (last.Count > 1)
                {
                    finishing.Remove(last.Count);
                    last.RemoveAt(last.Count-1);
                }
                section = op.JumpSection!;
                pc = op.JumpTo;
                continue;
            }
            if (op.Code == 0)
            {
                if (finishing.Contains(last.Count) || last.Count == 1) yield break;
                last.RemoveAt(last.Count-1);
                continue;
            }
            if (op.Code == 0x12)
            {
                yield return op;
                memory.MenuSelection = ReadAnswer();
                if (op.SkipTo < 0) continue;
            }
            if (op.SkipTo >= 0)
            {
                bool enter;
                if (op.Code == 3) enter = !last[^1];
                else if (op.Code == 0x12) enter = true;
                else if (op.Code == 4)
                {
                    yield return new EexInstruction(op.Offset,0x12,[0,65535],"是\n否");
                    enter = (ReadAnswer() == 1 ? 1 : 0) == op.Args[0];
                }
                else enter = op.Code == 2 || (op.Code == 0x79 ? memory.Compare(op.Args) : test(op));
                if (op.Code != 3) last[^1] = enter;
                if (enter) last.Add(true);
                else pc = op.SkipTo;
                continue;
            }
            if (op.Code is 2 or 0x10) continue;
            if (op.Code == 0x77)
            {
                try { memory.Calculate(op.Args); }
                catch (InvalidDataException e) { throw new InvalidDataException($"{section.Title} 0x{op.Offset:X}：{e.Message}",e); }
                continue;
            }
            if (op.Code is 0x0d or 0x11) finishing.Add(last.Count);
            yield return op;
            if (op.Code == 0x0c) yield break;
        }
    }
}
