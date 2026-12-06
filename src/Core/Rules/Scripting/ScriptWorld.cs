using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed partial class ScriptWorld
{
    internal const int ScenarioCounter = 0x4b0777;
    internal bool TownInteractionEnabled => (ushort)values.GetValueOrDefault(0x4b0772) != 0;
    internal void SetInteraction(int value) => values[0x4b0772] = (ushort)value;
    internal const int AttackSlots = 0x4927f0, HelperAttackSlots = 0x4cf330;
    internal const int ReactivationUsed = 0x55af00;
    internal const int ReorderAi = 0x4b420c;
    internal const int ActingPerson = 0x4b5df0, CombatPerson = 0x4b5df4;
    private const int GoldAddress = 0x4b077c;
    private const int Units = 0x4b2c50, MapBuffer = 0x02000000;
    private readonly CampaignSession battle;
    private readonly Dictionary<int,int> values;
    private readonly byte[] sprites;
    private readonly BattleActor?[] slots;
    private readonly int[] graphics;
    private readonly NativeResources native;
    private readonly Dictionary<string,int> speakers;
    internal string PersonName(int person)
    {
        var bytes = battle.Data.People[person][..13];
        return OriginalText.ReadField(bytes);
    }
    internal string PersonDisplayName(int person) => string.Concat(PersonName(person).Where(c => !char.IsAsciiDigit(c)));
    internal int Speaker(string name) => speakers.GetValueOrDefault(name,-1);
    internal string ItemTypeName(int type) => OfficerRecords.ItemEffectName(native,type);
    internal void SetPortraitFlags(int value)
    {
        int flags = values.GetValueOrDefault(0x4b0781) & 0xf0;
        values[0x4b0781] = (byte)value == 255 ? flags & 0xe0 : (byte)(flags | value);
    }

    internal void CopyPerson(int source,int destination)
    {
        if ((uint)source >= 1024 || (uint)destination >= 1024 || source == destination) return;
        // 0x410c3e copies stats, counters, class, level and gear, leaving identity and face intact.
        for (int field = 2; field <= 26; field++)
            if (field != 16) SetField(destination,field,Field(source,field)!.Value);
    }

    internal int Portrait(int person) =>
        OfficerRecords.Portrait(person,Field(person,1) ?? 0,(byte)values.GetValueOrDefault(0x4b0781));
    private readonly Dictionary<(int Person,int Field),int>? pending;
    internal bool InStory => pending != null;
    internal int Gold { get => pending == null ? battle.Gold : storyGold; set { if (pending == null) battle.SetScriptGold(value); else storyGold = Math.Clamp(value,0,9999999); } }
    private int storyGold;
    internal PartyInventory Inventory { get; } = new();
    internal ScriptTables Tables { get; }
    internal SpiritState Spirit => Tables.Spirit;
    internal EexMemory Memory { get; }

    internal ScriptWorld(CampaignSession battle,Dictionary<int,int> values,NativeResources engine,ScriptTables tables)
    {
        this.battle = battle;
        this.values = values;
        native = engine;
        sprites = File.ReadAllBytes(OriginalFiles.Resolve(battle.Data.Directory,"person.wa"));
        Tables = tables;
        speakers = [];
        for (int i = 0; i < battle.Data.People.Count; i++)
            if (battle.Data.People[i][0] != 0) speakers.TryAdd(PersonName(i),i);
        graphics = new int[1024];
        for (int i = 0; i < graphics.Length; i++) graphics[i] = engine.WordAt(0x565000+2*i);
        slots = new BattleActor?[115];
        foreach (var actor in battle.Actors) slots[actor.Data.Slot] = actor;
        Memory = new(values,ReadByte,Write);
    }

    private ScriptWorld(ScriptWorld source,Dictionary<int,int> values)
    {
        native = source.native;
        battle = source.battle;
        sprites = source.sprites;
        slots = source.slots;
        graphics = source.graphics;
        Tables = source.Tables.Fork(values);
        speakers = source.speakers;
        this.values = values;
        pending = [];
        Inventory.CopyFrom(source.Inventory);
        storyGold = source.Gold;
        Memory = new(values,ReadByte,Write);
    }

    internal ScriptWorld Fork(Dictionary<int,int> values) => new(this,values);
    internal void WriteSystemRecord(StoryCheckpoint progress)
    {
        byte value = (byte)Memory.Variable(2699);
        battle.SystemFile?.WriteByte(0,value);
        progress.SystemRecord = value;
    }
    internal void CommitFields(ScriptWorld destination)
    {
        destination.Inventory.CopyFrom(Inventory);
        foreach (var (key,value) in pending!) destination.SetField(key.Person,key.Field,value);
    }

    // Native data-transfer fields, in table order. Unassigned persons keep data.wa defaults.
    private int PersonDefault(int p,int f)
    {
        var d = battle.Data.People[p];
        return f switch
        {
            0 => graphics[p], 1 => d[13] | d[14]<<8,
            >= 2 and <= 6 => d[18+f-2], 7 => Math.Min(500,d[23]|d[24]<<8), 8 => Math.Min(250,(int)d[25]),
            >= 9 and <= 13 => d[18+f-9],
            14 => battle.ScriptActor(p) is { Data.Slot: < 15 } ? 1 : 0, 15 => 0,
            // Slots 0..14 came from the party's sortie list, including R_00's recruit in the standalone entry.
            16 => battle.ScriptActor(p) is { Data.Slot: < 15 } ? 0 : d[17],
            17 => d[26], 18 => Math.Max(1,(int)d[27]),
            19 => d[27] >= 70 ? 255 : d[28], 20 => d[29], 21 => d[29] == 255 ? 255 : 1, 22 => 0,
            23 => d[30], 24 => d[30] == 255 ? 255 : 1, 25 => 0, 26 => d[31],
            _ => throw new InvalidDataException($"未知人物字段 {f}。")
        };
    }

    internal int? Field(int person,int field)
    {
        if ((uint)field > 41) throw new InvalidDataException($"未知剧本字段 {field}。");
        if (field == 27) return ReadByte(EexMemory.ByteVars+ByteIndex(person));
        if ((uint)person >= 1024) return null;
        if (pending != null && pending.TryGetValue((person,field),out int staged)) return staged;
        var actor = battle.ScriptActor(person);
        if (field >= 28 && actor == null) return null;
        if (actor != null && battle.LiveField(actor,field) is int live) return live;
        return values.TryGetValue(FieldKey(person,field),out int value) ? value : PersonDefault(person,field);
    }

    private static int FieldKey(int p,int f) => 0x01000000+p*64+f;
    private static int ByteIndex(int p) => (uint)p < 4096 ? p : throw new InvalidDataException($"字节变量 {p} 越界。");

    internal void SetField(int person,int field,int value)
    {
        if ((uint)field > 41) throw new InvalidDataException($"未知剧本字段 {field}。");
        if (field == 27) { Write(EexMemory.ByteVars+ByteIndex(person),1,value); return; }
        if ((uint)person >= 1024) return;
        var actor = battle.ScriptActor(person);
        if (field >= 28 && actor == null) return;
        value = field switch { <= 6 => (ushort)value, 7 or 33 => value, _ => (byte)value };
        if (field == 17 && (uint)value >= battle.Data.Classes.Count)
            throw new InvalidDataException($"剧本兵种编号 {value} 越界。");
        if (field is 20 or 23 or 26 && value != 255 && value >= 104)
            throw new InvalidDataException($"剧本装备编号 {value} 越界。");
        if (field == 28 && actor != null && value != actor.Data.Slot)
            throw new InvalidDataException($"剧本试图将单位 {person} 改到槽位 {value}。");
        if (pending != null) { pending[(person,field)] = value; return; }
        if (actor != null && field == 17)
        {
            values[FieldKey(person,field)] = value;
            RefreshActor(actor);
            return;
        }
        if (actor != null && battle.WriteLiveField(actor,field,value))
        {
            if (field == 26) RefreshActor(actor);
            return;
        }
        values[FieldKey(person,field)] = value;
    }

    internal void SetAiTarget(BattleActor actor,BattleActor? target)
    {
        values[Units+actor.Data.Slot*36+8] = target?.Data.Slot ?? 255;
        actor.Data = actor.Data with { TargetPerson = target?.Data.PersonId ?? -1 };
    }

    internal BattleActor? AiTarget(BattleActor actor) => values.TryGetValue(Units+actor.Data.Slot*36+8,out int slot)
        ? (uint)slot < slots.Length ? slots[slot] : null
        : battle.ScriptActor(actor.Data.TargetPerson);

    internal void FaceBeforePreemption(int source,int target)
    {
        var attacker = battle.Actor(source);
        var defender = battle.Actor(target);
        attacker.Face(attacker.Position,defender.Position);
        defender.Face(defender.Position,attacker.Position);
    }

    internal StrikeFacing ApplyStrikeFacing(CombatHit hit)
    {
        var attacker = battle.Actor(hit.Attacker);
        var defender = battle.Actor(hit.Defender);
        int before = attacker.Facing;
        attacker.Face(attacker.Position,defender.Position);
        int reaction = BattleActor.Direction(defender.Position,attacker.Position,defender.Facing);
        var facing = new StrikeFacing(before,attacker.Facing,defender.Facing,reaction);
        // 0x404EE2 and 0x405130 only commit the direction on a guard with no HP or MP loss.
        if (hit.TurnsDefender) defender.Facing = reaction;
        return facing;
    }

    internal bool RollXuanyuanMiss(int attacker,int defender,(int X,int Y)? from = null)
    {
        var target = battle.Actor(defender);
        int stage = Spirit.GuanYiOffering;
        if (target.Data.PersonId != 0 || stage == 0) return false;
        var source = from ?? battle.Actor(attacker).Position;
        if (Math.Max(Math.Abs(source.X-target.Position.X),Math.Abs(source.Y-target.Position.Y)) > 1) return false;
        int threshold = Spirit.XuanyuanMissBaseChance*(stage >= 3 ? 2 : 1);
        return battle.combat.RollPercent() < threshold && target.Equipment(0) == 23;
    }

    internal void RefreshActor(BattleActor actor)
    {
        int person = actor.Data.PersonId;
        int cls = values.GetValueOrDefault(FieldKey(person,17),actor.Data.ClassId);
        var row = battle.Data.Classes[cls];
        int sprite = values.TryGetValue(EexMemory.ByteVars+person,out int overrideValue)
            ? BattleSetup.BattleSprite(cls,actor.Data.Side,overrideValue)
            : cls != actor.Data.ClassId ? BattleSetup.BattleSprite(cls,actor.Data.Side,sprites[person]) : actor.Data.Sprite;
        int target = actor.Data.TargetPerson;
        if (values.TryGetValue(Units+actor.Data.Slot*36+8,out int targetSlot))
            target = (uint)targetSlot < slots.Length ? slots[targetSlot]?.Data.PersonId ?? -1 : -1;
        actor.Data = actor.Data with { TargetPerson = target, ClassId = cls, Family = cls <= 38 ? cls/3 : cls-26,
            Sprite = sprite, Movement = row[0] };
        battle.RefreshCombatClass(actor,row);
    }

    // An on-map HP write yields a retreat step before the interpreter reads the next instruction.
    internal BattleActor? Transfer(int[] a)
    {
        int person = (ushort)a[2], field = a[3];
        if (a[1] == 0)
        {
            if (Field(person,field) is int value) Memory.Set(a[0],value);
        }
        else if (a[1] == 1)
        {
            int v = Memory.Variable(a[0]);
            if (pending == null && field is 7 or 8 or 33 or 34 && battle.ScriptActor(person) is {} target)
                battle.combat.TransferVital(target.Data.BattleId,field,v);
            else SetField(person,field,v);
            if (field == 33 && v <= 0 && battle.ScriptActor(person) is {} unit)
            {
                Memory.Set(10,1);
                if (pending == null && unit.Presence == UnitPresence.OnMap) return unit;
            }
        }
        else throw new InvalidDataException($"未知剧本数据方向 {a[1]}。");
        return null;
    }

    internal bool ConditionWrite(EexInstruction op)
    {
        if (op.Code == 0x77) Memory.Calculate(op.Args);
        else if (Transfer(op.Args) is {} leaving) battle.ApplyStep(new(SceneOp.Retire,leaving.Data.PersonId));
        return true;
    }

    // A script may retry a random player slot until it finds a unit in a rectangle.
    // Its event header also admits allies. An ally alone cannot satisfy the inner draw.
    internal bool CanRetrySlotDraw(EexInstruction jump)
    {
        var body = jump.JumpSection!.Body;
        int pc = jump.JumpTo;
        bool Next(int code,params ReadOnlySpan<int> args)
        {
            if (pc >= body.Length || body[pc].Code != code || body[pc].Indirect != null ||
                !body[pc].Args.AsSpan().SequenceEqual(args)) return false;
            pc++;
            return true;
        }
        if (!Next(0x77,2,4088,2,0,15)) return true;
        Next(0x78,0,0,65535,0); // Optional read of the absent person, before the random roll.
        if (!Next(0x71,0) || !Next(0x77,1,0,2,4,4088) || !Next(0x77,1,0,3,0,36) ||
            !Next(0x77,1,0,0,0,Units) || !Next(0x77,2,4088,2,1,0) || pc >= body.Length) return true;
        var area = body[pc];
        if (area.Code != 0x26 || area.Indirect is not [0] || area.VariableIndexAt(0) != 4088 ||
            area.SkipTo < 0 || area.SkipTo+1 >= body.Length || body[area.SkipTo].Code != 3 ||
            !ReferenceEquals(body[area.SkipTo+1],jump)) return true;
        var a = area.Args;
        return slots.Take(15).Any(u => u is { Active:true } && u.Position.X >= Math.Min(a[1],a[3]) &&
            u.Position.X <= Math.Max(a[1],a[3]) && u.Position.Y >= Math.Min(a[2],a[4]) && u.Position.Y <= Math.Max(a[2],a[4]));
    }

    internal static bool Compare(int v,int threshold,int mode) => mode switch
    {
        0 => v >= threshold, 1 => v < threshold, _ => v == threshold
    };

    internal bool TestAttribute(int[] a,bool inBattle)
    {
        int id = a[0], attr = a[1];
        if (inBattle && id is >= 0x400 and <= 0x402) id = battle.RewardRecipient(id)?.Data.PersonId ?? -1;
        if ((uint)id >= 1024) return false;
        int value;
        if (attr <= 6) value = Field(id,attr+2)!.Value;
        else if (attr == 7) value = inBattle ? Field(id,33) ?? 255 : 255;
        else if (attr == 15 && id is >= 0x57 and <= 0x67) value = Inventory.Stacks.GetValueOrDefault(id);
        else return false;
        return Compare(value,a[2],a[3]);
    }

    internal BattleActor? ChangeAttribute(int[] a,bool inBattle)
    {
        int id = a[0], attr = a[1], op = a[2];
        if (inBattle && id is >= 0x400 and <= 0x402) id = battle.RewardRecipient(id)?.Data.PersonId ?? -1;
        if ((uint)id >= 1024) return null;
        int field = attr switch { <= 6 => attr+2, 7 when inBattle => 33, 8 when inBattle => 34,
            >= 10 and <= 14 => attr-1, _ => -1 };
        if (field < 0 || Field(id,field) is not int old) return null;
        if (op == 1 && attr is >= 10 and <= 14)
        {
            // 0x406e5c reads four bytes starting at the ability, then writes only its low byte.
            int word = 0;
            for (int k = 0; k < 4; k++)
            {
                int offset = 0x21+attr-10+k;
                int b = offset switch
                {
                    <= 0x25 => Field(id,9+offset-0x21)!.Value,
                    0x26 => battle.Data.People[id][16],
                    0x27 => Field(id,14)!.Value,
                    _ => 0 // Reserved byte at person+0x28, cleared on initialization.
                };
                word |= b << (8*k);
            }
            SetField(id,field,(byte)Math.Min(unchecked(word+a[3]),120));
            return null;
        }
        int maximum = attr switch { <= 4 => 9999, 5 => 65535, 6 or 8 => 255, 7 => int.MaxValue, _ => 120 };
        long value = op switch { 0 => a[3], 1 => (long)old+a[3], 2 when attr == 8 => 0,
            2 => (long)old-a[3], _ => throw new InvalidDataException($"无效的属性运算 {op}。") };
        SetField(id,field,(int)Math.Clamp(value,0,maximum));
        if (field == 33 && battle.ScriptActor(id) is { HP: <= 0 } unit)
        {
            Memory.Set(10,1);
            if (unit.Presence == UnitPresence.OnMap) return unit;
        }
        return null;
    }

    private byte ReadByte(int at)
    {
        if ((uint)(at-ScriptTables.GrudgeCounters) < 115 || at == ScriptTables.GrudgeCounters+255 ||
            (uint)(at-ScriptTables.StrikeTargetIndex) < 4) return (byte)values.GetValueOrDefault(at);
        if ((uint)(at-ReactivationUsed) < 115) return (byte)values.GetValueOrDefault(at);
        if ((uint)(at-AssassinationMark) < 115) return (byte)AssassinationTurns(at-AssassinationMark);
        if ((uint)(at-AssassinationLink) < 115) return (byte)AssassinationCaster(at-AssassinationLink);
        if (at >= EexMemory.ByteVars && at < EexMemory.EV)
            return (byte)values.GetValueOrDefault(at,at-EexMemory.ByteVars < sprites.Length ? sprites[at-EexMemory.ByteVars] : native.ByteAt(at));
        if ((uint)(at-0x4aeb44) < 4) return (byte)(MapBuffer >> ((at-0x4aeb44)*8));
        if ((uint)(at-0x4b422c) < 4)
            return at == 0x4b422c ? (byte)battle.Map.Columns : at == 0x4b422d ? (byte)battle.Map.Rows : (byte)0;
        if (Tables.Contains(at)) return Tables.Read(at);
        if ((uint)(at-GoldAddress) < 4) return (byte)(Gold >> (8*(at-GoldAddress)));
        if ((uint)(at-PartyInventory.Address) < PartyInventory.Capacity*3)
            return Inventory.ReadByte(at-PartyInventory.Address);
        if ((uint)(at-0x4b09db) < 17) return (byte)Inventory.Stacks.GetValueOrDefault(0x57+at-0x4b09db);
        if ((uint)(at-0x4b09ec) < 64) return (byte)values.GetValueOrDefault(at,
            at == 0x4b09ec ? 1 : at >= 0x4b09f0 && (at & 3) < 2 ? 255 : 0);
        if ((uint)(at-AttackSlots) < 5 || (uint)(at-HelperAttackSlots) < 5)
            return (byte)values.GetValueOrDefault(at);
        if ((uint)(at-SortieAddress) < SortieEntries*4)
            return (byte)values.GetValueOrDefault(at,((at-SortieAddress)%4 < 2) ? 255 : 0);
        int tile = at-(MapBuffer+1600);
        if ((uint)tile < battle.Map.Rows*battle.Map.Columns) return (byte)values.GetValueOrDefault(at,
            battle.Map.BaseTerrain(tile%battle.Map.Columns,tile/battle.Map.Columns));
        // EEX reads a dword even when the script only needs the last terrain byte.
        if ((uint)(tile-battle.Map.Rows*battle.Map.Columns) < 3) return (byte)values.GetValueOrDefault(at);
        if (at >= 0x44c2de && at <= 0x44c2e2) return (byte)values.GetValueOrDefault(at,0x90);
        // Some shipped events calculate the person field from a cleared contact slot (0xFF).
        // Return the same empty-person marker as an unused slot, without mapping other out-of-range fields.
        if ((uint)(at-(Units+255*36)) < 4) return (byte)(at-(Units+255*36) < 2 ? 255 : 0);
        if ((uint)(at-Units) < 115*36)
        {
            int slot = (at-Units)/36, offset = (at-Units)%36;
            var u = slots[slot];
            int pid = u?.Data.PersonId ?? 65535;
            if (offset < 4) return (byte)(pid >> (8*offset));
            if (offset == 4) return (byte)slot;
            if (offset == 32) return (byte)values.GetValueOrDefault(at,1);
            if (u == null) return (byte)values.GetValueOrDefault(at,offset is >= 6 and <= 8 ? 255 : 0);
            return offset switch
            {
                5 => (byte)u.Data.Side,
                6 => (byte)u.Position.X, 7 => (byte)u.Position.Y,
                8 => (byte)(AiTarget(u)?.Data.Slot ?? 255),
                9 => (byte)(u.Destination?.X ?? 0), 10 => (byte)(u.Destination?.Y ?? 0),
                12 => (byte)u.Presence,
                13 => (byte)battle.LiveField(u,31)!.Value, 14 => (byte)u.AiMode, 15 => (byte)u.Facing,
                >= 16 and < 20 => (byte)(u.HP >> (8*(offset-16))),
                20 => (byte)u.MP, >= 24 and <= 30 => (byte)battle.LiveField(u,35+offset-24)!.Value,
                _ => (byte)values.GetValueOrDefault(at)
            };
        }
        throw new InvalidDataException($"未映射的剧本地址 0x{at:X8}。");
    }

    // 0x44AF9C clears moved and acted in every slot before the phase banner uncovers the map.
    internal void ResetPhaseActionFlags()
    {
        for (int slot = 0; slot < slots.Length; slot++)
        {
            int address = Units + slot*36 + 13;
            int flags = ReadByte(address);
            if ((flags & 6) != 0) WriteUnitBytes(address,1,flags & ~6);
        }
    }

    private void WriteUnitBytes(int address,int width,int value)
    {
        // A 4-byte poke can straddle several fields. Validate and merge before applying them.
        var fields = new Dictionary<(BattleActor Unit,int Field),int>();
        var bytes = new List<(int Address,byte Value)>();
        for (int i = 0; i < width; i++)
        {
            int at = address+i, b = (byte)(value >> (8*i));
            if (ReadByte(at) == b) continue;
            int offset = (at-Units)%36;
            var unit = slots[(at-Units)/36];
            int field = offset switch { 6 => 29, 7 => 30, 13 => 31, 14 => 32,
                >= 16 and <= 19 => 33, 20 => 34, >= 24 and <= 30 => 35+offset-24, _ => -1 };
            if (offset is 31 or 32 || (unit == null && field >= 0))
            {
                bytes.Add((at,(byte)b));
                continue;
            }
            if (unit == null || field < 0) throw new InvalidDataException($"未映射的部队写入 0x{at:X8}。");
            var key = (unit,field);
            int current = fields.TryGetValue(key,out int part) ? part : battle.LiveField(unit,field)!.Value;
            int shift = field == 33 ? 8*(offset-16) : 0;
            fields[key] = (current & ~(255 << shift)) | (b << shift);
        }
        foreach (var ((unit,field),v) in fields)
        {
            if (pending != null) SetField(unit.Data.PersonId,field,v);
            else battle.WriteLiveField(unit,field,v);
        }
        foreach (var (at,b) in bytes) values[at] = b;
    }

    internal void SetTerrain(int x,int y,byte value) => Write(MapBuffer+1600+y*battle.Map.Columns+x,1,value);
    internal byte Terrain(int x,int y) => ReadByte(MapBuffer+1600+y*battle.Map.Columns+x);

    private void Write(int at,int width,int value)
    {
        if (at == GoldAddress && width == 4) { Gold = value; return; }
        if ((uint)(at-Units) < 115*36 && (long)at+width <= Units+115*36)
        {
            WriteUnitBytes(at,width,value);
            return;
        }
        if ((Tables.Contains(at) && Tables.Contains(at+width-1)) ||
            (at >= AttackSlots && (long)at+width <= AttackSlots+5) ||
            (at >= HelperAttackSlots && (long)at+width <= HelperAttackSlots+5) ||
            (at >= AssassinationMark && (long)at+width <= AssassinationLink+115) ||
            (at >= SortieAddress && (long)at+width <= SortieAddress+SortieEntries*4) ||
            (at >= PartyInventory.Address && (long)at+width <= 0x4b09ec+64) ||
            (at >= EexMemory.ByteVars && (long)at+width <= EexMemory.EV) ||
            (at >= 0x44c2de && (long)at+width <= 0x44c2e3) ||
            ((uint)(at-(MapBuffer+1600)) < battle.Map.Rows*battle.Map.Columns && width is >= 1 and <= 4))
        {
            for (int i = 0; i < width; i++)
            {
                int offset = at+i-PartyInventory.Address;
                if ((uint)offset < PartyInventory.Capacity*3 && offset%3 == 0 && (byte)(value >> (8*i)) is >= 87 and < 255)
                    throw new InvalidDataException("剧本写入的仓库武具编号无效。");
            }
            for (int i = 0; i < width; i++)
            {
                int b = (byte)(value >> (8*i));
                if ((uint)(at+i-PartyInventory.Address) < PartyInventory.Capacity*3)
                    Inventory.WriteByte(at+i-PartyInventory.Address,b);
                else if ((uint)(at+i-0x4b09db) < 17)
                {
                    var bag = Inventory.Stacks;
                    int item = 0x57+at+i-0x4b09db;
                    if (b == 0) bag.Remove(item); else bag[item] = b;
                }
                else values[at+i] = b;
                if (pending == null && at+i >= EexMemory.ByteVars && at+i < EexMemory.ByteVars+1024 &&
                    battle.ScriptActor(at+i-EexMemory.ByteVars) is {} actor) RefreshActor(actor);
            }
            return;
        }
        throw new InvalidDataException($"未映射的剧本写入 0x{at:X8}（{width} 字节）。");
    }
}

