using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal sealed partial class BattleSession
{
    private readonly byte[] originalDigest;
    public int Music { get; private set; } = 255;
    private int SavingPermission => variables.GetValueOrDefault(0x4ce004,1);
    public bool CanSave => SavingPermission != 0 && (Outcome == BattleOutcome.Victory || (!Stopped && Phase == OpeningPhase.Player)) && Input == PlayerInput.SelectUnit
        && Selected == null && pendingCast == null;
    // The 0x44E1C0 phase-end hook checks only the low byte of the manual save switch.
    internal bool CanAutosave => !Stopped && CanSave && (byte)SavingPermission != 0;

    private static byte[] OriginalDigest(string directory,int battleNumber)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string name in new[] {"R_00.wagan",Wagang.Original.EexScenario.FileName(battleNumber),"data.wa","person.wa","Yun.wa"})
        {
            using var file = File.OpenRead(Path.Combine(directory, name));
            hash.AppendData(SHA256.HashData(file));
        }
        return hash.GetHashAndReset();
    }

    public void Save(string path)
    {
        if (!CanSave) throw new InvalidOperationException("请在我军自由选人或胜利结算后保存。");
        BattleSaveFile.Write(path, WritePayload);
    }

    private void WritePayload(BinaryWriter w)
    {
        w.Write(BattleNumber);
        w.Write(sortie.Length);
        foreach (var member in sortie) { w.Write(member.Person); w.Write(member.Level); }
        w.Write(originalDigest);
        w.Write(Turn);
        w.Write(TurnLimit);
        w.Write(currentWeatherLevel);
        w.Write(Music);
        w.Write(Gold);
        w.Write(Conditions);
        w.Write(Goal);
        w.Write(RepeatGoalFlash);
        w.Write(Flags.Count);
        foreach (int flag in Flags.Order()) w.Write(flag);
        void Map(Dictionary<int,int> values)
        {
            w.Write(values.Count);
            foreach (var (k,v) in values.OrderBy(p => p.Key)) { w.Write(k); w.Write(v); }
        }
        Map(variables);
        Map(World.Inventory.Stacks);
        World.Inventory.WriteEquipment(w);
        w.Write(ExitCells.Count);
        foreach (var (x,y) in ExitCells.Order()) { w.Write(x); w.Write(y); }
        w.Write(TerrainChanges.Count);
        foreach (var change in TerrainChanges)
        {
            w.Write(change.Cell.X); w.Write(change.Cell.Y);
            w.Write(change.Patch); w.Write(change.Before); w.Write(change.After);
        }
        w.Write(Chronicle.Count);
        foreach (var entry in Chronicle) { w.Write(entry.Id); w.Write(entry.Category); w.Write(entry.Text); }
        w.Write(Actors.Count);
        foreach (var a in Actors)
        {
            w.Write(a.Data.PersonId);
            w.Write(a.Position.X);
            w.Write(a.Position.Y);
            w.Write(a.Facing);
            w.Write(a.Status);
            w.Write(a.Portrait);
            w.Write(a.Acted);
            w.Write((byte)a.Presence);
            w.Write(a.AiMode);
            w.Write(a.Destination.HasValue);
            if (a.Destination is {} target) { w.Write(target.X); w.Write(target.Y); }
            combat.WriteUnit(w,a.Data.PersonId);
        }
        w.Write(combat.RandomState);
        w.Write((byte)Outcome);
        w.Write((byte)Phase);
        if (Outcome == BattleOutcome.Victory) w.Write(VictoryText ?? "战斗胜利");
        Aftermath.Write(w);
    }

    public static BattleSession FromSave(string directory,string path)
    {
        using var stream = new MemoryStream(BattleSaveFile.Read(path,out int version), writable: false);
        using var r = new BinaryReader(stream);
        int number = r.ReadInt32(), count = r.ReadInt32();
        if ((number is < 1 or >= 200 || (number & 1) == 0) || count < 0 || count > 15 || (count == 0) != (number == 1))
            throw new InvalidDataException("存档出战队列无效。");
        var party = new Wagang.Original.SortieMember[count];
        var ids = new HashSet<int>();
        for (int k = 0; k < count; k++)
        {
            int person = r.ReadInt32(), level = r.ReadInt32();
            if ((uint)person >= 1024 || !ids.Add(person) || level is < 1 or > 70)
                throw new InvalidDataException("存档出战成员无效。");
            party[k] = new(person,level);
        }
        var next = new BattleSession(directory,number,party,OpeningEvents.LoadCampaign(directory,number));
        if (!r.ReadBytes(32).AsSpan().SequenceEqual(next.originalDigest))
            throw new InvalidDataException("存档使用的战场剧本或原版规则数据与当前目录不同。");
        next.ReadState(r,version);
        next.Outcome = (BattleOutcome)r.ReadByte();
        next.Phase = (OpeningPhase)r.ReadByte();
        if (!Enum.IsDefined(next.Outcome) || !Enum.IsDefined(next.Phase) || !next.CanSave)
            throw new InvalidDataException("存档中的战役阶段无效。");
        if (next.Outcome == BattleOutcome.Victory) next.VictoryText = r.ReadString();
        next.Aftermath = AftermathProgress.Read(r);
        if (stream.Position != stream.Length) throw new InvalidDataException("战场存档尾部数据无效。");
        if (next.SavingPermission != 1) next.SetScriptSaving(1); // Native load hook 0x4D0C29.
        return next;
    }

    private void ReadState(BinaryReader r,int version)
    {
        int Number(int min,int max)
        {
            int value = r.ReadInt32();
            return value >= min && value <= max ? value : throw new InvalidDataException("战场存档数值超出范围。");
        }
        Cell ReadCell() => (Number(0,Map.Columns-1),Number(0,Map.Rows-1));
        Cell? ReadDestination()
        {
            if (!r.ReadBoolean()) return null;
            if (version >= 10) return ReadCell();
            // Old saves copied the deployment words before checking whether SetAI accepted the point.
            Cell point = ((byte)r.ReadInt32(),(byte)r.ReadInt32());
            return point.X < Map.Columns && point.Y < Map.Rows ? point : null;
        }
        Turn = Number(1,9999);
        TurnLimit = Number(Turn,9999);
        currentWeatherLevel = Number(0,5);
        Music = Number(0,65535);
        Gold = Number(0,9999999);
        Conditions = r.ReadString();
        Goal = r.ReadString();
        RepeatGoalFlash = r.ReadBoolean();
        int flags = Number(0,65536);
        for (int i = 0; i < flags; i++) Flags.Add(r.ReadInt32());
        void ReadMap(Dictionary<int,int> values)
        {
            int count = Number(0,65536);
            values.Clear();
            for (int i = 0; i < count; i++) values.Add(r.ReadInt32(),r.ReadInt32());
        }
        ReadMap(variables);
        World.Tables.FillUnassignedSkillHolders();
        var stacks = World.Inventory.Stacks;
        ReadMap(stacks);
        foreach (var (id,count) in stacks.ToArray())
        {
            if ((uint)id >= 104 || count < 0 || (version >= 9 && id < 87))
                throw new InvalidDataException("存档中的库存记录无效。");
            if (id >= 87) continue;
            World.Inventory.ImportEquipment(World.RewardItem(id,1),count);
            stacks.Remove(id);
        }
        if (version >= 9) World.Inventory.ReadEquipment(r);
        int exits = Number(0,Map.Columns*Map.Rows);
        for (int i = 0; i < exits; i++) ExitCells.Add(ReadCell());
        int changes = Number(0,65536);
        for (int i = 0; i < changes; i++)
            TerrainChanges.Add(new(ReadCell(),r.ReadByte(),r.ReadByte(),r.ReadByte()));
        int lines = Number(0,65536);
        for (int i = 0; i < lines; i++) Chronicle.Add(new(r.ReadInt32(),r.ReadByte(),r.ReadString()));
        Number(Actors.Count,Actors.Count);
        foreach (var a in Actors)
        {
            Number(a.Data.PersonId,a.Data.PersonId);
            a.Position = ReadCell();
            a.Facing = Number(0,3);
            a.Status = Number(0,255);
            a.Portrait = Number(0,65535);
            a.Acted = r.ReadBoolean();
            a.Presence = (UnitPresence)r.ReadByte();
            if (!Enum.IsDefined(a.Presence)) throw new InvalidDataException("存档单位出场状态无效。");
            a.AiMode = Number(0,255);
            a.Destination = ReadDestination();
            combat.ReadUnit(r,a.Data.PersonId);
            World.RefreshActor(a);
            // Before v10 a point order took precedence but could leave a stale target slot in the save.
            if (version < 10 && a.Destination.HasValue && a.Data.TargetPerson >= 0) World.SetAiTarget(a,null);
        }
        combat.RandomState = r.ReadUInt32();
    }
}

