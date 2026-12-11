using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Wagang.Original;

internal readonly record struct SortieMember(int Person,int Level);

internal sealed record DeployedUnit(
    int PersonId, string Name, int Sprite, int X, int Y, int Facing, int Side,
    int Movement, int Family, int ClassId, int AiMode,
    int Level, int Weapon, int Armor, bool Hidden = false,
    int TargetPerson = -1, int Accessory = -1, int Portrait = 0, int Slot = 0, int SpriteOverride = 0,
    (int X,int Y)? Destination = null, bool DuplicatePerson = false)
{
    public bool PlayerControlled => AiMode == 7;
    internal int BattleId => DuplicatePerson ? 1024+Slot : PersonId;
}

// Deployment before the first scripted appearance. The event interpreter moves these units.
internal sealed record BattleSetup(IReadOnlyList<DeployedUnit> Units, int TurnLimit, int MapId,
    int LeaderId, int BossId, int FocusId, int Climate, int WeatherLevel, int EnemyLevelOffset)
{
    internal const int PlayerSlots = 15;
    // wagan.wa 0x406950, then the side-dependent entry mapping at 0x43fc48.
    private static readonly byte[] ClassGraphics =
    [
        34, 35, 36, 0, 1, 2, 6, 7, 8, 3, 4, 5, 9, 10, 11, 18, 19, 20,
        12, 13, 14, 15, 16, 17, 21, 22, 23, 24, 25, 26, 27, 28, 29, 43,
        44, 45, 37, 38, 39, 33, 40, 32, 31, 30, 41, 46, 47, 48, 49, 42, 50, 51, 52
    ];

    // Deployment modes to runtime action modes, wagan.wa 0x48e380.
    internal static readonly byte[] AiModes = [3, 1, 2, 0, 0, 4, 4];

    internal static bool IsDeployment(int code) => code is 0x27 or 0x45 or 0x46 or 0x47 or 0x48 or 0x4a or 0x4b;

    internal static bool CanReadDeployment(EexSection intro)
    {
        // Deployment is built before playback and rebuilt on load. Both must read the same layout.
        var body = intro.Body;
        int conditionalEnd = 0;
        var slots = new HashSet<int>();
        var single = new HashSet<int>();
        for (int k = 0; k < body.Length; k++)
        {
            var op = body[k];
            if (op.SkipTo > k && op.Code != 2) conditionalEnd = Math.Max(conditionalEnd,op.SkipTo);
            if (!IsDeployment(op.Code)) continue;
            if (k < conditionalEnd || op.Indirect != null) return false;
            if (op.Code == 0x4b)
            {
                if ((uint)op.Args[0] >= PlayerSlots || !slots.Add(op.Args[0])) return false;
            }
            else if (op.Code is not (0x46 or 0x47 or 0x48) && !single.Add(op.Code)) return false;
            if (op.Code == 0x27 && op.Args[0] != 3) return false;
        }
        if (!single.Contains(0x27) || !single.Contains(0x45) || !slots.Contains(0) || slots.Max() != slots.Count-1) return false;
        var persons = new HashSet<int>();
        return RosterRows(intro,false).Concat(RosterRows(intro,true)).All(row => (uint)row[0] < 1024 && persons.Add(row[0]));
    }

    public static BattleSetup Load(OriginalData data,EexSection intro,SortieMember[] party,int? initialFocus = null,
        int scenarioNumber = 1)
    {
        int[] Args(int op) => intro.Body.First(i => i.Code == op).Args;
        var overrides = data.SpriteOverrides;

        int[] settings = Args(0x45);
        int levelOffset = settings[3] == 65535 ? 0 : settings[3] <= 50 ? settings[3] : 50-settings[3];
        var units = new List<(int Person,Deployment Record)>();
        int openingWeapon = -1;
        if (party.Length == 0)
        {
            using var story = OpenScript(data.Directory,"R_00.wagan");
            int[] join = ReadAt(story,0x112,0x3b,[2,0x0e,0x3e]);
            int[] equipment = ReadAt(story,0x2216,0x3e,[2,0x3b,0x49,0x3c,0x49,0x3d]);
            int[] sprite = ReadAt(story,0x51d48,0x75,[2,0x50]);
            var openingOverrides = overrides.ToArray();
            openingOverrides[sprite[0]] = checked((byte)sprite[1]);
            overrides = openingOverrides;
            party = [new(join[0],1+join[2])];
            openingWeapon = equipment[1]-2;
        }
        int mapId = Args(0x27)[4];
        var positions = intro.Body.Where(i => i.Code == 0x4b).ToDictionary(i => i.Args[0],i => i.Args);
        int playerCount = Math.Min(party.Length,PlayerSlots);
        ScenarioCorrections.CompletePlayerDeployment(scenarioNumber,mapId,playerCount,positions);
        for (int k = 0; k < playerCount; k++)
        {
            if (!positions.TryGetValue(k,out var entry)) throw new InvalidDataException($"未找到出战槽 {k} 的部署位置。");
            units.Add((party[k].Person,new(entry[1],entry[2],entry[3],0,7,entry[4] == 1,
                party[k].Level,Weapon:k == 0 ? openingWeapon : -1,Slot:k)));
        }
        var levels = party.Select(member => member.Level).Order().ToArray();
        int cut = levels.Length/4;
        int battleLevel = Math.Max(1,levels.Skip(cut).Take(levels.Length-2*cut).Sum()/(levels.Length-2*cut)+levelOffset);
        ReadDeployments(intro,units,false,battleLevel);
        ReadDeployments(intro,units,true,battleLevel);
        int focus = initialFocus ?? intro.Body.FirstOrDefault(i => i.Code == 0x5c)?.Args[0] ?? party[0].Person;
        var knownPeople = units.Select(u => u.Person).ToHashSet();
        if (!knownPeople.Contains(focus)) focus = party[0].Person;
        var result = new List<DeployedUnit>();
        var assigned = new HashSet<int>();
        foreach ((int pid, Deployment unit) in units)
        {
            ReadOnlySpan<byte> person = data.People[pid];
            ReadOnlySpan<byte> name = person[..13];
            int cls = person[0x1a];
            if (cls < 39 && unit.Promotion > 0) cls += unit.Level >= 40 && unit.Promotion == 2 ? 2 : unit.Level >= 20 ? 1 : 0;
            int family = cls <= 38 ? cls / 3 : cls - 26;
            int movement = data.Classes[cls][0];
            int accessory = unit.Accessory < 0 ? person[31] : unit.Accessory;
            int sprite = BattleSprite(cls,unit.Side,overrides[pid]);
            // SetAI refuses party members, including members deployed in an allied guest slot.
            bool acceptsOrder = unit.Slot >= PlayerSlots && person[17] != 0;
            int mode = unit.Slot < PlayerSlots ? 7 : acceptsOrder ? unit.AiMode : 0;
            int target = acceptsOrder && knownPeople.Contains(unit.TargetPerson) ? unit.TargetPerson : -1;
            result.Add(new DeployedUnit(pid, OriginalText.ReadField(name),
                sprite, unit.X, unit.Y, unit.Facing, unit.Side, movement, family, cls, mode,
                unit.Level, unit.Weapon, unit.Armor, unit.Hidden,
                target, accessory, System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(person[13..]),unit.Slot,overrides[pid],
                acceptsOrder ? unit.Destination : null,DuplicatePerson:!assigned.Add(pid)));
        }
        return new BattleSetup(result.AsReadOnly(),(byte)settings[2],mapId,settings[7],settings[5],focus,
            settings[8] == 65535 ? 0 : settings[8],settings[9] == 65535 ? 1 : settings[9],levelOffset);
    }

    internal static int BattleSprite(int cls,int side,int spriteOverride)
    {
        int graphic = spriteOverride switch
        {
            0 => ClassGraphics[cls],
            <= 5 => 0x35 + 3*(spriteOverride-1) + cls%3,
            6 => cls < 0x28 ? 0x44 : 0x45,
            _ => spriteOverride+0x3f
        };
        return graphic < 43 ? graphic*3+Math.Min(side,2) : graphic+86;
    }

    private static IEnumerable<ArraySegment<int>> RosterRows(EexSection intro,bool enemy)
    {
        int stride = enemy ? 12 : 11;
        var rows = new ArraySegment<int>[enemy ? 80 : 20];
        foreach (var op in intro.Body.Where(i => i.Code == (enemy ? 0x47 : 0x46)))
            for (int k = 0; k < rows.Length; k++)
            {
                int offset = k*stride;
                // A blank entry leaves that deployment slot untouched by this instruction.
                if (op.Args[offset] != 65535) rows[k] = new(op.Args,offset,stride);
            }
        return rows.Where(row => row.Count != 0);
    }

    private static void ReadDeployments(EexSection intro,List<(int Person,Deployment Record)> units,bool enemy,int battleLevel)
    {
        int hiddenIndex = enemy ? 2 : 1;
        int slot = enemy ? 35 : 15;
        foreach (var args in RosterRows(intro,enemy))
        {
            int pid = args[0];
            if ((uint)pid >= 1024) throw new InvalidDataException($"部署中的人物编号 {pid} 越界。");
            int ai = args[hiddenIndex + 6];
            int levelAdjustment = args[hiddenIndex + 4];
            int target = args[hiddenIndex + 7];
            int promotion = args[hiddenIndex+5] == 65535 ? 2 : args[hiddenIndex+5];
            int level = levelAdjustment switch { 65535 => battleLevel, <= 50 => battleLevel+levelAdjustment,
                _ => battleLevel-(levelAdjustment-50) };
            int facing = args[hiddenIndex+3] <= 3 ? args[hiddenIndex+3] : 2;
            units.Add((pid, new Deployment(args[hiddenIndex + 1], args[hiddenIndex + 2], facing,
                enemy ? (args[1] is 0 or 65535 ? 2 : 3) : 1, AiModes[ai == 0xffff ? 1 : ai], args[hiddenIndex] is not (0 or 0xffff),
                Math.Clamp(level,1,70), TargetPerson: ai is 3 or 5 ? target : -1, Slot:slot++,
                Promotion:promotion,Destination: ai is 4 or 6 ? ((byte)args[hiddenIndex+8],(byte)args[hiddenIndex+9]) : null)));
        }
    }

    private static BinaryReader OpenScript(string directory, string name)
    {
        var reader = new BinaryReader(File.OpenRead(OriginalFiles.Resolve(directory, name)));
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
            throw new InvalidDataException($"战场剧本偏移 0x{script.BaseStream.Position - 2:x} 格式不符。");
    }

    private sealed record Deployment(int X, int Y, int Facing, int Side, int AiMode, bool Hidden, int Level,
        int Weapon = -1, int Armor = -1, int TargetPerson = -1,
        int Accessory = -1, int Slot = 0, int Promotion = 0,(int X,int Y)? Destination = null);
}
