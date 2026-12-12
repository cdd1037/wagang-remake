using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Wagang.Original;

// Version 5 numbered slots. The B filename prefixes the decimal slot with a literal zero.
internal sealed class OriginalSave
{
    internal readonly byte[] Main, Script, Extended, Tactical;
    internal readonly HashSet<int> Flags = [];
    internal readonly List<(byte Category,string Text)> Chronicle = [];
    internal readonly SortieMember[] Party;
    internal int Mode => Main[2];
    internal int Scenario => Main[0x3e];
    internal int Scene => Word(Script,0x2850);
    internal int SectionCount => Word(Script,0x2858);
    internal string Title => OriginalText.ReadField(Main.AsSpan(5,22));
    internal string Place => OriginalText.ReadField(Main.AsSpan(27,23));
    internal static int Word(ReadOnlySpan<byte> data,int at) => BinaryPrimitives.ReadUInt16LittleEndian(data[at..]);
    internal static int Integer(ReadOnlySpan<byte> data,int at) => BinaryPrimitives.ReadInt32LittleEndian(data[at..]);
    internal ReadOnlySpan<byte> Person(int id) => Main.AsSpan(0x14dc+37*id,37);
    internal ReadOnlySpan<byte> Unit(int slot) => Tactical.AsSpan(0x515+26*slot,26);

    internal static bool IsMainFile(string name) => name.Length == 9 &&
        name.StartsWith("SV",StringComparison.OrdinalIgnoreCase) && name.EndsWith("D.WAS",StringComparison.OrdinalIgnoreCase) &&
        char.IsAsciiDigit(name[2]) && char.IsAsciiDigit(name[3]);

    internal OriginalSave(string path)
    {
        string name = Path.GetFileName(path);
        if (!IsMainFile(name)) throw new InvalidDataException("原版主档文件名无效。");
        string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        byte[] Read(string file,int size)
        {
            string source = OriginalFiles.Resolve(folder,file);
            if (!File.Exists(source)) throw new InvalidDataException($"缺少同槽文件 {file}。");
            using var stream = File.OpenRead(source);
            if (stream.Length != size) throw new InvalidDataException($"{file} 长度不符，需要 {size} 字节。");
            var bytes = new byte[size];
            stream.ReadExactly(bytes);
            return bytes;
        }

        Main = Read(name,0xa8dc);
        if (Main[0] != 5 || Mode is < 2 or > 4 || Mode != Main[0x2da] || Main[3] != Scenario/2 ||
            Scenario is 0 or >= 200 || (Scenario % 2 == 1) != (Mode == 3))
            throw new InvalidDataException("仅支持原版第 5 版的城镇、战中和过关存档。");
        Script = Read(name[..4]+"E.WAS",0x285a);
        Extended = Read($"Sv0{int.Parse(name.AsSpan(2,2))}b.WAs",0x12000);
        ReadChronicle();
        // Outside battle the engine only updates a description in S. Old unit bytes can remain.
        Tactical = Mode == 3 ? Read(name[..4]+"S.WAS",0x1703) : [];
        if (Mode == 3 && (Tactical[0] != 5 || Tactical[1] != Person(0)[23] || Tactical[2] != Tactical[0x25]+1 ||
            Tactical[0x23] != Main[4] || OriginalText.ReadField(Tactical.AsSpan(5,30)) != OriginalText.ReadField(Script.AsSpan(0x6bd,30))))
            throw new InvalidDataException("战场快照与主档或剧本档不符，请检查同槽文件。");
        if (Word(Script,0x2854) != 0xffff || Word(Script,0x2856) != 0xffff ||
            Mode == 3 && Scene != 1 || Mode == 4 && Scene != 0)
            throw new InvalidDataException("暂不支持剧情执行到一半的挂起存档。");
        for (int id=0;id<2048;id++)
        {
            int value = Integer(Script,0x848+4*id);
            if (value is not (0 or 1)) throw new InvalidDataException($"原版旗标 {id} 无效。");
            if (value == 1) Flags.Add(id);
        }
        var party = new List<SortieMember>();
        for (int slot=0;slot<BattleSetup.PlayerSlots;slot++)
        {
            int id = Word(Script,slot*15);
            if (id == 65535) continue;
            if (id >= 1024 || party.Count != slot || party.Any(p => p.Person == id) || Person(id)[23] is < 1 or > 70)
                throw new InvalidDataException("原版出战名单无效。");
            party.Add(new(id,Person(id)[23]));
        }
        if (party.Count == 0) throw new InvalidDataException("原版出战名单为空。");
        Party = party.ToArray();
    }

    private void ReadChronicle()
    {
        // EV[4094] counts bytes including each '&' and category, excluding the final NUL.
        const int start = 0xb800;
        int length = Integer(Extended,0x1000+4*4094);
        if ((uint)length > Extended.Length-start)
            throw new InvalidDataException("原版历史情报长度无效。");
        var data = Extended.AsSpan(start,length);
        var gbk = (Encoding)OriginalText.Gbk.Clone();
        gbk.DecoderFallback = DecoderFallback.ExceptionFallback;
        while (!data.IsEmpty)
        {
            // The original checks the start of each entry against 0x56B800 before appending.
            if (length-data.Length >= 0x6000 || data.Length < 2 || data[0] != '&' || data[1] is 0 or 255)
                throw new InvalidDataException("原版历史情报条目无效。");
            int next = data[2..].IndexOf((byte)'&');
            int end = next < 0 ? data.Length : next+2;
            var text = data[2..end];
            if (text.Contains((byte)0)) throw new InvalidDataException("原版历史情报正文被截断。");
            try { Chronicle.Add((data[1],gbk.GetString(text))); }
            catch (DecoderFallbackException ex) { throw new InvalidDataException("原版历史情报编码无效。",ex); }
            data = data[end..];
        }
    }
}
