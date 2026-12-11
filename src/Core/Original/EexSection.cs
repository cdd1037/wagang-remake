using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Wagang.Original;

internal sealed record EexInstruction(int Offset, int Code, int[] Args, string Text = "",
    int[]? FlagsOff = null, int SkipTo = -1, int[]? Indirect = null)
{
    internal EexSection? JumpSection { get; set; }
    internal int JumpTo { get; set; } = -1;
    internal bool IssueGuestEquipment { get; init; }
    internal int VariableIndexAt(int argument) => 0xfffe - Args[argument];

    internal bool MatchesFlags(IReadOnlySet<int> flags) => Args.All(flags.Contains) && !FlagsOff!.Any(flags.Contains);

    internal InvalidDataException Unsupported() =>
        new($"未支持的 EEX 指令或参数 0x{Code:X2}（0x{Offset:X}）。");

    internal EexInstruction Resolve(Func<int,int> variable)
    {
        if (Indirect == null) return this;
        var values = (int[])Args.Clone();
        foreach (int i in Indirect) values[i] = variable(VariableIndexAt(i));
        return this with { Args = values, Indirect = null };
    }
}

internal sealed record EexSection(string Title, EexInstruction[] Conditions, EexInstruction[] Body)
{
    public static EexSection[][] ReadFile(BinaryReader file, Func<int,int,string,int?>? routine = null)
    {
        var stream = file.BaseStream;
        stream.Position = 0;
        if (!file.ReadBytes(4).AsSpan().SequenceEqual("EEX\0"u8) || file.ReadUInt16() != 0x0201)
            throw new InvalidDataException("不支持的 EEX 文件头。");
        while (true)
        {
            int type = file.ReadUInt16(), length = file.ReadUInt16();
            if (type == 0) break;
            if (stream.Position + length > stream.Length) throw new InvalidDataException("EEX 扩展头越界。");
            stream.Position += length;
        }
        long table = stream.Position;
        int first = file.ReadInt32();
        if (first <= table || first > stream.Length || (first-table)%4 != 0)
            throw new InvalidDataException("EEX 场景索引无效。");
        int count = checked((int)(first-table)/4);
        var starts = new long[count+1];
        starts[0] = first;
        for (int i = 1; i < count; i++) starts[i] = file.ReadInt32();
        starts[count] = stream.Length;
        var scenes = new EexSection[count][];
        var offsets = new Dictionary<int,(EexSection Section,int Index)>();
        var jumps = new List<EexInstruction>();
        for (int sc = 0; sc < count; sc++)
        {
            if (stream.Position != starts[sc] || starts[sc+1] <= starts[sc] || starts[sc+1] > stream.Length)
                throw new InvalidDataException("EEX 场景范围无效。");
            scenes[sc] = new EexSection[file.ReadUInt16()];
            for (int k = 0; k < scenes[sc].Length; k++)
            {
                long end = BlockEnd(file,starts[sc+1]);
                var tests = new List<EexInstruction>();
                while (stream.Position < end)
                {
                    var test = ReadInstruction(file);
                    if (test.Code == 0) break;
                    tests.Add(test);
                }
                if (BlockEnd(file,end) != end) throw new InvalidDataException("EEX 事件长度不符。");
                var body = new List<EexInstruction>();
                ReadBlock(file,end,body,title => routine?.Invoke(sc,k,title));
                var section = new EexSection(tests.FirstOrDefault(i => i.Code == 2)?.Text ?? "",
                    tests.ToArray(),body.ToArray());
                scenes[sc][k] = section;
                for (int j = 0; j < body.Count; j++)
                {
                    offsets.Add(body[j].Offset,(section,j));
                    if (body[j].Code == 0x76) jumps.Add(body[j]);
                }
            }
            if (stream.Position != starts[sc+1]) throw new InvalidDataException("EEX 场景长度不符。");
        }
        foreach (var jump in jumps)
        {
            int target = checked(jump.Offset+8+jump.Args[0]);
            if (!offsets.TryGetValue(target,out var dest))
                throw new InvalidDataException($"EEX 0x{jump.Offset:X} 跳转目标 0x{target:X} 无效。");
            jump.JumpSection = dest.Section;
            jump.JumpTo = dest.Index;
        }
        return scenes;
    }