internal sealed partial class OpeningCombat
{
    internal uint RandomState { get => randomState; set => randomState = value; }

    internal void WriteUnit(BinaryWriter w,int person)
    {
        var u = units[person];
        w.Write(u.Level);
        w.Write(u.Experience);
        w.Write(u.BaseHealth);
        w.Write(u.BaseMagic);
        w.Write(u.Health);
        w.Write(u.Magic);
        foreach (int value in u.Raw) w.Write(value);
        foreach (int value in u.Stats) w.Write(value);
        foreach (int value in u.Buffs) w.Write(value);
        u.Gear.Write(w);
    }

    internal void ReadUnit(BinaryReader r,int person)
    {
        var u = units[person];
        u.Level = r.ReadInt32();
        u.Experience = r.ReadInt32();
        u.BaseHealth = r.ReadInt32();
        u.BaseMagic = r.ReadInt32();
        u.Health = r.ReadInt32();
        u.Magic = r.ReadInt32();
        foreach (var values in new[] {u.Raw,u.Stats,u.Buffs})
            for (int i = 0; i < values.Length; i++) values[i] = r.ReadInt32();
        u.Gear.Read(r);
        if (u.Level is < 1 or > 70 || u.Health < 0 || u.Health > u.MaxHealth || u.Magic < 0 || u.Magic > u.MaxMagic)
            throw new InvalidDataException("存档中的武将能力无效。");
    }
}
