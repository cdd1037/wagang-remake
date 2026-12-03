using System;
using System.Buffers.Binary;
using System.IO;
using System.Text;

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
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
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
        int end = chars.IndexOf((byte)0);
        return Encoding.GetEncoding(936).GetString(end < 0 ? chars : chars[..end]).Replace("\r", "");
    }

    public string Text(int id) => Decode(descriptions.AsSpan(id * 200, 200));
    // 0x4075A7 resolves the runtime face before 0x4092A4 adds the large-bitmap base.
    // R_00 / S_00 start with the story portrait flags clear.
    public int Portrait(int person, byte storyFlags = 0)
    {
        int stored = BinaryPrimitives.ReadUInt16LittleEndian(people.AsSpan(person * 32 + 13));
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
    public int ItemIcon(int id) => items[id * 25 + 20];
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

    public byte[]? DialogPattern()
    {
        int skin = 2;
        string path = Path.Combine(directory, "savedata", "Niuniu.wa");
        if (File.Exists(path))
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 0x6b) { stream.Position = 0x6b; skin = stream.ReadByte(); }
        }
        if (skin >= 4) return null;
        byte[] pixels = Indexed("Ghai.wa", 8 + skin, 48 * 48);
        byte[] palette = Indexed("DeDe.WA", 0, 768);
        int Sum(int i) => palette[3*i] + palette[3*i+1] + palette[3*i+2];
        int reference = Sum(22);
        if (reference == 0) return null;
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = (byte)Math.Min(255, 240 * Sum(pixels[i]) / reference);
        return pixels;
    }
}