internal sealed partial class CampaignSession
{
    internal void SetScriptSaving(int value) => variables[0x4ce004] = value;

    internal BattleActor? ScriptUnit(int mode,int person,int slot) => mode switch
    {
        0 or 65535 => ScriptActor(person), 1 when (uint)slot < 15 => Actors.FirstOrDefault(u => u.Data.Slot == slot),
        _ => null
    };

    internal IEnumerable<BattleActor> ScriptTargets(int mode,int person,int slot,int x1,int y1,int x2,int y2,int side)
    {
        if (mode is 0 or 1 or 65535)
        {
            if (ScriptUnit(mode,person,slot) is {} u && u.Presence == UnitPresence.OnMap) yield return u;
            yield break;
        }
        foreach (var u in Actors.Where(u => u.Presence == UnitPresence.OnMap && BattleEventContext.SideMatches(u.Data.Side,side) &&
            u.Position.X >= x1 && u.Position.X <= x2 && u.Position.Y >= y1 && u.Position.Y <= y2)
            .OrderBy(u => u.Position.Y).ThenBy(u => u.Position.X)) yield return u;
    }

    internal void RefreshCombatClass(BattleActor actor,ReadOnlySpan<byte> cls) => combat.RefreshClass(actor.Data,cls);

    internal void SetNextScript(int value)
    {
        variables[ScriptWorld.ScenarioCounter] = (byte)value;
        Story.NextFile = (byte)value+1;
    }

