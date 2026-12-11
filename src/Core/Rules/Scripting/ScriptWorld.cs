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
    private ReadOnlySpan<byte> sprites => battle.Data.SpriteOverrides;
    private readonly BattleActor?[] slots;
    private readonly int[] graphics;
    private NativeResources native => battle.Data.Engine;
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

    internal ScriptWorld(CampaignSession battle,Dictionary<int,int> values,ScriptTables tables)
    {
        this.battle = battle;
        this.values = values;
        Tables = tables;
        speakers = [];
        for (int i = 0; i < battle.Data.People.Count; i++)
            if (battle.Data.People[i][0] != 0) speakers.TryAdd(PersonName(i),i);
        graphics = new int[1024];
        for (int i = 0; i < graphics.Length; i++) graphics[i] = native.WordAt(0x565000+2*i);
        slots = new BattleActor?[115];
        foreach (var actor in battle.Actors) slots[actor.Data.Slot] = actor;
        Memory = new(values,ReadByte,Write);
    }

    private ScriptWorld(ScriptWorld source,Dictionary<int,int> values)
    {
        battle = source.battle;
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
        battle.combat.RefreshClass(actor.Data,row);
    }
}