    private static long BlockEnd(BinaryReader file, long parentEnd)
    {
        int length = file.ReadUInt16();
        long end = file.BaseStream.Position + length;
        if (length < 2 || end > parentEnd) throw new InvalidDataException("EEX 指令块长度无效。");
        return end;
    }

    // Local routines implemented by battle rules instead of emulating native memory pointers.
    public const int ResultBonus = 0x100;
    private static void ReadBlock(BinaryReader file, long end, List<EexInstruction> body, Func<string,int?> nativeRoutine)
    {
        while (file.BaseStream.Position < end)
        {
            var instruction = ReadInstruction(file);
            if (instruction.Code != 1)
            {
                body.Add(instruction);
                continue;
            }
            var condition = ReadInstruction(file);
            if (condition.Code is 0 or 1) throw new InvalidDataException($"EEX 0x{condition.Offset:X} 条件指令无效。");
            long childEnd = BlockEnd(file,end);
            if (condition.Code == 2 && nativeRoutine(condition.Text) is int routine)
            {
                body.Add(new(instruction.Offset,routine,[]));
                file.BaseStream.Position = childEnd;
                continue;
            }
            int branch = body.Count;
            body.Add(condition);
            ReadBlock(file,childEnd,body,nativeRoutine);
            body[branch] = condition with { Offset = instruction.Offset, SkipTo = body.Count };
        }
        if (file.BaseStream.Position != end) throw new InvalidDataException($"EEX 指令越过块边界 0x{end:X}。");
    }

    private static readonly int[][] Schemas = Enumerable.Range(0,0x7a).Select(Schema).ToArray();
    private static int[] Schema(int op)
    {
        return op switch
        {
            5 or 0 or 1 or 0x0a or 0x1e or 0x2f or 0x0c or 0x0d or 0x0e or 0x43 or 0x1c or 0x1d or 0x42 or 0x44 or 0x49 or 0x51 or 0x5a or 0x5f or 0x61 => [],
            2 or 0x14 or 0x16 or 0x17 or 0x18 or 0x19 or 0x1a or 0x69 => [5],
            0x29 or 0x2a => [2,4,4], 0x2b => [2], 0x2c => [5,0x26,0x26,0x26],
            0x30 => [2,4,4,0x2b,0x0d], 0x33 => [2,0x0d,0x2b], 0x34 => [2,0x0d],
            0x3a => [0x28,0x34,4], 0x3b => [2,0x0e,0x3e], 0x67 => [4,5], 0x71 => [4], 0x75 => [2,0x50],
            0x23 => [0x1e,4], 0x58 => [0x42,0x43,0x44,4,4,0x26,0x26],
            0x09 or 0x13 or 0x76 => [4], 0x0b => [4,0x27], 0x12 => [5,2], 0x24 => [9],
            0x25 => [2,4,4], 0x26 => [2,4,4,4,4], 0x2e => [2,2,0x26],
            0x31 => [0x2c,2,4,4,4,4,3], 0x32 or 0x55 => [0x40,2,4,4,4,0x2b],
            0x36 => [2,0x23,4,0x24], 0x3d => [0x17,0x49,0x26,2], 0x3f => [4,0x24], 0x40 => [0x48],
            0x41 => [3,4,0x24,0x3f,4,4,4,4], 0x4c => [0x40,2,4],
            0x4e => [0x2c,2,4,4,4,4,3,7,2,4,4],
            0x4f => [2,2,0x2b,0x26,0x26,0x26], 0x50 => [2,0x46,0x26,0x26],
            0x53 => [0x2c,2,4,4,4,4,3,0x26],
            0x59 => [4,0x17,0x49,0x17,0x49,0x17,0x49,0x26],
            0x5b => [4,4,4,4,0x26], 0x5c => [2], 0x5d => [0x34,4],
            0x08 => [0x2e], 0x27 => [0x2d,0x0c,0x1a,0x1c,0x15],
            0x45 => [0x26,0x26,4,0x3e,0x32,2,0x32,2,0x47,0x22],
            0x46 => Enumerable.Repeat(new[] {2,0x26,4,4,0x2b,0x3e,0x45,7,2,4,4},20).SelectMany(row => row).ToArray(),
            0x47 => Enumerable.Repeat(new[] {2,0x26,0x26,4,4,0x2b,0x3e,0x45,7,2,4,4},80).SelectMany(row => row).ToArray(),
            0x48 => [2,0x3b,0x49,0x3c,0x49,0x3d], 0x4a => [4,0x38,0x38,0x38,0x38,0x38,0x39,0x39,0x39,0x39,0x39],
            0x4b => [4,4,4,0x2b,0x26], 0x4d => [0x41,2,4,4,4,4,4,3,0x2f,0x18,0x30,4,4],
            0x60 => [0x26,5,0x4c], 0x62 => [0x26], 0x63 => [0x26,5,0x26],
            0x64 => [0x26,0x4c], 0x66 => [0x26,0x4e,0x26], 0x68 => [2,2,0x4f],
            0x77 => [0x51,4,0x53,0x52,4], 0x78 => [4,0x54,2,0x55],
            3 or 7 or 0x10 or 0x54 or 0x6a or 0x72 => [],
            4 or 0x74 => [0x26], 6 => [0x2e,4,0x38,0x38,0x38,0x38,0x38,0x39,0x39,0x39,0x39,0x39],
            0x0f => [0x12], 0x11 => [0x37], 0x15 => [2,2,5], 0x1b => [2,0x27],
            0x1f => [4,4], 0x20 => [0x4a], 0x21 => [4,4,0x10,0x26,0x26], 0x22 => [0x1b],
            0x28 => [0x36], 0x2d => [2], 0x35 => [2,0x13], 0x37 => [0x28,4,0x24],
            0x38 => [2,0x23,0x34,4], 0x39 => [2,4], 0x3c => [2,0x0e,0x3a],
            0x3e => [2,0x3b,0x49,0x3c,0x49,0x3d], 0x52 => [2,3], 0x56 => [0x47], 0x57 => [0x22],
            0x5e or 0x6e => [4], 0x65 => [0x26,0x4d,0x26], 0x6b => [4,4,0x4b,0x26],
            0x6c => [2,2], 0x6d => [0x40,2,4,2,4,4,0x2b,0x26], 0x6f => [0x17],
            0x70 => [2,2,4], 0x73 => [2,4,0x24,0x26,0x26,0x26,0x26,0x26],
            0x79 => [0x52,4,0x56,0x52,4],
            _ => throw new InvalidDataException($"尚未接入 EEX 指令 0x{op:X2}。")
        };
    }

