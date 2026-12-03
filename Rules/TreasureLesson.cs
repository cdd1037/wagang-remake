using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Wagang.Original;

namespace Wagang.Rules;

internal readonly record struct TreasureCell(int X, int Y, int Patch);
internal sealed record TreasureReward(string Text, int Amount, int Variable = -1, int ItemId = -1);
internal sealed record TreasurePickup(int Flag, TreasureCell Cell, TreasureReward Reward);
internal sealed record TreasureLessonPlan(TreasureCell? Discovery, IReadOnlyList<string> Pages,
    IReadOnlyList<TreasureCell> Revealed, TreasureReward Reward, int Flag, int HeroFacing, int? AllyFacing);

// S_00 scene 1, section 6. The lesson always runs in round two and has no choice prompt.
internal sealed class TreasureLesson
{
    private readonly TreasureCell[] candidates;
    private readonly TreasureCell[] revealed;
    private readonly TreasurePickup[] pickups;
    private readonly string discoveryDialogue;
    private readonly string lessonDialogue;
    private readonly TreasureReward reward;
    private readonly int flag;
    private readonly int heroFacing;
    private readonly int allyFacing;

    private TreasureLesson(BinaryReader script, string directory)
    {
        candidates =
        [
            ReadCell(script, 0x3c3f), ReadCell(script, 0x3fd4), ReadCell(script, 0x4369),
            ReadCell(script, 0x46fe), ReadCell(script, 0x4a93), ReadCell(script, 0x4e28)
        ];
        discoveryDialogue = ReadText(script, 0x3c97, 0x14);
        lessonDialogue = ReadText(script, 0x4f73, 0x14);
        reward = ReadReward(script, 0x4ec1, 0x4ed6);
        flag = ReadFlag(script, 0x3937);
        allyFacing = ReadArgs(script, 0x50db, 0x4f, [2, 2, 0x2b])[2];
        heroFacing = ReadArgs(script, 0x50f5, 0x4f, [2, 2, 0x2b])[2];
        revealed =
        [
            ReadCell(script, 0x5410), ReadCell(script, 0x56f6), ReadCell(script, 0x59da), ReadCell(script, 0x5cbe)
        ];
        int dugItem = ReadArgs(script, 0x36be, 0x3d, [0x17])[0];
        int[] dugAt = ReadArgs(script, 0x369c, 0x25, [2, 4, 4]);
        byte[] items = StoredArchive.ReadEntry(Path.Combine(directory, "data.wa"), 1, 104 * 25);
        ReadOnlySpan<byte> itemName = items.AsSpan(dugItem * 25, 17);
        int zero = itemName.IndexOf((byte)0);
        string name = Encoding.GetEncoding(936).GetString(zero < 0 ? itemName : itemName[..zero]);
        pickups =
        [
            new(ReadFlag(script, 0x36d0), new TreasureCell(dugAt[1], dugAt[2], -1),
                new TreasureReward($"得到了{name}！", 1, ItemId: dugItem)),
            new(ReadFlag(script, 0x3758), ReadCell(script, 0x370d), ReadReward(script, 0x372f, 0x373e)),
            new(ReadFlag(script, 0x37e0), ReadCell(script, 0x3795), ReadReward(script, 0x37b7, 0x37c6)),
            new(ReadFlag(script, 0x386a), ReadCell(script, 0x381d), ReadReward(script, 0x383f, 0x3850)),
            new(ReadFlag(script, 0x38f8), ReadCell(script, 0x38a7), ReadReward(script, 0x38c9, 0x38de))
        ];
    }

    public static TreasureLesson Load(string directory)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var script = new BinaryReader(File.OpenRead(Path.Combine(directory, "S_00.wagan")));
        if (!script.ReadBytes(4).AsSpan().SequenceEqual("EEX\0"u8))
            throw new InvalidDataException("S_00.wagan 缺少 EEX 文件头。");
        return new TreasureLesson(script, directory);
    }

    public TreasureLessonPlan Plan(IReadOnlyList<OpeningEventUnit> units, IReadOnlySet<int> flags)
    {
        TreasureCell? discovery = null;
        foreach (TreasureCell cell in candidates)
        {
            bool occupied = false;
            foreach (OpeningEventUnit unit in units)
                if (unit.OnMap && unit.X == cell.X && unit.Y == cell.Y)
                {
                    occupied = true;
                    break;
                }
            if (!occupied)
            {
                discovery = cell;
                break;
            }
        }

        // Pages contain the original speaker markers and line breaks. Reward comes after the
        // optional discovery line, before Su Lie's explanation. The overlay retains the terrain.
        var pages = new List<string>();
        if (discovery.HasValue)
            pages.Add(discoveryDialogue);
        pages.Add(reward.Text);
        pages.Add(lessonDialogue);
        var markers = new List<TreasureCell>();
        if (!flags.Contains(pickups[1].Flag))
            markers.Add(revealed[0]);
        for (int i = 1; i < revealed.Length; i++)
            markers.Add(revealed[i]);
        int? suFacing = null;
        foreach (OpeningEventUnit unit in units)
            if (unit.PersonId == 35 && unit.OnMap)
            {
                suFacing = allyFacing;
                break;
            }
        return new TreasureLessonPlan(discovery, pages.AsReadOnly(), markers.AsReadOnly(),
            reward, flag, heroFacing, suFacing);
    }

    public TreasurePickup? FindTreasure(int flag)
    {
        foreach (TreasurePickup pickup in pickups)
            if (pickup.Flag == flag)
                return pickup;
        return null;
    }

    private static int ReadFlag(BinaryReader script, int offset) => ReadArgs(script, offset, 0x0b, [4])[0];

    private static TreasureCell ReadCell(BinaryReader script, int offset)
    {
        int[] args = ReadArgs(script, offset, 0x58, [0x42, 0x43, 0x44, 4, 4]);
        return new TreasureCell(args[3], args[4], args[0]);
    }

    private static TreasureReward ReadReward(BinaryReader script, int textOffset, int variableOffset)
    {
        int[] args = ReadArgs(script, variableOffset, 0x77, [0x51, 4, 0x53, 0x52, 4]);
        if (args[0] != 2 || args[2] != 0 || args[3] != 0)
            throw new InvalidDataException("S_00 的秘宝记数格式不符。");
        return new TreasureReward(ReadText(script, textOffset, 0x69), args[4], args[1]);
    }

    private static int[] ReadArgs(BinaryReader script, int offset, int opcode, int[] tags)
    {
        script.BaseStream.Position = offset;
        ExpectWord(script, opcode);
        var args = new int[tags.Length];
        for (int i = 0; i < tags.Length; i++)
        {
            ExpectWord(script, tags[i]);
            args[i] = tags[i] == 4 ? script.ReadInt32() : script.ReadUInt16();
        }
        return args;
    }

    private static string ReadText(BinaryReader script, int offset, int opcode)
    {
        script.BaseStream.Position = offset;
        ExpectWord(script, opcode);
        ExpectWord(script, 5);
        var bytes = new List<byte>();
        for (byte value = script.ReadByte(); value != 0; value = script.ReadByte())
            bytes.Add(value);
        return Encoding.GetEncoding(936).GetString(bytes.ToArray());
    }

    private static void ExpectWord(BinaryReader script, int word)
    {
        if (script.ReadUInt16() != word)
            throw new InvalidDataException($"S_00.wagan 的秘藏教学偏移 0x{script.BaseStream.Position - 2:X} 格式不符。");
    }
}
