using System;
using System.IO;
using Wagang.Rules;

namespace Wagang.Original;

internal sealed class OfficerRecords
{
    private readonly NativeResources engine;
    private readonly OriginalData data;
    private readonly byte[] descriptions;
    private readonly string directory;
    internal readonly NativeResources ItemIcons, StrategyIcons;

    public OfficerRecords(OriginalData data, NativeResources engine)
    {
        this.data = data;
        directory = data.Directory;
        descriptions = File.ReadAllBytes(OriginalFiles.Resolve(directory, "Fhua.wa"));
        this.engine = engine;
        ItemIcons = new NativeResources(OriginalFiles.Resolve(directory, "Itemicon.dll"));
        StrategyIcons = new NativeResources(OriginalFiles.Resolve(directory, "Mgcicon.dll"));
    }

    private static string Decode(ReadOnlySpan<byte> chars)
    {
        return OriginalText.ReadField(chars).Replace("\r", "");
    }

    public string Text(int id) => Decode(descriptions.AsSpan(id * 200, 200));
    public static string BattleName(string directory,int map)
    {
        using var file = File.OpenRead(OriginalFiles.Resolve(directory,"Fhua.wa"));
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
    internal static int CriticalTextId(OriginalData data,int person,Func<int,int> roll)
    {
        var engine = data.Engine;
        for (int i=0; i<21; i++)
            if (engine.IntAt(0x48b230+i*4) == person)
                return 700+i;
        int group = data.People[person][0x10];
        return 721+3*group+roll(3);
    }

    public string ClassName(int cls) => engine.TextAt(engine.IntAt(0x48bea8 + cls * 4));
    public int ClassValue(int cls, int field) => data.Classes[cls][field];
    public string ItemName(int id) => Decode(data.Items[id][..17]);
    public bool FamilyCanEquip(int id,int family)
    {
        int type = data.Items[id][17];
        if (type < 18) return ClassValue(family < 13 ? family*3 : family+26,9+type) != 0;
        if (type is >= 63 and <= 80) return false;
        int restriction = data.Items[id][23];
        return restriction == 255 || restriction == family || (id == 76 && family is 8 or 9 or 18 or 24);
    }
    public int ItemIcon(int id) => data.Items[id][20];
    public bool IsTreasure(int id) => data.Items[id][17] < 18 && (data.Items[id][17] & 1) != 0;
    public string ItemKind(int id)
    {
        int type = data.Items[id][17];
        int kind = type < 18 ? type/2 : type is >= 63 and <= 80 ? 10 : 9;
        return engine.TextAt(engine.IntAt(0x48bc20+kind*4));
    }

    public string ItemUse(int id) => ItemEffectName(engine,data.Items[id][17]);

    internal static string ItemEffectName(NativeResources engine,int type)
    {
        int code = type-18;
        if (code < 0) return "";
        int table = code < 60 ? 0x48bc50+code*4 : 0x410f50+(code-63)*4;
        return engine.TextAt(engine.IntAt(table));
    }

    public string ItemMagnitude(int id,int? level) => ItemListEffect(id,level).Text;

    internal (string Text,int Type,int Value) ItemListEffect(int id,int? level)
    {
        var row = data.Items[id];
        int type = row[17];
        if (type < 18)
        {
            if (level is not int rank) return ("—",type,0);
            int value = CombatGear.ValueAtLevel(row,rank);
            return ($"+{value}",type,value);
        }
        string text = EffectMagnitude(type,row[21]);
        return (text,type,text == "--" ? 0 : row[21]);
    }

    // 0x462005 and 0x462174 fill the two effect lines in dialog 167.
    public string ItemPrimaryEffect(int id,int level)
    {
        var row = data.Items[id];
        int type = row[17];
        int statName = type switch
        {
            < 10 or 24 => 0x486ae0,
            < 14 or 25 => 0x486af0,
            < 18 or 26 => 0x486b00,
            _ => 0
        };
        if (statName == 0) return FormatEffect(type,row[21]);
        int value = type < 18 ? CombatGear.ValueAtLevel(row,level) : row[21];
        return $"{engine.TextAt(statName)} +{value}";
    }

    public string ItemSecondaryEffect(int id,int level)
    {
        if (!IsTreasure(id)) return "";
        var row = data.Items[id];
        return FormatEffect(row[18],CombatGear.SpecialValue(row,level));
    }

    private string FormatEffect(int type,int value)
    {
        string name = ItemEffectName(engine,type);
        string magnitude = EffectMagnitude(type,value);
        if (value == 0 || magnitude == "--") return name;
        return (value & 255) == 255 ? $"{name} ({magnitude})" : $"{name} {magnitude}";
    }

    private static string EffectMagnitude(int type,int value) => (type-18) switch
    {
        2 or 6 or 7 or 8 or 11 or 12 or 14 or 45 or 46 or >= 52 and <= 56 or 72 or 73 =>
            value == 255 ? "ALL" : value == 0 ? "--" : $"+{value}",
        9 or 10 or 13 or 21 or 27 or 34 or 35 or 37 or 70 => $"+{value}%",
        41 or 43 => $"-{value}%",
        _ => "--"
    };
    public int Price(int id) => data.Items[id][19] == 255 ? -1 : data.Items[id][19] * 100;
    public int StrategyIcon(int id) => data.Strategies[id][16];

    public byte[] Indexed(string file, int id, int limit)
    {
        using var stream = File.OpenRead(OriginalFiles.Resolve(directory, file));
        return StoredArchive.ReadEntry(stream, file, id, limit, true);
    }
}
