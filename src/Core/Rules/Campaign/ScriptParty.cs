using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Wagang.Rules;

internal sealed record SortiePlan(int Maximum,int[] Forced,int[] Optional)
{
    internal int[]? Select(int[] optional)
    {
        var party = Forced.Concat(optional).ToArray();
        return party.Length >= Math.Max(1,Maximum*2/3) && party.Length <= Maximum && party.Distinct().Count() == party.Length &&
            optional.All(Optional.Contains) ? party : null;
    }
}

internal sealed partial class ScriptWorld
{
    private const int SortieAddress = 0x48b350;
    internal const int SortieEntries = 32;
    internal void ConfigureBattleSortie(int[] args)
    {
        for (int k = 0; k < 9; k++) Memory.Write(0x4b09f0+4*k,(uint)args[1+k]);
        Memory.Write(0x4b0a04+4*9,(uint)args[10]);
    }

    internal SortiePlan SortiePlan()
    {
        int[] flags = Enumerable.Range(0,9).Select(k => (int)Memory.Read(0x4b0a04+4*k)).ToArray();
        var forced = new List<int>();
        if (flags.All(value => value != 0)) forced.Add(0);
        for (int k = 0; k < 9; k++)
        {
            int id = (int)Memory.Read(0x4b09f0+4*k);
            if (id is > 0 and < 1024 && Field(id,16) == 0 && !forced.Contains(id)) forced.Add(id);
        }
        int maximum = Math.Clamp((int)(Memory.Read(0x4b09ec) & 255),forced.Count,15);
        var optional = new List<int>();
        if (maximum > forced.Count)
            for (int k = 0; k < 32; k++)
            {
                int id = native.ByteAt(0x4dbdb0+(k == 0 ? maximum : k));
                if (Field(id,16) == 0 && !forced.Contains(id) && !optional.Contains(id) && !flags.Take(5).Contains(id))
                    optional.Add(id);
            }
        return new(Math.Min(maximum,forced.Count+optional.Count),forced.ToArray(),optional.ToArray());
    }

    internal int[] ReadSortie()
    {
        var party = new List<int>();
        for (int k = 0; k < SortieEntries; k++)
        {
            int id = (ushort)Memory.Read(SortieAddress+4*k);
            if (id == 65535) return party.ToArray();
            if (id >= 1024 || party.Contains(id)) throw new InvalidDataException("剧本出战队列无效。");
            party.Add(id);
        }
        throw new InvalidDataException("剧本出战队列缺少结束标记。");
    }

    internal void SetSortie(IReadOnlyList<int> party)
    {
        if (party.Count >= SortieEntries) throw new InvalidDataException("剧本出战队列过长。");
        for (int k = 0; k < party.Count; k++) Memory.Write(SortieAddress+4*k,(uint)party[k]);
        Memory.Write(SortieAddress+4*party.Count,65535);
    }

    internal void ClearLocal(HashSet<int> flags)
    {
        Memory.Write(0x55ac06,0,2);
        ClearLocalFlags(flags,Memory);
    }

    internal static void ClearLocalFlags(HashSet<int> flags,EexMemory memory)
    {
        flags.RemoveWhere(flag => flag < 256);
        memory.Write(0x55e9d4,1);
    }

    internal int PartyLevel()
    {
        var levels = Enumerable.Range(0,26).Where(id => Field(id,16) == 0)
            .Select(id => Field(id,18)!.Value).OrderDescending().Take(15).ToArray();
        return levels.Length == 0 ? 1 : Math.Max(1,levels.Sum()/levels.Length);
    }

    internal IEnumerable<StoredItem> LeaveParty(int id,HashSet<int> members)
    {
        if ((uint)id >= 1024) yield break;
        if (Field(id,16) == 0)
            for (int slot = 0; slot < 3; slot++)
            {
                var item = WornItem(id,slot);
                if (item.Id < 104 && !Inventory.TryReceive(item)) yield return item;
                EquipSlot(id,slot,255,255,255);
            }
        SetField(id,16,255);
        members.Remove(id);
    }

    internal void Join(int[] a,HashSet<int> members,ref uint random)
    {
        int id = a[0];
        if ((uint)id >= 1024) return;
        bool joined = Field(id,16) == 0;
        if (a[1] is not (0 or 1)) throw new InvalidDataException($"未知入队方式 {a[1]}。");
        if (!joined && a[1] == 0)
        {
            int adjustment = a[2] == 65535 ? 0 : a[2] <= 99 ? a[2] : 99-a[2];
            int level = Math.Clamp(PartyLevel()+adjustment,1,70);
            for (int f = 1; f <= 26; f++) SetField(id,f,PersonDefault(id,f));
            int cls = Field(id,17)!.Value;
            int lucky = CombatEngine.ScriptRoll(ref random,5);
            for (int i = 0; i < 7; i++)
            {
                int growth = battle.Data.Classes[cls][2+i];
                if (i < 5)
                {
                    int grade = Math.Clamp(Field(id,9+i)!.Value/10-5,2,5);
                    growth = CombatEngine.AttributeGain(Tables,id,i,growth,grade,lucky);
                }
                int field = 2+i;
                if (i == 6 && Field(id,field) == 1) continue;
                SetField(id,field,Math.Min(i == 6 ? 255 : 9999,Field(id,field)!.Value+level*growth));
            }
            SetField(id,18,level);
            if (level == 70) SetField(id,19,255);
            if (cls <= 38) SetField(id,17,cls/3*3+(level >= 40 ? 2 : level >= 20 ? 1 : 0));
            for (int slot = 0; slot < 2; slot++) RecruitGear(id,slot,level);
        }
        members.Add(id);
        SetField(id,16,0);
    }

