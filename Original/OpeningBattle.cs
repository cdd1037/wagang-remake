using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Wagang.Original;

internal sealed record OpeningUnit(
    int PersonId, string Name, int Sprite, int X, int Y, int Facing, int Side,
    int Movement, int Family, int ClassId, int AiMode, int Status,
    int Level, int InitialDamage, int Weapon, int Armor, bool Hidden = false,
    int TargetPerson = -1, int Accessory = -1, bool UniformTerrainCost = false, int Portrait = 0)
{
    public bool PlayerControlled => AiMode == 7;
}

// Snapshot at the first player phase of the shipped S_00, after the opening duel.
internal sealed record OpeningBattle(IReadOnlyList<OpeningUnit> Units, int TurnLimit, int MapId, int Music,
    int LeaderId, int FocusId, int Climate, int WeatherLevel, int EnemyLevelOffset)
{
    // wagan.wa 0x406950, then the side-dependent entry mapping at 0x43fc48.
    private static readonly byte[] ClassGraphics =
    [
        34, 35, 36, 0, 1, 2, 6, 7, 8, 3, 4, 5, 9, 10, 11, 18, 19, 20,
        12, 13, 14, 15, 16, 17, 21, 22, 23, 24, 25, 26, 27, 28, 29, 43,
        44, 45, 37, 38, 39, 33, 40, 32, 31, 30, 41, 46, 47, 48, 49, 42, 50, 51, 52
    ];

    // Deployment modes to runtime action modes, wagan.wa 0x48e380.
    internal static readonly byte[] AiModes = [3, 1, 2, 0, 0, 4, 4];

    public static OpeningBattle Load(string directory)
    {
        using var story = OpenScript(directory, "R_00.wagan");
        using var script = OpenScript(directory, "S_00.wagan");
        string data = Path.Combine(directory, "data.wa");
        // data.wa entries 0 and 3, parsed by wagan.wa 0x408be3 and 0x4093ef.
        byte[] people = StoredArchive.ReadEntry(data, 0, 1024 * 32);
        byte[] items = StoredArchive.ReadEntry(data, 1, 104 * 25);
        byte[] classes = StoredArchive.ReadEntry(data, 3, 53 * 27);
        byte[] overrides = File.ReadAllBytes(Path.Combine(directory, "person.wa"));
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding names = Encoding.GetEncoding(936);

        // This adapter reads selected instructions at verified offsets for the shipped scenario.
        // The omitted opening instructions handle dialogue, earlier moves, and presentation.
        int[] settings = ReadAt(script, 0x5d, 0x45, [0x26, 0x26, 4, 0x3e, 0x32, 2, 0x32, 2, 0x47, 0x22]);
        int[] playerJoin = ReadAt(story, 0x112, 0x3b, [2, 0x0e, 0x3e]);
        int[] playerEquip = ReadAt(story, 0x2216, 0x3e, [2, 0x3b, 0x49, 0x3c, 0x49, 0x3d]);
        int levelOffset = settings[3] <= 50 ? settings[3] : 50 - settings[3];
        int playerLevel = 1 + playerJoin[2]; // The opening story recruits the first member from an empty party.
        int[] spriteOverride = ReadAt(story, 0x51d48, 0x75, [2, 0x50]);
        overrides[spriteOverride[0]] = checked((byte)spriteOverride[1]);

        int[] playerEntry = ReadAt(script, 0x1631, 0x4b, [4, 4, 4, 0x2b, 0x26]);
        if (playerEntry[0] != 0)
            throw new InvalidDataException("S_00 的首战我军出场槽无效。");
        int player = playerJoin[0];
        var units = new Dictionary<int, Deployment>
        {
            [player] = new(playerEntry[1], playerEntry[2], playerEntry[3], 0, 7, playerEntry[4] != 0, playerLevel)
        };
        int battleLevel = Math.Max(1, playerLevel + levelOffset);
        ReadDeployments(script, units, false, battleLevel);
        ReadDeployments(script, units, true, battleLevel);
        units[player] = units[player] with { Weapon = playerEquip[1] - 2 };
        ReadEquipment(script, units, 0x17ec);
        ReadEquipment(script, units, 0x1806);
        Reveal(script, units, 0x1d15);
        Reveal(script, units, 0x1d25);
        Move(script, units, 0x2202);
        for (int offset = 0x261f; offset <= 0x26bf; offset += 0x20)
            Move(script, units, offset);
        Turn(script, units, 0x26df);

        // 0x4d applies confusion and poison to the soldiers before the duel.
        for (int offset = 0x2754; offset <= 0x28a8; offset += 0x44)
        {
            int[] effect = ReadAt(script, offset, 0x4d, [0x41, 2, 4, 4, 4, 4, 4, 3, 0x2f, 0x18, 0x30, 4, 4]);
            Deployment unit = units[effect[1]];
            units[effect[1]] = unit with { Status = effect[10], InitialDamage = effect[11] };
        }

        Move(script, units, 0x296b);
        int[] retreat = ReadAt(script, 0x2b6d, 0x53, [0x2c, 2, 4, 4, 4, 4, 3, 0x26]);
        units.Remove(retreat[1]);
        Turn(script, units, 0x2bc4);
        int focus = ReadAt(script, 0x2c9a, 0x5c, [2])[0];
        int mapId = ReadAt(script, 0x1822, 0x27, [0x2d, 0x0c, 0x1a, 0x1c, 0x15])[4];
        var result = new List<OpeningUnit>();
        foreach ((int pid, Deployment unit) in units)
        {
            ReadOnlySpan<byte> person = people.AsSpan(pid * 32, 32);
            ReadOnlySpan<byte> name = person[..13];
            int terminator = name.IndexOf((byte)0);
            int cls = person[0x1a];
            int family = cls <= 38 ? cls / 3 : cls - 26;
            int movement = classes[cls * 27];
            int accessory = unit.Accessory < 0 ? person[31] : unit.Accessory;
            // 虎类豹 makes eligible terrain cost one movement point (wagan.wa 0x4DB478).
            bool uniformTerrainCost = accessory != 0xff && items[accessory * 25 + 17] == 34;
            int graphic = overrides[pid] switch
            {
                0 => ClassGraphics[cls],
                <= 5 => 0x35 + 3 * (overrides[pid] - 1) + cls % 3,
                6 => cls < 0x28 ? 0x44 : 0x45,
                _ => overrides[pid] + 0x3f
            };
            int sprite = graphic < 43 ? graphic * 3 + unit.Side : graphic + 86;
            result.Add(new OpeningUnit(pid, names.GetString(terminator < 0 ? name : name[..terminator]),
                sprite, unit.X, unit.Y, unit.Facing, unit.Side, movement, family, cls, unit.AiMode, unit.Status,
                unit.Level, unit.InitialDamage, unit.Weapon, unit.Armor, unit.Hidden,
                unit.TargetPerson, accessory, uniformTerrainCost, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(person[13..])));
        }
        return new OpeningBattle(result.AsReadOnly(), settings[2], mapId, ReadAt(script,0x2c3f,0x24,[9])[0], settings[7], focus, settings[8], settings[9], levelOffset);
    }

    private static void ReadDeployments(BinaryReader script, Dictionary<int, Deployment> units, bool enemy, int battleLevel)
    {
        int[] tags = enemy
            ? [2, 0x26, 0x26, 4, 4, 0x2b, 0x3e, 0x45, 7, 2, 4, 4]
            : [2, 0x26, 4, 4, 0x2b, 0x3e, 0x45, 7, 2, 4, 4];
        script.BaseStream.Position = enemy ? 0x49b : 0x89;
        ExpectWord(script, enemy ? 0x47 : 0x46);
        int hiddenIndex = enemy ? 2 : 1;
        int count = enemy ? 80 : 20;
        for (int i = 0; i < count; i++)
        {
            int[] args = ReadArgs(script, tags);
            int pid = args[0];
            if (pid == 0xffff)
                continue;
            int ai = args[hiddenIndex + 6];
            int levelAdjustment = args[hiddenIndex + 4];
            int target = args[hiddenIndex + 7];
            units.Add(pid, new Deployment(args[hiddenIndex + 1], args[hiddenIndex + 2], args[hiddenIndex + 3],
                enemy ? 2 : 1, AiModes[ai == 0xffff ? 1 : ai], args[hiddenIndex] is not (0 or 0xffff),
                battleLevel + levelAdjustment, TargetPerson: target == 0xffff ? -1 : target));
        }
    }

    private static void ReadEquipment(BinaryReader script, Dictionary<int, Deployment> units, int offset)
    {
        int[] equipment = ReadAt(script, offset, 0x48, [2, 0x3b, 0x49, 0x3c, 0x49, 0x3d]);
        // Script equipment codes use a different origin for each slot (wagan.wa 0x407DEC).
        units[equipment[0]] = units[equipment[0]] with
        {
            Weapon = equipment[1] == 0 ? -1 : equipment[1] - 2,
            Armor = equipment[3] == 0 ? -1 : equipment[3] + 0x24,
            Accessory = equipment[5] == 0 ? -1 : equipment[5] + 0x33
        };
    }

    private static void Reveal(BinaryReader script, Dictionary<int, Deployment> units, int offset)
    {
        int[] args = ReadAt(script, offset, 0x4c, [0x40, 2, 4]);
        units[args[1]] = units[args[1]] with { Hidden = false };
    }

    private static void Move(BinaryReader script, Dictionary<int, Deployment> units, int offset)
    {
        int[] args = ReadAt(script, offset, 0x32, [0x40, 2, 4, 4, 4, 0x2b]);
        units[args[1]] = units[args[1]] with { X = args[3], Y = args[4], Facing = args[5] };
    }

    private static void Turn(BinaryReader script, Dictionary<int, Deployment> units, int offset)
    {
        int[] args = ReadAt(script, offset, 0x4f, [2, 2, 0x2b, 0x26, 0x26, 0x26]);
        Deployment unit = units[args[0]];
        int facing = args[2];
        if (args[1] != 0xffff)
        {
            Deployment target = units[args[1]];
            int dx = target.X - unit.X;
            int dy = target.Y - unit.Y;
            facing = Math.Abs(dx) < Math.Abs(dy) ? (dy < 0 ? 0 : 2) : (dx < 0 ? 3 : 1);
        }
        units[args[0]] = unit with { Facing = facing };
    }

    private static BinaryReader OpenScript(string directory, string name)
    {
        var reader = new BinaryReader(File.OpenRead(Path.Combine(directory, name)));
        if (reader.ReadBytes(4).AsSpan().SequenceEqual("EEX\0"u8))
            return reader;
        reader.Dispose();
        throw new InvalidDataException($"{name} 缺少 EEX 文件头。");
    }

    private static int[] ReadAt(BinaryReader script, int offset, int opcode, int[] tags)
    {
        script.BaseStream.Position = offset;
        ExpectWord(script, opcode);
        return ReadArgs(script, tags);
    }

    private static int[] ReadArgs(BinaryReader script, int[] tags)
    {
        var args = new int[tags.Length];
        for (int i = 0; i < tags.Length; i++)
        {
            if (tags[i] != 0)
                ExpectWord(script, tags[i]);
            args[i] = tags[i] == 4 ? script.ReadInt32() : script.ReadUInt16();
        }
        return args;
    }

    private static void ExpectWord(BinaryReader script, int word)
    {
        if (script.ReadUInt16() != word)
            throw new InvalidDataException($"首战剧本偏移 0x{script.BaseStream.Position - 2:x} 格式不符。");
    }

    private sealed record Deployment(int X, int Y, int Facing, int Side, int AiMode, bool Hidden, int Level,
        int Status = 0, int InitialDamage = 0, int Weapon = -1, int Armor = -1, int TargetPerson = -1,
        int Accessory = -1);
}
