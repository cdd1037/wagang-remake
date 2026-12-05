using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

// Story checkpoints sit between sections. Story commands operate on a working copy until the scene ends.
internal sealed class AftermathProgress
{
    public TownView? View { get; set; }
    public int Scene { get; set; }
    public int ScriptNumber { get; set; } = 2; // R_01 follows the standalone S_00 entry.
    public int SceneCount { get; set; }
    public int? NextFile { get; set; }
    public bool Ended { get; set; }
    public int Alignment { get; set; } = 50; // R_00 initial value for the standalone battle entry.
    public byte SystemRecord { get; set; }
    public HashSet<int> Recruits { get; } = [];
    public byte[] Source { get; set; } = [];

    public void Write(BinaryWriter w)
    {
        w.Write(View != null);
        View?.Write(w);
        w.Write((byte)Scene);
        w.Write((byte)Alignment);
        w.Write(SystemRecord);
        w.Write(ScriptNumber);
        w.Write(SceneCount);
        w.Write(NextFile ?? -1);
        w.Write(Ended);
        w.Write((byte)Source.Length);
        w.Write(Source);
        w.Write(Recruits.Count);
        foreach (int person in Recruits.Order()) w.Write(person);
    }

    public static AftermathProgress Read(BinaryReader r)
    {
        var p = new AftermathProgress { View = r.ReadBoolean() ? TownView.Read(r) : null, Scene = r.ReadByte(), Alignment = r.ReadByte(), SystemRecord = r.ReadByte() };
        p.ScriptNumber = r.ReadInt32();
        p.SceneCount = r.ReadInt32();
        int next = r.ReadInt32();
        p.NextFile = next < 0 ? null : next;
        p.Ended = r.ReadBoolean();
        int length = r.ReadByte();
        if ((uint)p.ScriptNumber > 199 || (p.ScriptNumber & 1) != 0 || p.SceneCount is < 0 or > 255 ||
            next is < -1 or > 200 || length is not (0 or 32)) throw new InvalidDataException("存档剧本位置无效。");
        p.Source = r.ReadBytes(length);
        if (p.Scene > p.SceneCount || p.Alignment > 100) throw new InvalidDataException("剧情存档阶段无效。");
        int Count()
        {
            int count = r.ReadInt32();
            return count is >= 0 and <= 1024 ? count : throw new InvalidDataException("剧情存档人物数量无效。");
        }
        for (int i = Count(); i > 0; i--) p.Recruits.Add(r.ReadInt32());
        return p;
    }

    public AftermathProgress Copy()
    {
        var copy = new AftermathProgress { View = View, ScriptNumber = ScriptNumber, NextFile = NextFile, SceneCount = SceneCount, Ended = Ended, Scene = Scene, Alignment = Alignment, SystemRecord = SystemRecord, Source = Source };
        copy.Recruits.UnionWith(Recruits);
        return copy;
    }
}

internal sealed partial class AftermathScene
{
    private readonly EexSection[] sections;
    private readonly AftermathProgress origin;
    internal bool StartedFrom(AftermathProgress progress) => ReferenceEquals(origin,progress);
    private readonly BattleSession battle;
    private uint random;
    internal int Gold => World.Gold;
    internal Dictionary<int,int> Items => World.Inventory.Stacks;
    internal List<ChronicleEntry> History { get; } = [];
    internal uint RandomState => random;
    internal AftermathProgress Progress { get; }
    internal HashSet<int> Flags { get; }
    internal Dictionary<int,int> Variables { get; }
    internal ScriptWorld World { get; }
    internal StoredItem? IncomingEquipment { get; private set; }
    internal BattleSession Owner => battle;
    internal bool Finished { get; private set; }
    private bool started;
    public string Title { get; private set; } = "";
    private readonly EexSection? automaticSection;
    public bool HasTownActions { get; }
    public bool WaitsForInput => HasTownActions && automaticSection == null;
    public bool HasSortie => World.Field(0xc02,27) != 0 && sections.Any(s => s.Conditions.Any(i => i.Code == 7));
    public HashSet<int> ClickablePeople() => sections.Where(s => Progress.ScriptNumber != 0 ||
        s.Conditions.Where(i => i.Code == 5).All(i => i.Args.All(Flags.Contains) && !i.FlagsOff!.Any(Flags.Contains)))
        .SelectMany(s => s.Conditions).Where(i => i.Code == 0x2d)
        .Select(i => i.Resolve(World.Memory.Variable).Args[0] & 0xfff).ToHashSet();
    public int Graphic(int id) => World.Field(id,0) ?? 0;

