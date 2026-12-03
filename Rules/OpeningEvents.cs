using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Wagang.Rules;

internal enum OpeningPhase { Player, Friend, Enemy }
internal enum OpeningEffect { Notice, Retreat, Defeat, TimeOver, TreasureLesson, TreasurePickup,
    Ambush, EscapeOrder, Reinforcements, Breakthrough, CommanderDown, HeroEscaped }

// Keep unit records after retirement so HP checks can still read the original slot.
internal readonly record struct OpeningEventUnit(int PersonId, int X, int Y, int Side, int HitPoints, bool OnMap)
{
    public bool Active => OnMap && HitPoints > 0;
}

internal sealed record OpeningEvent(string Title, string Text, int Flag, OpeningEffect Effect,
    int PersonId = -1, int ItemId = -1);

internal sealed class OpeningEvents
{
    private readonly OpeningEvent timeOver;
    private readonly OpeningEvent heroDefeat;
    private readonly OpeningEvent gaoRetreat;
    private readonly OpeningEvent suRetreat;
    private readonly OpeningEvent maRetreat;
    private readonly OpeningEvent maEscape;
    private readonly OpeningEvent maPlansEscape;
    private readonly OpeningEvent maAdjacent;
    private readonly OpeningEvent gaoAdjacent;
    private readonly OpeningEvent ambush;
    private readonly OpeningEvent reinforcements;
    private readonly string reinforcementDialogueAfterSuRetreat;
    private readonly OpeningEvent tutorial;
    private readonly OpeningEvent breakthrough;
    private readonly OpeningEvent commanderDown;
    private readonly OpeningEvent heroEscaped;
    private readonly OpeningEvent shangAdjacent;
    private readonly int[] escapeArea;
    private readonly int breakthroughThreshold;
    private readonly Arrival[] arrivals;
    private readonly int[] ambushArea;
    private readonly int tutorialTurn;
    private readonly int escapeMinimum;
    private readonly Arrival maEscapeArrival;

    public string VictoryConditions { get; }
    public string Goal { get; }