    internal int ScriptResource(int kind) => kind switch { 0 => Gold, 1 => variables.GetValueOrDefault(ScriptWorld.ScenarioCounter,BattleNumber)/2, 2 => Story.Alignment,
        _ => throw new InvalidDataException($"无效的资源编号 {kind}。") };

    internal static int ResourceChange(int old,int mode,int value,int maximum)
    {
        long v = mode switch { 0 => value, 1 => (long)old+value, 2 => (long)old-value,
            _ => throw new InvalidDataException($"无效的资源运算 {mode}。") };
        return (int)Math.Clamp(v,0,maximum);
    }

    internal void ChangeResource(int[] a)
    {
        switch (a[0])
        {
            case 0: Gold = ResourceChange(Gold,a[1],a[2],9999999); break;
            case 1: variables[0x4b0776] = (byte)a[2]; break;
            case 2 when a[1] != 0 || (uint)a[2] <= 100:
                Story.Alignment = ResourceChange(Story.Alignment,a[1],a[2],100);
                break;
        }
    }

    internal void SetScriptGold(int value) => Gold = Math.Clamp(value,0,9999999);

    private void RememberAttack(IReadOnlyList<CombatHit> hits,bool siegeHelper = false)
    {
        foreach (var hit in hits)
            if (!hit.Secondary && Actor(hit.Attacker).Data.Slot < 35)
                variables[ScriptWorld.CombatPerson] = Actor(hit.Attacker).Data.PersonId;
        for (int i = hits.Count-1; i >= 0; i--)
        {
            if (hits[i].Secondary) continue;
            RememberAttackPair(Actor(hits[i].Attacker),Actor(hits[i].Defender),siegeHelper);
            return;
        }
    }