    internal AftermathScene(string path,AftermathProgress previous,IEnumerable<int> flags,
        Dictionary<int,int> variables,BattleSession battle,int? scriptNumber = null)
    {
        origin = previous;
        int number = scriptNumber ?? previous.NextFile ?? previous.ScriptNumber;
        if ((uint)number >= 200 || (number & 1) != 0) throw new InvalidDataException("当前剧本需要战场入口。");
        this.battle = battle;
        random = battle.ScriptRandomState;
        Progress = previous.Copy();
        if (previous.NextFile.HasValue) { Progress.Scene = 0; Progress.Source = []; Progress.View = null; }
        Progress.ScriptNumber = number;
        Progress.NextFile = null;
        Flags = new(flags);
        Variables = new(variables);
        if (previous.NextFile.HasValue || previous.Source.Length == 0) Variables[ScriptWorld.ScenarioCounter] = number;
        World = battle.World.Fork(Variables);
        var file = battle.StoryFile(path,number);
        if (Progress.Source.Length != 0 && !Progress.Source.AsSpan().SequenceEqual(file.Digest))
            throw new InvalidDataException("存档使用的剧情剧本与当前目录不同。");
        Progress.Source = file.Digest;
        Progress.SceneCount = file.Scenes.Length;
        if ((uint)Progress.Scene >= file.Scenes.Length) throw new InvalidDataException("剧情场景编号越界。");
        sections = file.Scenes[Progress.Scene];
        Title = sections.FirstOrDefault()?.Title ?? "";
        HasTownActions = sections.Any(s => s.Conditions.Any(i => i.Code is 7 or 0x2d));
        // A town can have both clickable people and flag-triggered events (e.g. 牛头沟).
        if (HasTownActions && sections.Any(s => !s.Conditions.Any(i => i.Code is 7 or 0x2d)))
        {
            bool sortie = false;
            automaticSection = EexMachine.Select(sections,i => Matches(i,() => 0,-1,ref sortie));
        }
    }

    private bool Matches(EexInstruction raw,Func<int> answer,int clicked,ref bool sortie)
    {
        var test = raw.Resolve(World.Memory.Variable);
        var a = test.Args;
        switch (test.Code)
        {
            case 2: return true;
            case 4: return (answer() == 1 ? 1 : 0) == a[0];
            case 5: return a.All(Flags.Contains) && !test.FlagsOff!.Any(Flags.Contains);
            case 7: bool pending = sortie; sortie = false; return pending;
            case 0x13: return answer() == a[0];
            case 0x2d: return clicked == (a[0] & 0xfff);
            case 0x36: return a[1] == 15 && a[0] is >= 0x57 and <= 0x67
                ? ScriptWorld.Compare(Items.GetValueOrDefault(a[0]),a[2],a[3]) : World.TestAttribute(a,false);
            case 0x37: return ScriptWorld.Compare(a[0] switch { 0 => Gold, 1 => Variables.GetValueOrDefault(ScriptWorld.ScenarioCounter,Progress.ScriptNumber)/2, 2 => Progress.Alignment,
                _ => throw BattleScript.Unsupported(test) },a[1],a[2]);
            case 0x6e: return OpeningCombat.ScriptRoll(ref random,100) < a[0];
            case 0x77: case 0x78: return World.ConditionWrite(test);
            case 0x79: return World.Memory.Compare(a);
            default: throw BattleScript.Unsupported(test);
        }
    }