    private OpeningEvents(BinaryReader script)
    {
        VictoryConditions = ReadText(script, 0x2c45, 0x19);
        Goal = ReadText(script, 0x2c89, 0x1a);
        // Time over uses the engine's own message (wagan.wa 0x44eec5).
        timeOver = new("战斗失败", "因为战斗时间过长，撤退。", -1, OpeningEffect.TimeOver, 0);
        heroDefeat = ReadEvent(script, 0xc7d2, 0xc7f1, 0x16, 0xc816, OpeningEffect.Defeat, 0);
        gaoRetreat = ReadEvent(script, 0x9368, 0xa09e, 0x14, 0xa14d, OpeningEffect.Retreat, 116, 0xa0f2);
        suRetreat = ReadEvent(script, 0x92b8, 0x9307, 0x14, 0x9358, OpeningEffect.Retreat, 35);
        maRetreat = ReadEvent(script, 0x84d1, 0x9207, 0x14, 0x929c, OpeningEffect.Retreat, 59, 0x9256);
        maEscape = ReadEvent(script, 0x8418, 0x8461, 0x14, 0x84c1, OpeningEffect.Retreat, 59);
        maPlansEscape = ReadEvent(script, 0x82cd, 0x8338, 0x14, 0x8408, OpeningEffect.EscapeOrder, 59);
        maAdjacent = ReadEvent(script, 0x821e, 0x8281, 0x14, 0x82bd, OpeningEffect.Notice, 59);
        gaoAdjacent = ReadEvent(script, 0x807e, 0x80e1, 0x14, 0x820e, OpeningEffect.Notice, 116);
        ambush = ReadEvent(script, 0x7dd8, 0x7e5a, 0x14, 0x7fc7, OpeningEffect.Ambush, 116);
        reinforcements = ReadEvent(script, 0x60ec, 0x6185, 0x14, 0x7dc8, OpeningEffect.Reinforcements, 42);
        breakthrough = ReadEvent(script,0x5cfa,0x5daa,0x14,0x5d4f,OpeningEffect.Breakthrough);
        commanderDown = ReadEvent(script,0xa2e1,0xb019,0x14,0xb0c9,OpeningEffect.CommanderDown,42);
        heroEscaped = ReadEvent(script,0xb0f9,0xb15e,0x14,0xbcb1,OpeningEffect.HeroEscaped,0);
        shangAdjacent = ReadEvent(script,0xa169,0xa1d0,0x14,0xa2d1,OpeningEffect.Notice,42);
        escapeArea = ReadWords(script,0xb10a,0x26,[2,4,4,4,4]);
        breakthroughThreshold = ReadWords(script,0x5d1f,0x41,[3,4])[1];
        reinforcementDialogueAfterSuRetreat = ReadText(script, 0x625e, 0x14);
        // The first tutorial line depends on which tile is free. The teaching segment runs before input.
        tutorial = ReadEvent(script, 0x3908, 0x3c97, 0x14, 0x3937, OpeningEffect.TreasureLesson);
        tutorialTurn = ReadWords(script, 0x3915, 0x3f, [4, 0x24])[0];
        ambushArea = ReadWords(script, 0x7deb, 0x26, [2, 4, 4, 4, 4]);
        escapeMinimum = ReadWords(script, 0x82e0, 0x41, [3, 4])[1];
        int[] escapeCell = ReadWords(script, 0x842b, 0x25, [2, 4, 4]);
        maEscapeArrival = new Arrival(escapeCell[1], escapeCell[2], maEscape);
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
        OpeningEventUnit? ma = Find(units, 59);
        OpeningEventUnit? gao = Find(units, 116);
        bool Has(OpeningEvent openingEvent) => flags.Contains(openingEvent.Flag);

        if (hero is { OnMap: false } && !Has(heroDefeat))
            return heroDefeat;
        var shang = Find(units,42);
        if (Has(reinforcements))
        {
            if (hero is { Active: true } h && h.X >= escapeArea[1] && h.X <= escapeArea[3]
                && h.Y >= escapeArea[2] && h.Y <= escapeArea[4]) return heroEscaped;
            if (shang is { HitPoints: 0 } && !Has(commanderDown)) return commanderDown;
            if (Adjacent(hero,shang) && !Has(shangAdjacent)) return shangAdjacent;
        }
        if (gao is { HitPoints: 0 } && !Has(gaoRetreat))
            return gaoRetreat;
        if (Find(units, 35) is { HitPoints: 0 } && !Has(suRetreat))
            return suRetreat;
        if (ma is { HitPoints: 0 } && !Has(maRetreat))
            return maRetreat;
        if (ma is { Active: true } fleeing && fleeing.X == maEscapeArrival.X && fleeing.Y == maEscapeArrival.Y
            && Has(maPlansEscape) && !Has(maEscape))
            return maEscape;
        if (phase == OpeningPhase.Enemy && Has(ambush) && !Has(maRetreat) && !Has(maPlansEscape))
        {
            int count = 0;
            foreach (OpeningEventUnit unit in units)
                if (unit.OnMap && unit.Side == 2)
                    count++;
            if (count < escapeMinimum)
                return maPlansEscape;
        }
        if (Adjacent(hero, ma) && !Has(maAdjacent))
            return maAdjacent;
        if (Adjacent(hero, gao) && !Has(gaoAdjacent))
            return gaoAdjacent;
        if (turn >= 1 && !Has(ambush) && !Has(maRetreat) && !Has(gaoRetreat))
            foreach (OpeningEventUnit unit in units)
                if (unit.Active && unit.Side < 2 && unit.X >= ambushArea[1] && unit.X <= ambushArea[3]
                    && unit.Y >= ambushArea[2] && unit.Y <= ambushArea[4])
                    return ambush;
        if (Has(maRetreat) && !Has(reinforcements))
            return Has(suRetreat) ? reinforcements with { Text = reinforcementDialogueAfterSuRetreat } : reinforcements;
        if (Has(reinforcements) && !Has(breakthrough) && !Has(commanderDown))
        {
            int enemies = 0;
            foreach (var u in units) if (u.OnMap && u.Side == 2) enemies++;
            if (enemies < breakthroughThreshold) return breakthrough;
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

    private static bool Adjacent(OpeningEventUnit? a, OpeningEventUnit? b) =>
        a is { Active: true } first && b is { Active: true } second
        && Math.Abs(first.X - second.X) <= 1 && Math.Abs(first.Y - second.Y) <= 1;

    private static OpeningEvent ReadEvent(BinaryReader script, int titleOffset, int textOffset, int textOp,
        int flagOffset, OpeningEffect effect, int person = -1, int itemOffset = 0)
    {
        string title = ReadText(script, titleOffset, 2);
        string text = textOffset == 0 ? "" : ReadText(script, textOffset, textOp);
        int flag = ReadWords(script, flagOffset, 0x0b, [4])[0];
        int item = itemOffset == 0 ? -1 : ReadWords(script, itemOffset, 0x3d, [0x17])[0];
        return new OpeningEvent(title, text, flag, effect, person, item);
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