    private void RememberAttackPair(BattleActor attacker,BattleActor defender,bool siegeHelper = false)
    {
        if (attacker.Data.Slot < 35) variables[ScriptWorld.CombatPerson] = attacker.Data.PersonId;
        int address = siegeHelper ? ScriptWorld.HelperAttackSlots : ScriptWorld.AttackSlots;
        variables[address] = attacker.Data.Slot;
        variables[address+1] = defender.Data.Slot;
    }

    internal void RunSpecial(int id)
    {
        if (id is 0 or 4) World.Memory.Set(4088,combat.Roll(World.Memory.Variable(4088)));
        else if (id == 5) World.WriteSystemRecord(Story);
    }

    internal void SetRetreatLine(BattleActor unit,bool enabled) =>
        variables[0x4b2c50+unit.Data.Slot*36+0x20] = enabled ? 1 : 0;
    internal bool HasRetreatLine(BattleActor unit) => unit.Data.Side == 0 && unit.Data.PersonId < 49 &&
        variables.GetValueOrDefault(0x4b2c50+unit.Data.Slot*36+0x20,1) != 0;

    internal bool ScriptChance(int percent) => combat.RollPercent() < percent;
    internal ScriptWorld World { get; }
    internal BattleActor? ScriptActor(int id) => (uint)id < 1024 ? byId.GetValueOrDefault(id) : null;
    internal BattleActor? RewardRecipient(int selector) => selector switch
    {
        >= 0 and < 0x200 => AtPerson(selector),
        >= 0x400 and <= 0x402 => AtPerson(variables.GetValueOrDefault(ScriptWorld.ActingPerson,-1)),
        0x403 => AtPerson(variables.GetValueOrDefault(ScriptWorld.CombatPerson,-1)),
        _ => null
    };
    internal int? LiveField(BattleActor a,int f) => f switch
    {
        1 => a.Portrait, 17 => a.Data.ClassId, 28 => a.Data.Slot, 29 => a.Position.X, 30 => a.Position.Y,
        31 => (variables.GetValueOrDefault(0x4b2c50+a.Data.Slot*36+13) & ~2) | (a.Acted ? 2 : 0),
        32 => a.AiMode, 33 => a.HP, 34 => a.MP, >= 35 and <= 40 => a.Buff(f-35), 41 => a.Status,
        _ => combat.ScriptField(a.Data.BattleId,f)
    };