    public IEnumerable<EexInstruction> Play(Func<int> answer,int clicked = -1,bool sortie = false,int[]? optional = null)
    {
        if (started) throw new InvalidOperationException("本段剧情已开始。");
        started = true;
        if (sortie)
        {
            if (!HasSortie) yield break;
            var party = World.SortiePlan().Select(optional ?? []);
            if (party == null) yield break;
            World.SetSortie(party);
        }
        bool Test(EexInstruction op) => Matches(op,answer,clicked,ref sortie);
        var section = automaticSection ?? EexMachine.Select(sections,Test);
        if (section == null)
        {
            if (sections.Length == 0) { FinishSection(true); }
            yield break;
        }
        Title = section.Title;
        bool advance = sections.Length == 1, exit = false, endFile = false;
        foreach (var op in EexMachine.Run(section,World.Memory,Test))
        {
            var a = op.Args;
            switch (op.Code)
            {
                case 0x16:
                    int category = World.Memory.TakeChronicleCategory();
                    if (category == 0) yield return op;
                    else History.Add(ChronicleEntry.FromScript(category,op.Text));
                    break;
                case 0x0a: World.ClearLocal(Flags); break;
                case 0x08: World.SetInteraction(a[0]); break;
                case 0x0d: advance = true; break;
                case 0x11:
                    Variables[ScriptWorld.ScenarioCounter] = (byte)a[0];
                    endFile = true;
                    break;
                case 0x38: World.ChangeAttribute(a,false); break;
                case 0x3a when a[0] == 0: World.Gold = BattleSession.ResourceChange(Gold,a[1],a[2],9999999); break;
                case 0x3a when a[0] == 1: Variables[0x4b0776] = (byte)a[2]; break;
                case 0x3a when a[0] == 2:
                    if (a[1] != 0 || (uint)a[2] <= 100)
                        Progress.Alignment = BattleSession.ResourceChange(Progress.Alignment,a[1],a[2],100);
                    yield return op;
                    break;
                case 0x06:
                    World.Memory.Write(0x4b09ec,(uint)Math.Max(1,a[1]),1);
                    for (int k = 0; k < 5; k++)
                    {
                        World.Memory.Write(0x4b09f0+4*k,(uint)a[2+k]);
                        World.Memory.Write(0x4b0a04+4*k,(uint)a[7+k]);
                    }
                    World.SetField(0xc02,27,a[0] == 0 ? 0 : 1);
                    break;
                case 0x28: Variables[0x4b0772] = a[0]; World.SetField(0xc02,27,0); break;
                case 0x4b:
                    if ((uint)a[0] < 15 && World.Memory.Read(0x55e9d4) != 0)
                    {
                        int at = 0x55e9d8+3*a[0];
                        World.Memory.Write(at,(uint)a[1],1);
                        World.Memory.Write(at+1,(uint)a[2],1);
                        World.Memory.Write(at+2,(uint)(0xff00 | (byte)a[4]),2);
                    }
                    break;
                case 0x20: World.SetPortraitFlags(a[0]); break;
                case 0x3e: World.Equip(a,false); break;
                case 0x52: World.ChangeClass(a[0],a[1]); break;
                case 0x0b:
                    if (a[1] == 0) Flags.Remove(a[0]); else Flags.Add(a[0]);
                    break;
                case 0x78:
                    World.Transfer(a);
                    break;
                case 0x0c: exit = true; break;
                case 0x6a: case 0x0f:
                    if (op.Code == 0x0f && (uint)a[0] < 3) battle.SystemFile?.WriteByte(a[0],1);
                    Progress.Ended = true;
                    yield return op;
                    Finished = true;
                    yield break;
                case 0x3b when a[1] is 255 or 65535:
                    foreach (var piece in World.LeaveParty(a[0],Progress.Recruits))
                    {
                        IncomingEquipment = piece;
                        yield return op;
                        IncomingEquipment = null;
                    }
                    break;
                case 0x3b:
                    World.Join(a,Progress.Recruits,ref random);
                    break;
                case 0x3d:
                    if ((uint)a[0] < 104)
                    {
                        IncomingEquipment = World.OfferGift(a[0],a[1]);
                        yield return op;
                        IncomingEquipment = null;
                        World.RecordCollection(a[0]);
                    }
                    break;
                case 0x6f: World.RemoveItem(a[0]); break;
                case 0x67:
                    Variables[0x4b0776] = (byte)Math.Max(0,a[0]-1);
                    yield return op;
                    break;
                case 0x74: Variables[0x4ce004] = a[0]; break;
                case 0x71 when a[0] is 0 or 4:
                    World.Memory.Set(4088,OpeningCombat.ScriptRoll(ref random,World.Memory.Variable(4088)));
                    break;
                case 0x75: World.SetField(a[0],27,a[1]); break;
                case 0x71 when a[0] == 5: World.WriteSystemRecord(Progress); break;
                default: yield return op; break;
            }
        }
        if (!exit && endFile && !advance) Progress.NextFile = Variables[ScriptWorld.ScenarioCounter]+1;
        FinishSection(advance && !exit);
    }

