using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Wagang.Original;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal enum SavePoint : byte { Battle, Town }

internal sealed record LoadedCampaign(CampaignSession Session, SavePoint Point);

internal sealed partial class CampaignSession
{
    private readonly byte[] originalDigest;
    public int Music { get; private set; } = 255;
    private int SavingPermission => variables.GetValueOrDefault(0x4ce004,1);
    public bool CanSave => SavingPermission != 0 && CanSnapshotBattle && Input == PlayerInput.SelectUnit && Selected == null;
    private bool CanSnapshotBattle => (Outcome == BattleOutcome.Victory || (!Stopped && Phase == BattlePhase.Player)) &&
        (Input is PlayerInput.SelectUnit or PlayerInput.Move or PlayerInput.PreviewRange) && pendingCast == null;
    // The 0x44E1C0 phase-end hook checks only the low byte of the manual save switch.
    internal bool CanAutosave => !Stopped && CanSave && (byte)SavingPermission != 0;

    private static byte[] OriginalDigest(string directory,int battleNumber)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string name in new[] {"R_00.wagan",Wagang.Original.EexScenario.FileName(battleNumber),"data.wa","person.wa","Yun.wa"})
        {
            using var file = File.OpenRead(OriginalFiles.Resolve(directory, name));
            hash.AppendData(SHA256.HashData(file));
        }
        return hash.GetHashAndReset();
    }

    public bool CanSaveAt(SavePoint point,bool ignoreScriptPermission = false) => point switch
    {
        SavePoint.Battle => !InPrologue && (ignoreScriptPermission ? CanSnapshotBattle : CanSave),
        SavePoint.Town => (ignoreScriptPermission || SavingPermission != 0) && CanContinueStory,
        _ => false
    };

    public void Save(string path,SavePoint point = SavePoint.Battle,bool ignoreScriptPermission = false)
    {
        if (!CanSaveAt(point,ignoreScriptPermission) || point == SavePoint.Town && !BeginStory(Data.Directory).WaitsForInput)
            throw new InvalidOperationException("当前剧情或战斗阶段无法保存。");
        CampaignSaveFile.Write(path,w => WritePayload(w,point));
    }

    private void WritePayload(BinaryWriter w,SavePoint point)
    {
        w.Write((byte)point);
        w.Write(BattleNumber);
        w.Write(sortie.Length);
        foreach (var member in sortie) { w.Write(member.Person); w.Write(member.Level); }
        w.Write(originalDigest);
        w.Write(deployment.EntryFlags);
        foreach (int value in deployment.EntryVariables) w.Write(value);
        if (deployment.EntryRandomState is uint seed) w.Write(seed);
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
            combat.WriteUnit(w,a.Data.BattleId);
        }
        w.Write(combat.RandomState);
        w.Write((byte)Outcome);
        w.Write((byte)Phase);
        if (Outcome == BattleOutcome.Victory) w.Write(VictoryText ?? "战斗胜利");
        Story.Write(w);
    }

    public static CampaignSession FromSave(string directory,string path) => LoadSave(directory,path).Session;

    public static LoadedCampaign LoadSave(string directory,string path,bool rerollOnLoad = false)
    {
        using var stream = new MemoryStream(CampaignSaveFile.Read(path), writable: false);
        using var r = new BinaryReader(stream);
        var point = (SavePoint)r.ReadByte();
        if (!Enum.IsDefined(point)) throw new InvalidDataException("战役存档的恢复位置无效。");
        int number = r.ReadInt32(), count = r.ReadInt32();
        if ((number is < 1 or >= 200 || (number & 1) == 0) || count < 0 || count >= ScriptWorld.SortieEntries || (count == 0) != (number == 1))
            throw new InvalidDataException("存档出战队列无效。");
        var party = new SortieMember[count];
        var ids = new HashSet<int>();
        for (int k = 0; k < count; k++)
        {
            int person = r.ReadInt32(), level = r.ReadInt32();
            if ((uint)person >= 1024 || !ids.Add(person) || level is < 1 or > 70)
                throw new InvalidDataException("存档出战成员无效。");
            party[k] = new(person,level);
        }
        if (!r.ReadBytes(32).AsSpan().SequenceEqual(OriginalDigest(directory,number)))
            throw new InvalidDataException("存档使用的战场剧本或原版规则数据与当前目录不同。");
        var events = BattleScenario.LoadCampaign(directory,number);
        var next = new CampaignSession(directory,number,party,events,formation:events.Deployment!.Restore(r));
        next.ReadState(r);
        next.Outcome = (BattleOutcome)r.ReadByte();
        next.Phase = (BattlePhase)r.ReadByte();
        if (!Enum.IsDefined(next.Outcome) || !Enum.IsDefined(next.Phase))
            throw new InvalidDataException("存档中的战役阶段无效。");
        if (next.Outcome == BattleOutcome.Victory) next.VictoryText = r.ReadString();
        next.Story = StoryCheckpoint.Read(r);
        if (stream.Position != stream.Length) throw new InvalidDataException("战役存档尾部数据无效。");
        if (!next.CanSaveAt(point,ignoreScriptPermission:true) || point == SavePoint.Town && !next.BeginStory(directory).WaitsForInput)
            throw new InvalidDataException("存档中的战役阶段与恢复位置不符。");
        if (next.SavingPermission != 1) next.SetScriptSaving(1); // Native load hook 0x4D0C29.
        // The generator ignores the high bit. Change a low bit after restoring the saved deployment.
        if (rerollOnLoad && point == SavePoint.Battle && !next.Stopped)
            next.combat.RandomState ^= (uint)RandomNumberGenerator.GetInt32(1,int.MaxValue);
        return new(next,point);
    }

    private void ReadState(BinaryReader r)
    {
        int Number(int min,int max)
        {
            int value = r.ReadInt32();
            return value >= min && value <= max ? value : throw new InvalidDataException("战场存档数值超出范围。");
        }
        Cell ReadCell() => (Number(0,Map.Columns-1),Number(0,Map.Rows-1));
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
        if (!variables.ContainsKey(3980)) throw new InvalidDataException("存档缺少舍命持有者记录。");
        var stacks = World.Inventory.Stacks;
        ReadMap(stacks);
        foreach (var (id,count) in stacks)
        {
            if (id is < 87 or >= 104 || count < 0)
                throw new InvalidDataException("存档中的库存记录无效。");
        }
        World.Inventory.ReadEquipment(r);
        int exits = Number(0,Map.Columns*Map.Rows);
        for (int i = 0; i < exits; i++) ExitCells.Add(ReadCell());
        int changes = Number(0,65536);
        var oldFireTerrain = new Dictionary<Cell,byte>();
        for (int i = 0; i < changes; i++)
        {
            var cell = ReadCell();
            byte patch = r.ReadByte(), before = r.ReadByte(), after = r.ReadByte();
            if (oldFireTerrain.Remove(cell,out byte previous) && before == previous) before = FireTerrain;
            if (patch == 0 && after != FireTerrain)
            {
                oldFireTerrain.Add(cell,after);
                after = FireTerrain;
            }
            TerrainChanges.Add(new(cell,patch,before,after));
        }
        foreach (var (cell,oldTerrain) in oldFireTerrain)
            if (Terrain(cell) == oldTerrain) World.SetTerrain(cell.X,cell.Y,FireTerrain);
        // Older saves can contain multiple fire records for one cell. Keep the latest write.
        var fireCells = new HashSet<Cell>();
        TerrainChanges.Reverse();
        TerrainChanges.RemoveAll(change => change.Patch == 0 && !fireCells.Add(change.Cell));
        TerrainChanges.Reverse();
        int lines = Number(0,65536);
        for (int i = 0; i < lines; i++) Chronicle.Add(new(r.ReadInt32(),r.ReadByte(),r.ReadString()));
        Number(Actors.Count,Actors.Count);
        foreach (var a in Actors)
        {
            Number(a.Data.PersonId,a.Data.PersonId);
            Cell position = (r.ReadInt32(),r.ReadInt32());
            a.Position = position;
            a.Facing = Number(0,3);
            a.Status = Number(0,255);
            a.Portrait = Number(0,65535);
            a.Acted = r.ReadBoolean();
            a.Presence = (UnitPresence)r.ReadByte();
            if (!Enum.IsDefined(a.Presence)) throw new InvalidDataException("存档单位出场状态无效。");
            // Some deployments start off-map. A retired slot can also retain scripted byte coordinates.
            if (position != (a.Data.X,a.Data.Y) && !Map.Contains(position) &&
                !(a.Presence == UnitPresence.Retired && (uint)position.X <= 255 && (uint)position.Y <= 255))
                throw new InvalidDataException("存档中的单位位置超出地图范围。");
            a.AiMode = Number(0,255);
            a.Destination = r.ReadBoolean() ? ReadCell() : null;
            combat.ReadUnit(r,a.Data.BattleId);
            World.RefreshActor(a);
            // Older S_15 saves can contain the interval between the base reduction and the delayed refresh.
            if (BattleNumber == 31 && a.Data.PersonId == 1 && Flags.Contains(24) && !Flags.Contains(25))
            {
                if (a.HP > a.MaxHP) WriteLiveField(a,33,a.MaxHP);
                if (a.MP > a.MaxMP) WriteLiveField(a,34,a.MaxMP);
            }
        }
        combat.RandomState = r.ReadUInt32();
    }
}

internal sealed partial class CombatEngine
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
        if (u.Level is < 1 or > 70 || u.Health < 0 || u.Magic is < 0 or > 255)
            throw new InvalidDataException("存档中的武将能力无效。");
    }
}
