using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Wagang.Original;

// Child blocks are flattened once at load. SkipTo is the instruction after the
// child's END. Each run owns its cursor, including while a dialog is open.
internal sealed record EexInstruction(int Offset, int Code, int[] Args, string Text = "",
    int[]? FlagsOff = null, int SkipTo = -1, int JumpTo = -1);

internal sealed record EexSection(string Title, EexInstruction[] Conditions, EexInstruction[] Body)
{
    public static EexSection[] Read(BinaryReader file, int scene, int firstSection, int lastSection,
        Func<int,string,int?> nativeRoutine)
    {
        var stream = file.BaseStream;
        stream.Position = 0;
        // The local release uses EEX 1.2 with an empty extension list.
        if (!file.ReadBytes(4).AsSpan().SequenceEqual("EEX\0"u8) || file.ReadUInt16() != 0x0201
            || file.ReadInt32() != 0) throw new InvalidDataException("不支持的 EEX 文件头。");
        long table = stream.Position;
        int first = file.ReadInt32();
        if (first <= table || first > stream.Length || (first-table)%4 != 0 ||
            scene < 0 || scene >= (first-table)/4) throw new InvalidDataException("EEX 场景索引无效。");
        stream.Position = table + scene*4;
        int start = file.ReadInt32();
        long end = stream.Position < first ? file.ReadInt32() : stream.Length;
        if (start < first || end > stream.Length || end <= start) throw new InvalidDataException("EEX 场景范围无效。");
        stream.Position = start;
        int count = file.ReadUInt16();
        if (firstSection < 0 || lastSection >= count || firstSection > lastSection)
            throw new InvalidDataException("EEX 事件索引无效。");
        var sections = new List<EexSection>();
        for (int index = 0; index <= lastSection; index++)
        {
            long sectionEnd = BlockEnd(file, end);
            if (index >= firstSection)
            {
                var conditions = new List<EexInstruction>();
                while (stream.Position < sectionEnd)
                {
                    var test = ReadInstruction(file);
                    if (test.Code == 0) break;
                    conditions.Add(test);
                }
                if (BlockEnd(file, sectionEnd) != sectionEnd)
                    throw new InvalidDataException("EEX 事件长度不符。");
                var body = new List<EexInstruction>();
                ReadBlock(file, sectionEnd, body, title => nativeRoutine(index,title));
                for (int j = 0; j < body.Count; j++)
                {
                    var jump = body[j];
                    if (jump.Code != 0x76) continue;
                    int target = body.FindIndex(j+1,op => op.Offset == jump.Offset+8L+jump.Args[0]);
                    if (target < 0) throw new InvalidDataException($"EEX 0x{jump.Offset:X} 跳转目标无效。");
                    body[j] = jump with { JumpTo = target };
                }
                sections.Add(new(conditions.FirstOrDefault(i => i.Code == 2)?.Text ?? "",
                    conditions.ToArray(), body.ToArray()));
            }
            stream.Position = sectionEnd;
        }
        return sections.ToArray();
    }

    private static long BlockEnd(BinaryReader file, long parentEnd)
    {
        int length = file.ReadUInt16();
        long end = file.BaseStream.Position + length;
        if (length < 2 || end > parentEnd) throw new InvalidDataException("EEX 指令块长度无效。");
        return end;
    }

    // Local routines implemented by battle rules instead of emulating native memory pointers.
    public const int ResultBonus = 0x100, DropsAtActionEnd = 0x101, OpeningVariables = 0x102, TreasureTerrain = 0x103;
    private static void ReadBlock(BinaryReader file, long end, List<EexInstruction> body, Func<string,int?> nativeRoutine)
    {
        while (file.BaseStream.Position < end)
        {
            var instruction = ReadInstruction(file);
            if (instruction.Code == 0 && file.BaseStream.Position == end) return;
            if (instruction.Code == 0) break;
            if (instruction.Code != 1)
            {
                body.Add(instruction);
                continue;
            }
            var condition = ReadInstruction(file);
            long childEnd = BlockEnd(file,end);
            if (condition.Code == 2 && nativeRoutine(condition.Text) is int routine)
            {
                if (routine == TreasureTerrain)
                {
                    // The coordinate routine reads the existing tile via native pointers and keeps its terrain.
                    // Keep the actual patch instruction and its coordinates for the map overlay.
                    var terrain = new List<EexInstruction>();
                    ReadBlock(file,childEnd,terrain,_ => null);
                    body.Add(terrain.Single(i => i.Code == 0x58));
                }
                else body.Add(new(condition.Offset,routine,[]));
                file.BaseStream.Position = childEnd;
                continue;
            }
            int branch = body.Count;
            body.Add(condition);
            ReadBlock(file,childEnd,body,nativeRoutine);
            body[branch] = condition with { SkipTo = body.Count };
        }
        throw new InvalidDataException($"EEX 指令块在 0x{end:X} 缺少结束指令。");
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
        int[] tags = op switch
        {
            0 or 1 or 0x0a or 0x1e or 0x2f or 0x0c or 0x0d or 0x0e or 0x43 or 0x1c or 0x1d or 0x42 or 0x44 or 0x49 or 0x51 or 0x5a or 0x5f or 0x61 => [],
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
            _ => throw new InvalidDataException($"尚未接入 EEX 指令 0x{op:X2}（0x{offset:X}）。")
        };
        var args = new int[tags.Length];
        string text = "";
        for (int i = 0; i < tags.Length; i++)
        {
            Expect(tags[i]);
            if (tags[i] == 5)
            {
                var bytes = new List<byte>();
                for (byte b = file.ReadByte(); b != 0; b = file.ReadByte()) bytes.Add(b);
                text = Encoding.GetEncoding(936).GetString(bytes.ToArray());
            }
            else args[i] = tags[i] == 4 ? file.ReadInt32() : file.ReadUInt16();
        }
        return new(offset,op,args,text);
    }
}