    internal bool WriteLiveField(BattleActor a,int f,int v)
    {
        switch (f)
        {
            case 1: a.Portrait = v; break;
            case 28 when a.Data.Slot == v: break;
            case 28: throw new InvalidDataException("剧本试图更换已部署单位的槽位。");
            case 29: a.Position = (v,a.Position.Y); break;
            case 30: a.Position = (a.Position.X,v); break;
            case 31: variables[0x4b2c50+a.Data.Slot*36+13] = v; a.Acted = (v & 2) != 0; break;
            case 32: a.AiMode = v; break;
            case 33: combat.ChangeHealth(a.Data.BattleId,Math.Clamp(v,0,a.MaxHP)-a.HP); break;
            case 34: combat.ChangeMagic(a.Data.BattleId,Math.Clamp(v,0,a.MaxMP)-a.MP); break;
            case >= 35 and <= 40: combat.SetBuff(a.Data.BattleId,f-35,v); break;
            case 41: a.Status = v; break;
            default: return combat.SetScriptField(a.Data.BattleId,f,v);
        }
        return true;
    }
}

internal sealed partial class CombatEngine
{
    internal void RefreshClass(DeployedUnit data,ReadOnlySpan<byte> cls)
    {
        var u = units[data.BattleId];
        u.Deployment = data;
        u.ClassRange = cls[1];
        cls.Slice(2,7).CopyTo(u.Growth);
    }

