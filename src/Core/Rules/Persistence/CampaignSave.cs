using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Wagang.Original;

namespace Wagang.Rules;

internal enum SavePoint : byte { Battle, Town }

internal sealed record LoadedCampaign(CampaignSession Session, SavePoint Point);

internal sealed partial class CampaignSession
{
    private readonly byte[] originalDigest;
    internal bool AwaitingProgressAfterLoad { get; private set; }
    public int Music { get; private set; } = 255;
    public bool CanSave => World.SavingPermission != 0 && CanSnapshotBattle && Input == PlayerInput.SelectUnit && Selected == null;
    private bool CanSnapshotBattle => (Outcome == BattleOutcome.Victory || (!Stopped && Phase == BattlePhase.Player)) &&
        (Input is PlayerInput.SelectUnit or PlayerInput.Move or PlayerInput.PreviewRange) && pendingCast == null;
    // The 0x44E1C0 phase-end hook checks only the low byte of the manual save switch.
    internal bool CanAutosave => !Stopped && CanSave && (byte)World.SavingPermission != 0;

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
        SavePoint.Town => (ignoreScriptPermission || World.SavingPermission != 0) && CanContinueStory,
        _ => false
    };

    public void Save(string path,SavePoint point = SavePoint.Battle,bool ignoreScriptPermission = false)
    {
        if (!CanSaveAt(point,ignoreScriptPermission) || point == SavePoint.Town && !BeginStory(Data.Directory).WaitsForInput)
            throw new InvalidOperationException("当前剧情或战斗阶段无法保存。");
        CampaignSaveFile.Write(path,SummarizeSave(point),w => WritePayload(w,point));
    }

    private string? battleChapter;
    private const string BattleSaveSeparator = " - ";

    internal SaveSummary SummarizeSave(SavePoint point) =>
        new(point == SavePoint.Town || Outcome == BattleOutcome.Victory ? World.PartyLevel() : OnMapSaveLevel(),
            SaveDescription(point));

    // 0x4DBF0B averages the contiguous player slots by presence, regardless of HP or AI control.
    private int? OnMapSaveLevel()
    {
        int sum = 0, count = 0;
        foreach (var actor in Actors)
        {
            if (actor.Data.Slot >= BattleSetup.PlayerSlots) break;
            if (actor.Presence != UnitPresence.OnMap) continue;
            sum += actor.Level;
            count++;
        }
        return count == 0 ? null : sum/count;
    }

    internal string SaveDescription(SavePoint point)
    {
        if (point == SavePoint.Battle)
        {
            string progress = Outcome == BattleOutcome.Victory ? "战斗结束" : $"(第{Turn,2}回合)";
            string chapter = string.IsNullOrWhiteSpace(battleChapter) ? "" : battleChapter+BattleSaveSeparator;
            return $"S{BattleNumber/2:D2} {chapter}{BattleLabel}{BattleSaveSeparator}{progress}";
        }

        string location = $"R{(Story.NextFile ?? Story.ScriptNumber)/2:D2}";
        if (!string.IsNullOrWhiteSpace(Story.View?.Title)) location += " "+Story.View.Title;
        if (!string.IsNullOrWhiteSpace(Story.View?.Place))
            location += (string.IsNullOrWhiteSpace(Story.View.Title) ? " " : "  ")+Story.View.Place;
        return location;
    }

    private void WritePayload(BinaryWriter w,SavePoint point)
    {
        w.Write((byte)point);
        WriteDeployment(w);
        WriteBattleProgress(w);
        WriteScriptState(w);
        WriteInventory(w);
        WriteBattleMap(w);
        WriteChronicle(w);
        WriteCombatState(w);
        WriteCheckpoint(w);
    }

    public static CampaignSession FromSave(string directory,string path) => LoadSave(directory,path).Session;

    public static LoadedCampaign LoadSave(string directory,string path,bool rerollOnLoad = false)
    {
        using var stream = new MemoryStream(CampaignSaveFile.ReadPayload(path,out var summary), writable: false);
        using var r = new BinaryReader(stream);
        var point = (SavePoint)r.ReadByte();
        if (!Enum.IsDefined(point)) throw new InvalidDataException("战役存档的恢复位置无效。");
        var next = ReadDeployment(r,directory);
        // The pre-battle title is display-only. Keep it in the summary, separate from the next story checkpoint.
        if (point == SavePoint.Battle)
        {
            string prefix = $"S{next.BattleNumber/2:D2} ";
            int end = summary.Description.LastIndexOf(BattleSaveSeparator+next.BattleLabel+BattleSaveSeparator,StringComparison.Ordinal);
            if (end > prefix.Length && summary.Description.StartsWith(prefix,StringComparison.Ordinal))
                next.battleChapter = summary.Description[prefix.Length..end];
        }
        next.ReadBattleProgress(r);
        next.ReadScriptState(r);
        next.ReadInventory(r);
        next.ReadBattleMap(r);
        next.ReadChronicle(r);
        next.ReadCombatState(r);
        next.ReadCheckpoint(r);
        if (stream.Position != stream.Length) throw new InvalidDataException("战役存档尾部数据无效。");
        if (!next.CanSaveAt(point,ignoreScriptPermission:true) || point == SavePoint.Town && !next.BeginStory(directory).WaitsForInput)
            throw new InvalidDataException("存档中的战役阶段与恢复位置不符。");
        if (next.World.SavingPermission != 1) next.World.SavingPermission = 1; // Native load hook 0x4D0C29.
        // The generator ignores the high bit. Change a low bit after restoring the saved deployment.
        if (rerollOnLoad && point == SavePoint.Battle && !next.Stopped)
            next.combat.RandomState ^= (uint)RandomNumberGenerator.GetInt32(1,int.MaxValue);
        next.AwaitingProgressAfterLoad = point == SavePoint.Battle && !next.Stopped;
        return new(next,point);
    }

    private void WriteDeployment(BinaryWriter w)
    {
        w.Write(BattleNumber);
        w.Write(sortie.Length);
        foreach (var member in sortie) { w.Write(member.Person); w.Write(member.Level); }
        w.Write(originalDigest);
        w.Write(deployment.EntryFlags);
        foreach (int value in deployment.EntryVariables) w.Write(value);
        if (deployment.EntryRandomState is uint seed) w.Write(seed);
    }

    private static CampaignSession ReadDeployment(BinaryReader r,string directory)
    {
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
        return new CampaignSession(directory,number,party,events,formation:events.Deployment!.Restore(r));
    }

    private void WriteScriptState(BinaryWriter w)
    {
        w.Write(Flags.Count);
        foreach (int flag in Flags.Order()) w.Write(flag);
        WriteIntMap(w,variables);
    }

    private void ReadScriptState(BinaryReader r)
    {
        int flags = ReadIntInRange(r,0,65536);
        for (int i = 0; i < flags; i++) Flags.Add(r.ReadInt32());
        ReadIntMap(r,variables);
        if ((uint)Climate >= WeatherTable.GetLength(0)) throw new InvalidDataException("存档中的战场气候无效。");
        if (!variables.ContainsKey(3980)) throw new InvalidDataException("存档缺少舍命持有者记录。");
    }

    private void WriteInventory(BinaryWriter w)
    {
        WriteIntMap(w,World.Inventory.Stacks);
        World.Inventory.WriteEquipment(w);
    }

    private void ReadInventory(BinaryReader r)
    {
        var stacks = World.Inventory.Stacks;
        ReadIntMap(r,stacks);
        foreach (var (id,count) in stacks)
        {
            if (id is < 87 or >= 104 || count < 0)
                throw new InvalidDataException("存档中的库存记录无效。");
        }
        World.Inventory.ReadEquipment(r);
    }

    private void WriteChronicle(BinaryWriter w)
    {
        w.Write(Chronicle.Count);
        foreach (var entry in Chronicle) { w.Write(entry.Id); w.Write(entry.Category); w.Write(entry.Text); }
    }

    private void ReadChronicle(BinaryReader r)
    {
        int lines = ReadIntInRange(r,0,65536);
        for (int i = 0; i < lines; i++) Chronicle.Add(new(r.ReadInt32(),r.ReadByte(),r.ReadString()));
    }

    private void WriteCheckpoint(BinaryWriter w)
    {
        w.Write((byte)Outcome);
        w.Write((byte)Phase);
        if (Outcome == BattleOutcome.Victory) w.Write(VictoryText ?? "战斗胜利");
        Story.Write(w);
    }

    private void ReadCheckpoint(BinaryReader r)
    {
        Outcome = (BattleOutcome)r.ReadByte();
        Phase = (BattlePhase)r.ReadByte();
        if (!Enum.IsDefined(Outcome) || !Enum.IsDefined(Phase))
            throw new InvalidDataException("存档中的战役阶段无效。");
        if (Outcome == BattleOutcome.Victory) VictoryText = r.ReadString();
        Story = StoryCheckpoint.Read(r);
    }

    private static void WriteIntMap(BinaryWriter w,Dictionary<int,int> values)
    {
        w.Write(values.Count);
        foreach (var (key,value) in values.OrderBy(pair => pair.Key))
        {
            w.Write(key);
            w.Write(value);
        }
    }

    private static void ReadIntMap(BinaryReader r,Dictionary<int,int> values)
    {
        int count = ReadIntInRange(r,0,65536);
        values.Clear();
        for (int i = 0; i < count; i++) values.Add(r.ReadInt32(),r.ReadInt32());
    }

    private static int ReadIntInRange(BinaryReader r,int min,int max)
    {
        int value = r.ReadInt32();
        return value >= min && value <= max ? value : throw new InvalidDataException("战场存档数值超出范围。");
    }
}
