using System;
using System.Collections.Generic;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

// Town dialogs read the party record in the current script, including uncommitted recruits.
// Battle dialogs additionally read the unit slot for current HP/MP, buffs and status.
internal sealed class OfficerReading
{
    internal ScriptWorld World { get; }
    internal int Id { get; }
    internal BattleActor? Unit { get; }
    private readonly CombatGear? gear;

    internal OfficerReading(ScriptWorld world,int id,BattleActor? unit = null)
    {
        (World,Id,Unit) = (world,id,unit);
        if (unit == null) gear = world.PartyGear(id);
    }

    private int Field(int index) => World.Field(Id,index)!.Value;
    internal string Name => World.PersonDisplayName(Id);
    internal int ClassId => Field(17);
    internal int Family => ClassId < 39 ? ClassId/3 : ClassId-26;
    internal int ClassSortWeight => World.ClassSortWeight(ClassId,Family);
    internal int Level => Field(18);
    internal int Experience => Field(19);
    internal int Status => Unit?.Status ?? 0;
    internal bool Acted => Unit?.Acted ?? false;
    internal int MaxHP => Unit?.MaxHP ?? Math.Clamp(Field(7)+gear!.Bonus(5),1,9999);
    internal int MaxMP => Unit?.MaxMP ?? Math.Clamp(Field(8)+gear!.Bonus(6),1,255);
    internal int HP => Unit?.HP ?? MaxHP;
    internal int MP => Unit?.MP ?? MaxMP;
    internal int BaseMovement => Unit?.BaseMovement ?? World.MountedMovement(Id,Equipment(2),gear!.Movement(World.ClassMovement(ClassId)));
    internal int Buff(int i) => Unit?.Buff(i) ?? 3;
    internal int BaseStat(int statIndex)
    {
        if (Unit != null) return Unit.BaseStat(statIndex);
        int baseValue = Field(2+statIndex);
        if (statIndex == 0 && Id == 24 && World.InStory && (uint)World.Memory.Variable(3223) >= 3)
        {
            // 0x4DB93E uses base MP, with a separate adjustment for the two MP accessories.
            int mp = Field(8) + (Equipment(2) switch { 67 => 15, 68 => 30, _ => 0 });
            uint scaled = unchecked((uint)mp * (uint)World.Memory.Variable(3257)) / 100;
            baseValue = unchecked(baseValue + (int)scaled - World.Memory.Variable(3451));
        }
        // Equipment percentages use the original attribute, before the town spirit adjustment.
        int equipped = World.InStory && TownSpiritStat(statIndex,baseValue) is int adjusted
            ? Math.Min(9999,unchecked(adjusted+gear!.StatBonus(statIndex,baseValue)))
            : gear!.EquippedStat(statIndex,baseValue);
        return World.PairedStat(Id,statIndex,equipped);
    }