    internal bool RemoveItem(int item)
    {
        if ((uint)item >= 104) return false;
        if (Inventory.RemoveFirst(item)) return true;
        if (item >= 0x57) return false;
        for (int person = 0; person < 1024; person++)
        {
            if (Field(person,16) != 0) continue;
            for (int field = 20; field <= 26; field += 3)
                if (Field(person,field) == item)
                {
                    SetField(person,field,255);
                    return true;
                }
        }
        return false;
    }

    internal StoredItem RewardItem(int item,int level,int? officerLevel = null)
    {
        int type = battle.Data.Items[item][17];
        if (type >= 18) return new(item,255,255);
        bool treasure = (type & 1) != 0;
        int maximum = treasure ? 10 : 3;
        int rank = level is 0 or 65535 ? CombatGear.IssueLevel(treasure,officerLevel ?? PartyLevel())
            : Math.Min((byte)level,maximum);
        return new(item,rank,rank == maximum ? 255 : 0);
    }

    internal void RecordCollection(int item)
    {
        if (battle.Data.Items[item][0x18] != 0) battle.SystemFile?.WriteByte(item+3,1);
    }

    internal StoredItem? OfferGift(int item,int level)
    {
        var piece = RewardItem(item,level);
        return Inventory.TryReceive(piece) ? null : piece;
    }

    internal void GrantItem(int item,int level)
    {
        OfferGift(item,level);
        RecordCollection(item);
    }

    internal StoredItem WornItem(int person,int slot) => new(Field(person,20+3*slot)!.Value,
        slot < 2 ? Field(person,21+3*slot)!.Value : 255,slot < 2 ? Field(person,22+3*slot)!.Value : 255);

    internal IEnumerable<int> EquipmentParty() => Enumerable.Range(0,32).Select(i => (int)native.ByteAt(0x4dbdb0+i))
        .Where(person => Field(person,16) == 0);

    private void RecruitGear(int id,int slot,int level)
    {
        int tier = Math.Min(2,level/18), rank = level < 48 ? level%18/6 : 2;
        if (rank == 0) { rank = tier > 0 ? 3 : 1; tier = Math.Max(0,tier-1); }
        int first = slot == 0 ? 0 : 14, end = slot == 0 ? 14 : 18;
        int cls = Field(id,17)!.Value;
        for (int kind = first; kind < end; kind++)
        {
            if (battle.Data.Classes[cls][9+kind] == 0) continue;
            int item = (slot == 0 ? 0 : 38) + tier + (kind-first)/2*3;
            EquipSlot(id,slot,item,rank,rank == 3 ? 255 : 0);
            return;
        }
    }

    internal void EquipSlot(int id,int slot,int item,int level,int xp)
    {
        int field = 20+slot*3;
        SetField(id,field,item);
        if (slot == 2) return;
        SetField(id,field+1,level);
        SetField(id,field+2,xp);
    }

    internal bool CanEquip(int id,int cls,int item,int slot)
    {
        int kind = battle.Data.Items[item][17];
        if (ItemSlot(item) != slot) return false;
        if (slot < 2) return id == Memory.Variable(3979) || battle.Data.Classes[cls][9+kind] != 0;
        int family = cls <= 38 ? cls/3 : cls-26, restriction = battle.Data.Items[item][23];
        return id != 11 && (restriction == 255 || restriction == family ||
            (item == 76 && family is 8 or 9 or 18 or 24));
    }

    internal int ItemSlot(int item) => battle.Data.Items[item][17] switch { < 14 => 0, < 18 => 1, < 63 or > 80 => 2, _ => 3 };

    internal void ChangeClass(int id,int cls)
    {
        if ((uint)id >= 1024) return;
        SetField(id,17,cls);
        for (int slot = 0; slot < 3; slot++)
            if (Field(id,20+slot*3) is int item && item < 104 && !CanEquip(id,cls,item,slot))
                EquipSlot(id,slot,255,255,255);
    }

    internal void Equip(int[] a,bool inBattle)
    {
        int id = a[0];
        if ((uint)id >= 1024 || (inBattle && battle.ScriptActor(id) == null)) return;
        int cls = Field(id,17)!.Value;
        for (int slot = 0; slot < 3; slot++)
        {
            int code = a[1+slot*2];
            if (code is 0 or 65535) continue;
            if ((inBattle ? code : a[1]) == 1) { EquipSlot(id,slot,255,255,255); continue; }
            int item = code+(slot switch { 0 => -2, 1 => 36, _ => 51 });
            if ((uint)item >= 104 || !CanEquip(id,cls,item,slot)) continue;
            int max = slot < 2 && (battle.Data.Items[item][17] & 1) != 0 ? 10 : 3;
            int rank = slot == 2 ? 255 : a[2+slot*2];
            if (rank is 0 or 65535)
            {
                int level = Field(id,18)!.Value;
                rank = CombatGear.IssueLevel(max == 10,level);
            }
            rank = Math.Min(rank,max);
            // 0x407FA6 registers a successful script equip only for player army members.
            if (Field(id,16) == 0) RecordCollection(item);
            EquipSlot(id,slot,item,rank,rank == max ? 255 : 0);
        }
    }
}
