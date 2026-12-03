using System;
using System.IO;

namespace Wagang.Original;

internal sealed class OfficerRecords
{
    private readonly NativeResources engine;
    private readonly byte[] people, items, classes, descriptions, strategies;
    private readonly string directory;
    internal readonly NativeResources Faces, ItemIcons, StrategyIcons;

    public OfficerRecords(string directory, NativeResources engine)
    {
        this.directory = directory;
        string data = Path.Combine(directory, "data.wa");
        people = StoredArchive.ReadEntry(data, 0, 1024 * 32);
        items = StoredArchive.ReadEntry(data, 1, 104 * 25);
        classes = StoredArchive.ReadEntry(data, 3, 53 * 27);
        strategies = StoredArchive.ReadEntry(data, 5, 73 * 70);
        descriptions = File.ReadAllBytes(Path.Combine(directory, "Fhua.wa"));
        this.engine = engine;
        Faces = new NativeResources(Path.Combine(directory, "sge.wa"));
        ItemIcons = new NativeResources(Path.Combine(directory, "Itemicon.dll"));
        StrategyIcons = new NativeResources(Path.Combine(directory, "Mgcicon.dll"));
    }

    private static string Decode(ReadOnlySpan<byte> chars)
    {
        return OriginalText.ReadField(chars).Replace("\r", "");
    }

    public string Text(int id) => Decode(descriptions.AsSpan(id * 200, 200));
    public static string BattleName(string directory,int map)
    {
        using var file = File.OpenRead(Path.Combine(directory,"Fhua.wa"));
        file.Position = (250L+map)*200;
        Span<byte> record = stackalloc byte[200];
        file.ReadExactly(record);
        return Decode(record);
    }
    // 0x4075A7 resolves the runtime face before 0x4092A4 adds the large-bitmap base.
    // R_00 / S_00 start with the story portrait flags clear.
    public static int Portrait(int person, int stored, byte storyFlags = 0)
    {
        return person switch
        {
            0 => stored,
            1 when (storyFlags & 15) == 4 => 224,
            1 when (storyFlags & 128) == 0 => 223,
            35 when (storyFlags & 16) != 0 => 214,
            8 when (storyFlags & 32) != 0 => 226,
            4 when (storyFlags & 64) != 0 => 227,
            _ => stored + 7
        };
    }
    public string CriticalLine(int person)
    {
        for (int i=0; i<21; i++)
            if (engine.IntAt(0x48b230+i*4) == person)
                return Text(700+i).Replace("\\n","\n");
        int group = people[person*32+0x10];
        return Text(721+3*group+Random.Shared.Next(3)).Replace("\\n","\n");
    }

    public string ClassName(int cls) => engine.TextAt(engine.IntAt(0x48bea8 + cls * 4));
    public int ClassValue(int cls, int field) => classes[cls * 27 + field];
    public string ItemName(int id) => Decode(items.AsSpan(id * 25, 17));
    public bool FamilyCanEquip(int id,int family)
    {
        int type = items[id*25+17];
        if (type < 18) return ClassValue(family < 13 ? family*3 : family+26,9+type) != 0;
        if (type is >= 63 and <= 80) return false;
        int restriction = items[id*25+23];
        return restriction == 255 || restriction == family || (id == 76 && family is 8 or 9 or 18 or 24);
    }
    public int ItemIcon(int id) => items[id * 25 + 20];
    public string ItemKind(int id)
    {
        int type = items[id*25+17];
        int kind = type < 18 ? type/2 : type is >= 63 and <= 80 ? 10 : 9;
        return engine.TextAt(engine.IntAt(0x48bc20+kind*4));
    }

    public string ItemUse(int id)
    {
        int code = items[id*25+17]-18;
        if (code < 0) return "";
        int table = code < 60 ? 0x48bc50+code*4 : 0x410f50+(code-63)*4;
        return engine.TextAt(engine.IntAt(table));
    }

    public string ItemMagnitude(int id,int? level)
    {
        int code = items[id*25+17]-18, value = items[id*25+21];
        if (code < 0) return level.HasValue ? $"+{Math.Min(255,value+(level.Value-1)*items[id*25+23])}" : "—";
        return code switch
        {
            2 or 6 or 7 or 8 or 11 or 12 or 14 or 45 or 46 or >= 52 and <= 56 or 72 or 73 =>
                value == 255 ? "ALL" : value == 0 ? "--" : $"+{value}",
            9 or 10 or 13 or 21 or 27 or 34 or 35 or 37 or 70 => $"+{value}%",
            41 or 43 => $"-{value}%",
            _ => "--"
        };
    }
    public int Price(int id) => items[id * 25 + 19] == 255 ? -1 : items[id * 25 + 19] * 100;
    public int StrategyIcon(int id) => strategies[id * 70 + 16];

    public (string Name, string Text) Skill(int person)
    {
        // S_00 precedes the story assignments of the dynamic skill holders.
        for (int i = 0; i < 36; i++)
            if (engine.WordAt(0x4d3c4c + i * 2) == person)
            {
                int code = engine.ByteAt(0x4dc100 + person);
                return (engine.TextAt(engine.IntAt(0x4d8260 + i * 4)), code is >= 3 and < 0x36 ? Text(450 + code) : "");
            }
        return ("无", "");
    }

    public byte[] Indexed(string file, int id, int limit)
    {
        using var stream = File.OpenRead(Path.Combine(directory, file));
        return StoredArchive.ReadEntry(stream, file, id, limit, true);
    }

    public byte[]? DialogPattern(int skin) => DialogPattern(skin,[240]);

    public byte[]? DialogPattern(int skin,ReadOnlySpan<byte> channels)
    {
        if (skin >= 4) return null;
        byte[] pixels = Indexed("Ghai.wa", 8 + skin, 48 * 48);
        byte[] palette = Indexed("DeDe.WA", 0, 768);
        int Sum(int i) => palette[3*i] + palette[3*i+1] + palette[3*i+2];
        int reference = Sum(22);
        if (reference == 0) return null;
        var result = new byte[pixels.Length*channels.Length];
        for (int i=0;i<pixels.Length;i++)
        {
            int shade = Sum(pixels[i]);
            for (int c=0;c<channels.Length;c++)
                result[i*channels.Length+c] = (byte)Math.Min(255,channels[c]*shade/reference);
        }
        return result;
    }
}