    private static EexInstruction ReadInstruction(BinaryReader file)
    {
        int offset = checked((int)file.BaseStream.Position);
        int op = file.ReadUInt16();
        void Expect(int tag)
        {
            if (file.ReadUInt16() != tag) throw new InvalidDataException($"EEX 0x{offset:X} 参数类型不符。");
        }
        int[] Flags()
        {
            Expect(0x35);
            var flags = new int[file.ReadUInt16()];
            for (int i = 0; i < flags.Length; i++) flags[i] = file.ReadUInt16();
            return flags;
        }
        if (op == 5) return new(offset,op,Flags(),FlagsOff:Flags());
        if ((uint)op >= Schemas.Length) throw new InvalidDataException($"未知 EEX 指令 0x{op:X}（0x{offset:X}）。");
        int[] tags = Schemas[op];
        List<int>? indirect = null;
        var args = new int[tags.Length];
        string text = "";
        for (int i = 0; i < tags.Length; i++)
        {
            Expect(tags[i]);
            if (tags[i] == 5)
            {
                var bytes = new List<byte>();
                for (byte b = file.ReadByte(); b != 0; b = file.ReadByte()) bytes.Add(b);
                text = OriginalText.Gbk.GetString(bytes.ToArray());
            }
            else
            {
                args[i] = tags[i] == 4 ? file.ReadInt32() : file.ReadUInt16();
                if (tags[i] is 2 or 0x38 or 0x39 && args[i] is >= 0xefff and <= 0xfffe)
                    (indirect ??= []).Add(i);
            }
        }
        return new(offset,op,args,text,Indirect:indirect?.ToArray());
    }
}