    private int? TownSpiritStat(int stat,int baseValue)
    {
        (int Slot,int Item,int Offering,int Coefficient,int PreviousBonus) spirit = (Id,stat) switch
        {
            (0,>= 0 and <= 4) => (0,0x17,3184,3204,3416+stat),
            (1,1) => (0,0x19,3185,3205,3422),
            (8,0) => (0,0x18,3181,3201,3401),
            (13,4) => (1,0x2e,3182,3202,0),
            (19,3) => (0,0x1a,3189,3209,0),
            (21,2) => (0,0x23,3186,3206,0),
            _ => (-1,0,0,0,0)
        };
        if (spirit.Slot < 0 || Equipment(spirit.Slot) != spirit.Item || (byte)World.Memory.Variable(spirit.Offering) == 0)
            return null;

        // 0x4DB5FD and the other town stat hooks divide the low 32 bits as unsigned.
        int previous = spirit.PreviousBonus == 0 ? 0 : World.Memory.Variable(spirit.PreviousBonus);
        int multiplier = unchecked(100+(byte)EquipmentLevel(spirit.Slot)*World.Memory.Variable(spirit.Coefficient));
        uint product = unchecked((uint)((baseValue-previous)*multiplier));
        return unchecked((int)(product/100)+previous);
    }
    internal int Stat(int i) => Unit?.Stat(i) ?? BaseStat(i);
    internal int RawStat(int i) => Field(9+i);
    internal int Equipment(int slot) => Field(20+slot*3);
    internal int EquipmentChange(int slot,StoredItem piece,int stat)
    {
        // 0x4692FD converts and rounds each item's percentage before taking the difference.
        int Contribution(int id,int level)
        {
            int bonus = gear!.ItemBonus(id,level,slot,stat);
            return stat is 3 or 4 ? Field(2+stat)*bonus/100 : bonus;
        }
        return Contribution(piece.Id,piece.Level)-Contribution(Equipment(slot),EquipmentLevel(slot));
    }
    internal int EquipmentLevel(int slot) => slot < 2 ? Field(21+slot*3) : 0;
    internal int EquipmentExperience(int slot) => Field(22+slot*3);
    internal int EquipmentNextLevel(int slot) => Unit?.EquipmentNextLevel(slot) ?? gear!.NextLevel(slot);
    internal int Sprite => Unit?.Data.Sprite ?? BattleSetup.BattleSprite(ClassId,0,Field(27));
}

internal sealed partial class ScriptWorld
{
    // 0x4D3BD3 checks these direct holders before the EV list and fixed captions.
    private static readonly (int Holder,int Caption)[] SpecialSkillCaptions =
        [(0x55ac04,0x555700),(0x55ac40,0x5558c0),(0x55ac48,0x555860),(0x55ac44,0x555870),(0x55ac60,0x555900)];

    internal (string Name,string Text) OfficerSkill(int person,OfficerRecords records)
    {
        int code = native.ByteAt(0x4dc100+person);
        string name = native.TextAt(SkillCaption(person,ref code));
        if (person >= 210) return (name,"");
        bool active = code switch
        {
            0 => Memory.Read(0x55ac04) == 1,
            1 => Memory.Read(0x55ac60) == 16,
            2 => Memory.Read(0x55ac48) == 15,
            0x24 => Field(person,17) == 41,
            _ => code < 0xae
        };
        return (name,records.Text(active ? 450+code : 598));
    }

    private int SkillCaption(int person,ref int code)
    {
        foreach (var (holder,caption) in SpecialSkillCaptions)
            if (Memory.Read(holder) == person) return caption;
        if (code >= 0x36) code = 0xff;
        for (int i = 0; i < 30; i++)
            if (Memory.Variable(3970+i) == person)
            {
                code = 0x27+i;
                return 0x5559a0+32*i;
            }
        if (person == 25)
        {
            code = Field(person,17) == 41 ? 0x24 : 0xff;
            if (code == 0x24) return 0x555970;
        }
        if (person == 24)
        {
            code = (byte)Memory.Variable(3223) >= 3 ? 0x0f : 0xff;
            if (code == 0x0f) return 0x555840;
        }
        for (int i = 0; i < 36; i++)
            if (native.WordAt(0x4d3c4c+2*i) == person) return native.IntAt(0x4d8260+4*i);
        return 0x555791;
    }

    internal IEnumerable<int> PartyMembers() => Enumerable.Range(0,1024)
        .Where(id => Field(id,16) == 0 && PersonName(id).Length > 0);

    internal CombatGear PartyGear(int id) => new(battle.Data.Items,f => Field(id,20+f)!.Value);
    internal int ClassMovement(int cls) => battle.Data.Classes[cls][0];

    internal int ClassSortWeight(int cls,int family)
    {
        // 0x40788F ranks the family first, then the promotion tier.
        int index = 0;
        while (index < 27 && native.ByteAt(0x486408+index) != family) index++;
        return (27-index)*3+(cls < 39 ? cls%3 : 0);
    }
}