    private void FinishSection(bool advance)
    {
        if (advance) Progress.Scene++;
        if (Progress.Scene == Progress.SceneCount) Progress.NextFile ??= Variables.GetValueOrDefault(ScriptWorld.ScenarioCounter,Progress.ScriptNumber)+1;
        Finished = true;
    }
}

internal sealed partial class BattleSession
{
    private EexScenario? storyFile;
    internal EexScenario StoryFile(string path,int number) => storyFile = EexScenario.Load(path,number,storyFile);
    internal uint ScriptRandomState => combat.RandomState;
    public AftermathProgress Aftermath { get; private set; } = new();
    public bool CanContinueStory => Outcome == BattleOutcome.Victory && !Aftermath.Ended && (Aftermath.NextFile is {} next ? next < 200 && (next & 1) == 0 : Aftermath.Source.Length == 0 || Aftermath.Scene < Aftermath.SceneCount);
    public AftermathScene BeginStory(string path) => CanContinueStory ? new(path,Aftermath,Flags,variables,this) :
        throw new InvalidOperationException("当前没有待播放的战后剧情。");

    internal void BeginPrologue()
    {
        if (BattleNumber != 1 || Stopped) throw new InvalidOperationException("序章需要新的首战会话。");
        Outcome = BattleOutcome.Victory;
        Aftermath = new AftermathProgress { ScriptNumber = 0 };
        // The standalone battle bootstrap already includes Guan Yi. The prologue joins him itself.
        World.SetField(Opening.LeaderId,16,1);
    }

    internal bool FinishPrologue()
    {
        if (Aftermath.ScriptNumber != 0 || Aftermath.NextFile != 1) return false;
        var prologue = Aftermath;
        Aftermath = new AftermathProgress { Alignment = prologue.Alignment, SystemRecord = prologue.SystemRecord };
        Aftermath.Recruits.UnionWith(prologue.Recruits);
        Flags.RemoveWhere(flag => flag < 256);
        variables[ScriptWorld.ScenarioCounter] = BattleNumber;
        World.Memory.ResetBattleVariables();
        foreach (var actor in Actors.Where(a => a.Data.Side == 0)) RestoreDeployment(actor);
        Outcome = BattleOutcome.InProgress;
        return true;
    }

    public void FinishStory(AftermathScene story)
    {
        if (!CanContinueStory || !story.Finished || story.Owner != this || !story.StartedFrom(Aftermath)) return;
        Flags.Clear();
        Flags.UnionWith(story.Flags);
        variables.Clear();
        foreach (var p in story.Variables) variables.Add(p.Key,p.Value);
        story.World.CommitFields(World);
        foreach (var actor in Actors) World.RefreshActor(actor);
        foreach (var entry in story.History) entry.ApplyTo(Chronicle);
        Aftermath = story.Progress.Copy();
        Gold = story.Gold;
        combat.RandomState = story.RandomState;
    }
}
