using System;
using System.IO;
using Wagang.Original;

namespace Wagang.Rules;

// data.wa e1, 0x407FE7 (default issue), 0x407DEC (specified issue), 0x407C0E (bonuses).
internal sealed class CombatGear
{
    private readonly int[] ids = [-1,-1,-1];
    private readonly int[] levels = new int[3];
    private readonly int[] experience = new int[2];
    private readonly RecordTable items;

    internal CombatGear(RecordTable records,Func<int,int> field)
    {
        items = records;
        for (int i=0;i<7;i++) SetScriptField(i,field(i));
    }

    public CombatGear(DeployedUnit unit, ReadOnlySpan<byte> cls, RecordTable records)
    {
        items = records;
        for (int slot = 0; slot < 2; slot++)
        {
            int first = slot == 0 ? 0 : 14, last = slot == 0 ? 14 : 18;
            int id = slot == 0 ? unit.Weapon : unit.Armor;
            if (id < 0)
            {
                for (int kind = first; kind < last; kind++)
                {
                    if (cls[9 + kind] == 0) continue;
                    id = (slot == 0 ? 0 : 38) + (kind-first)/2*3 + Math.Min(unit.Level/18,2);
                    break;
                }
            }
            if (id < 0 || id >= 104) continue;
            ids[slot] = id;
            levels[slot] = IssueLevel(IsTreasure(slot),unit.Level);
            if (levels[slot] == MaximumLevel(slot)) experience[slot] = 255;
        }
        if (unit.Accessory is >= 0 and < 104) ids[2] = unit.Accessory;
    }

    internal static int IssueLevel(bool treasure,int officerLevel) => treasure ? Math.Min(officerLevel/7+1,10)
        : officerLevel >= 48 ? 3 : officerLevel%18/6+1;

    internal void Write(BinaryWriter writer)
    {
        foreach (int id in ids) writer.Write(id);
        foreach (int level in levels) writer.Write(level);
        foreach (int exp in experience) writer.Write(exp);
    }

    internal void Read(BinaryReader reader)
    {
        for (int i = 0; i < ids.Length; i++)
        {
            ids[i] = reader.ReadInt32();
            if (ids[i] < -1 || ids[i] >= items.Count) throw new InvalidDataException("存档中的装备编号无效。");
        }
        for (int i = 0; i < levels.Length; i++) levels[i] = reader.ReadInt32();
        for (int i = 0; i < experience.Length; i++) experience[i] = reader.ReadInt32();
        for (int slot = 0; slot < experience.Length; slot++)
            if (ids[slot] >= 0 && levels[slot] >= MaximumLevel(slot)) experience[slot] = 255;
    }

    internal void SetScriptField(int field,int value)
    {
        int slot = field/3;
        switch (field%3)
        {
            case 0:
                if (value != 255 && value >= items.Count) throw new InvalidDataException($"剧本装备编号 {value} 无效。");
                ids[slot] = value == 255 ? -1 : value;
                break;
            case 1: levels[slot] = value; break;
            case 2: experience[slot] = value; break;
        }
    }

    public int Id(int slot) => ids[slot];
    public int Movement(int classPoints) => Math.Min(255,classPoints+Bonus(7));
    public int Level(int slot) => levels[slot];
    public int Experience(int slot) => experience[slot];
    internal void LowerLevel(int slot)
    {
        if (levels[slot] <= 0) return;
        levels[slot]--;
        if (experience[slot] == 255) experience[slot] = 0;
    }
    public int NextLevel(int slot) => IsTreasure(slot) ? (levels[slot] == 9 ? 250 : 150) : 100;
    private int Field(int slot, int offset) => items[ids[slot]][offset];
    private bool IsTreasure(int slot) => (Field(slot,17) & 1) != 0;
    private int MaximumLevel(int slot) => IsTreasure(slot) ? 10 : 3;

    internal static int SpecialValue(ReadOnlySpan<byte> row,int level)
    {
        int scale = row[18] switch { 24 or 25 or 26 => level+1, 85 => level+4, _ => 1 };
        return row[22]*scale;
    }

    public int? Effect(int effect)
    {
        int? value = null;
        for (int slot = 0; slot < 2; slot++)
            if (ids[slot] >= 0 && IsTreasure(slot) && Field(slot,18) == effect)
                value = SpecialValue(items[ids[slot]],levels[slot]) & 255;
        return ids[2] >= 0 && Field(2,17) == effect ? Field(2,21) : value;
    }

    private static int BonusStat(int type) => type switch
    {
        <= 9 or 24 => 0, <= 13 or 25 => 2, <= 17 or 26 => 1, 27 => 3,
        28 => 4, 20 or 29 => 5, 30 => 6, 32 => 7, 31 => 8, _ => -1
    };

    internal int ItemBonus(int item,int level,int slot,int stat)
    {
        if (item is < 0 or 255) return 0;
        var row = items[item];
        int kind = row[17];
        int bonus = 0;
        if (BonusStat(kind) == stat)
            bonus = slot == 2 ? row[21] : ValueAtLevel(row,level);
        int effect = row[18];
        if (slot < 2 && (kind & 1) != 0 && effect >= 18 && BonusStat(effect) == stat)
            bonus += SpecialValue(row,level);
        return bonus;
    }

    internal static int ValueAtLevel(ReadOnlySpan<byte> row,int level) =>
        Math.Min(255,row[21]+Math.Max(0,level-1)*row[23]);

    public int Bonus(int stat) => ItemBonus(ids[0],levels[0],0,stat) + ItemBonus(ids[1],levels[1],1,stat)
        + ItemBonus(ids[2],levels[2],2,stat);

    internal int StatBonus(int stat,int baseValue)
    {
        int bonus = Bonus(stat);
        return stat is 3 or 4 ? baseValue*bonus/100 : bonus;
    }

    public int EquippedStat(int stat,int baseValue) => Math.Clamp(unchecked(baseValue+StatBonus(stat,baseValue)),0,9999);

    public int ScaleExperience(int points) => points*(byte)(100+Bonus(8))/100;

    // 0x4D94C9 uses the stored experience byte, without a combat XP multiplier.
    public bool Forge(int slot)
    {
        if (ids[slot] < 0 || experience[slot] == 255) return false;
        int maximum = MaximumLevel(slot);
        if (levels[slot] >= maximum) return false;
        if (++experience[slot] >= NextLevel(slot))
        {
            levels[slot]++;
            experience[slot] = levels[slot] == maximum ? 255 : 0;
        }
        return true;
    }

    // Apply the physical and strategy level-nine rules after calculating the eligible award.
    public int CombatAward(int slot,int points) => ids[slot] < 0 || experience[slot] == 255 ? 0 :
        levels[slot] >= 9 ? Math.Min(1,points) : points;

    public void Gain(int slot, int points)
    {
        if (ids[slot] < 0 || points <= 0) return;
        int maximum = MaximumLevel(slot);
        int threshold = NextLevel(slot);
        experience[slot] += points;
        while (levels[slot] < maximum && experience[slot] >= threshold)
        {
            experience[slot] -= threshold;
            levels[slot]++;
        }
        if (levels[slot] == maximum) experience[slot] = 255;
    }
}
