using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal enum OpeningPhase { Player, Friend, Enemy }
internal enum OpeningEffect { Defeat, TimeOver, TreasureLesson, TreasurePickup, Script }

// Keep unit records after retirement so HP checks can still read the original slot.
internal readonly record struct OpeningEventUnit(int PersonId, int X, int Y, int Side, int HitPoints, bool OnMap)
{
    public bool Active => OnMap && HitPoints > 0;
}

internal sealed record OpeningEvent(string Title, string Text, int Flag, OpeningEffect Effect,
    int ItemId = -1, EexSection? Script = null);

internal sealed class OpeningEvents
{
    private readonly OpeningEvent timeOver;
    private readonly OpeningEvent heroDefeat;
    private readonly OpeningEvent[] scripted;
    private readonly OpeningEvent tutorial;
    private readonly Arrival[] arrivals;
    private readonly int tutorialTurn;

    public OpeningEvent Introduction { get; }
    public string VictoryConditions { get; }
    public string Goal { get; }

    private OpeningEvents(BinaryReader script)
    {
        var intro = EexSection.Read(script,0,0,0,(_,title) => title == "初始化数据" ? EexSection.OpeningVariables : null)[0];
        Introduction = new(intro.Title,"",-1,OpeningEffect.Script,Script:intro);
        VictoryConditions = intro.Body.Single(i => i.Code == 0x19).Text;
        Goal = intro.Body.Single(i => i.Code == 0x1a).Text;
        // Time over uses the engine's own message (wagan.wa 0x44eec5).
        timeOver = new("战斗失败", "因为战斗时间过长，撤退。", -1, OpeningEffect.TimeOver);
        heroDefeat = ReadEvent(script, 0xc7d2, 0xc7f1, 0x16, 0xc816, OpeningEffect.Defeat);
        // These consecutive sections are polled in reverse file order.
        var sections = EexSection.Read(script,1,7,20,(index,title) => (index,title) switch
        {
            (8 or 19 or 20,"奖能力") => EexSection.ResultBonus,
            (14 or 16 or 18,"hpcur") => EexSection.DropsAtActionEnd,
            _ => null
        });
        scripted = Array.ConvertAll(sections, section =>
            new OpeningEvent(section.Title,"",-1,OpeningEffect.Script,Script:section));
        // The first tutorial line depends on which tile is free. The teaching segment runs before input.
        tutorial = ReadEvent(script, 0x3908, 0x3c97, 0x14, 0x3937, OpeningEffect.TreasureLesson);
        tutorialTurn = ReadWords(script, 0x3915, 0x3f, [4, 0x24])[0];
        arrivals =
        [
            ReadArrival(script, 0x387a, 0x3885, 0x38c9, 0x38f8),
            ReadArrival(script, 0x37f0, 0x37fb, 0x383f, 0x386a),
            ReadArrival(script, 0x3768, 0x3773, 0x37b7, 0x37e0),
            ReadArrival(script, 0x36e0, 0x36eb, 0x372f, 0x3758),
            ReadArrival(script, 0x3691, 0x369c, 0, 0x36d0, 0x36be)
        ];
    }

    public static OpeningEvents Load(string directory)
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        using var script = new BinaryReader(File.OpenRead(Path.Combine(directory, "S_00.wagan")), Encoding.GetEncoding(936));
        if (!script.ReadBytes(4).AsSpan().SequenceEqual("EEX\0"u8))
            throw new InvalidDataException("S_00.wagan 缺少 EEX 文件头。");
        return new OpeningEvents(script);
    }

    // Query one checkpoint. The engine tests the last eligible section first and polls again
    // after applying it.
    public OpeningEvent? Check(int turn, int currentLimit, OpeningPhase phase, IReadOnlyList<OpeningEventUnit> units, IReadOnlySet<int> flags)
    {
        if (turn > currentLimit)
            return timeOver;

        OpeningEventUnit? hero = Find(units, 0);
        bool Has(OpeningEvent openingEvent) => flags.Contains(openingEvent.Flag);

        if (hero is { OnMap: false } && !Has(heroDefeat))
            return heroDefeat;
        var checkpoint = new ScriptCheckpoint(turn,phase,units,flags);
        for (int index = scripted.Length-1; index >= 0; index--)
        {
            var candidate = scripted[index];
            if (Array.TrueForAll(candidate.Script!.Conditions,test => checkpoint.Matches(test)))
                return candidate;
        }
        if (turn == tutorialTurn && phase == OpeningPhase.Player && !Has(tutorial))
            return tutorial;
        foreach (Arrival arrival in arrivals)
        {
            if (Has(arrival.Event))
                continue;
            foreach (OpeningEventUnit unit in units)
                if (unit.Active && unit.Side < 2 && unit.X == arrival.X && unit.Y == arrival.Y)
                    return arrival.Event;
        }
        return null;
    }

    private static OpeningEventUnit? Find(IReadOnlyList<OpeningEventUnit> units, int person)
    {
        foreach (OpeningEventUnit unit in units)
            if (unit.PersonId == person)
                return unit;
        return null;
    }

    private static OpeningEvent ReadEvent(BinaryReader script, int titleOffset, int textOffset, int textOp,
        int flagOffset, OpeningEffect effect, int itemOffset = 0)
    {
        string title = ReadText(script, titleOffset, 2);
        string text = textOffset == 0 ? "" : ReadText(script, textOffset, textOp);
        int flag = ReadWords(script, flagOffset, 0x0b, [4])[0];
        int item = itemOffset == 0 ? -1 : ReadWords(script, itemOffset, 0x3d, [0x17])[0];
        return new OpeningEvent(title, text, flag, effect, item);
    }

    private static Arrival ReadArrival(BinaryReader script, int title, int condition, int message, int flag, int item = 0)
    {
        int[] enter = ReadWords(script, condition, 0x25, [2, 4, 4]);
        return new Arrival(enter[1], enter[2], ReadEvent(script, title, message, 0x69, flag, OpeningEffect.TreasurePickup, itemOffset: item));
    }

    private static string ReadText(BinaryReader script, int offset, int opcode)
    {
        script.BaseStream.Position = offset;
        ExpectWord(script, opcode);
        ExpectWord(script, 5);
        var text = new List<byte>();
        for (byte value = script.ReadByte(); value != 0; value = script.ReadByte())
            text.Add(value);
        return Encoding.GetEncoding(936).GetString(text.ToArray());
    }

    private static int[] ReadWords(BinaryReader script, int offset, int opcode, int[] tags)
    {
        script.BaseStream.Position = offset;
        ExpectWord(script, opcode);
        var values = new int[tags.Length];
        for (int i = 0; i < tags.Length; i++)
        {
            ExpectWord(script, tags[i]);
            values[i] = tags[i] == 4 ? script.ReadInt32() : script.ReadUInt16();
        }
        return values;
    }

    private static void ExpectWord(BinaryReader script, int word)
    {
        if (script.ReadUInt16() != word)
            throw new InvalidDataException($"S_00.wagan 的偏移 0x{script.BaseStream.Position - 2:X} 格式不符。");
    }

    private sealed record Arrival(int X, int Y, OpeningEvent Event);
}