    internal int? ScriptField(int person,int f)
    {
        var u = units[person];
        return f switch
        {
            >= 2 and <= 6 => u.Stats[f-2], 7 => u.BaseHealth, 8 => u.BaseMagic,
            >= 9 and <= 13 => u.Raw[f-9], 18 => u.Level, 19 => u.Experience,
            20 or 23 or 26 => (byte)u.Gear.Id((f-20)/3),
            21 or 24 => u.Gear.Id((f-21)/3) < 0 ? 255 : u.Gear.Level((f-21)/3),
            22 or 25 => u.Gear.Experience((f-22)/3), _ => null
        };
    }

    // 0x78 copies between the EV register and one base or current field without recalculating its partner.
    internal void TransferVital(int person,int field,int value)
    {
        var unit = units[person];
        switch (field)
        {
            case 7: unit.BaseHealth = value; break;
            case 8: unit.BaseMagic = (byte)value; break;
            case 33: unit.Health = Math.Max(0,value); break;
            case 34: unit.Magic = (byte)value; break;
            default: throw new ArgumentOutOfRangeException(nameof(field));
        }
    }

    internal bool SetScriptField(int person,int f,int v)
    {
        var u = units[person];
        switch (f)
        {
            case >= 2 and <= 6: u.Stats[f-2] = v; break;
            case 7: u.BaseHealth = v; u.Health = Math.Min(u.Health,u.MaxHealth); break;
            case 8: u.BaseMagic = v; u.Magic = Math.Min(u.Magic,u.MaxMagic); break;
            case >= 9 and <= 13: u.Raw[f-9] = v; break;
            case 18: u.Level = Math.Clamp(v,1,70); break;
            case 19: u.Experience = v; break;
            case >= 20 and <= 26:
                u.Gear.SetScriptField(f-20,v);
                if (f == 26)
                {
                    u.Health = Math.Min(u.Health,u.MaxHealth);
                    u.Magic = Math.Min(u.Magic,u.MaxMagic);
                }
                break;
            default: return false;
        }
        return true;
    }
}
