using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed partial class StoryScene
{
    private readonly EexSection[] sections;
    private readonly StoryCheckpoint origin;
    internal bool StartedFrom(StoryCheckpoint progress) => ReferenceEquals(origin,progress);
    private readonly CampaignSession battle;
    private uint random;
    internal int Gold => World.Gold;
    internal Dictionary<int,int> Items => World.Inventory.Stacks;
    internal List<ChronicleEntry> History { get; } = [];
    internal uint RandomState => random;
    internal StoryCheckpoint Progress { get; }
    internal HashSet<int> Flags { get; }
    internal Dictionary<int,int> Variables { get; }
    internal ScriptWorld World { get; }
    internal StoredItem? IncomingEquipment { get; private set; }
    internal CampaignSession Owner => battle;
    internal bool Finished { get; private set; }
    private bool started;
    public string Title { get; private set; } = "";
    private EexSection? automaticSection;
    private (int Offset,EexSection Section,bool FlagsChanged)? abort;
    private HashSet<int>? resumedAborts;

    internal int PendingClick { get; private set; } = -1;
    internal bool TimedActorDelay => Progress.ScriptNumber == 32 && Progress.Scene == 1 &&
        (Title is "张千出现" or "张千消失") && World.TownInteractionEnabled;

    internal void ClickDuringDelay(int person)
    {
        // R_16 jumps from the disappearance section back into an appearance. Flag 24
        // stays set during the gap and is cleared before the next actor is placed.
        if (TimedActorDelay && !Flags.Contains(24) && person == 156) PendingClick = person;
    }

    internal StoryScene? AutomaticContinuation(string directory)
    {
        if (abort is not {} stopped || HasTownActions || !battle.CanContinueStory ||
            battle.Story.Scene != Progress.Scene || battle.Story.ScriptNumber != Progress.ScriptNumber) return null;
        resumedAborts ??= [];
        if (!resumedAborts.Add(stopped.Offset)) return null;
        var next = battle.BeginStory(directory);
        next.resumedAborts = resumedAborts;
        bool sortie = false;
        next.automaticSection = EexMachine.Select(next.sections,i => next.Matches(i,-1,ref sortie));
        if (next.automaticSection == null || (next.automaticSection == stopped.Section && !stopped.FlagsChanged))
            return null;
        return next;
    }
    public bool HasTownActions { get; }
    public bool WaitsForInput => HasTownActions && automaticSection == null;
    public bool HasSortie => World.Field(0xc02,27) != 0 && sections.Any(s => s.Conditions.Any(i => i.Code == 7));
    public HashSet<int> ClickablePeople() => sections.Where(s => Progress.ScriptNumber != 0 ||
        s.Conditions.Where(i => i.Code == 5).All(i => i.MatchesFlags(Flags)))
        .SelectMany(s => s.Conditions).Where(i => i.Code == 0x2d)
        .Select(i => i.Resolve(World.Memory.Variable).Args[0] & 0xfff).ToHashSet();
    public int Graphic(int id) => World.Field(id,0) ?? 0;

    internal async Task<int> ChooseOption(EexInstruction menu,Func<Task<int>> choose,Func<string,Task<bool>> confirm)
    {
        int choice = await choose();
        if (Progress.ScriptNumber != 80 || menu.Offset != 0x2bca || menu.Text != "提供仙果\n无能为力" || choice != 1)
            return choice;

        var fruit = Enumerable.Range(98,6).Select(id => (Name:battle.ItemName(id),Count:Math.Min(10,Items.GetValueOrDefault(id)))).ToArray();
        if (fruit.All(f => f.Count == 10)) return choice;
        string amounts = string.Join("、",fruit.Select(f => $"{f.Name}×{f.Count}"));
        string message = $"仙果需要每种十个，现有数量不足。\n这次会交出：{amounts}。\n仍要交付吗？";
        while (!await confirm(message))
        {
            choice = await choose();
            if (choice != 1) break;
        }
        return choice;
    }

    internal StoryScene(string path,StoryCheckpoint previous,IEnumerable<int> flags,
        Dictionary<int,int> variables,CampaignSession battle,int? scriptNumber = null,int pendingClick = -1)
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
            // Poll once with the live click. In R_16 the hit section follows the timeout
            // section and wins the normal last-matching-header selection.
            automaticSection = EexMachine.Select(sections,i => Matches(i,pendingClick,ref sortie));
        }
    }

    private bool Matches(EexInstruction raw,int clicked,ref bool sortie)
    {
        var test = raw.Resolve(World.Memory.Variable);
        var a = test.Args;
        switch (test.Code)
        {
            case 7: bool pending = sortie; sortie = false; return pending;
            case 0x2d: return clicked == (a[0] & 0xfff);
            case 0x6e: return CombatEngine.ScriptRoll(ref random,100) < a[0];
            default: return World.TestCondition(test,Flags,Progress);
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
        bool Test(EexInstruction op) => Matches(op,clicked,ref sortie);
        var section = automaticSection ?? EexMachine.Select(sections,Test);
        if (section == null)
        {
            if (sections.Length == 0) { FinishSection(true); }
            yield break;
        }
        Title = section.Title;
        bool advance = sections.Length == 1, exit = false, endFile = false;
        foreach (var op in EexMachine.Run(section,World.Memory,Test,answer))
        {
            var a = op.Args;
            switch (op.Code)
            {
                case 0x16:
                    int category = World.Memory.TakeChronicleCategory();
                    if (category == 0) yield return op;
                    else History.Add(ChronicleEntry.FromScript(category,op.Text));
                    break;
                case 0x0d: World.SetInteraction(0); advance = true; break;
                case 0x11:
                    Variables[ScriptWorld.ScenarioCounter] = (byte)a[0];
                    endFile = true;
                    break;
                case 0x38: World.ChangeAttribute(a); break;
                case 0x3a when (uint)a[0] <= 2:
                    World.ChangeResource(a,Progress);
                    if (a[0] == 2) yield return op;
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
                case 0x28: World.SetField(0xc02,27,0); break;
                case 0x4b:
                    if ((uint)a[0] < 15 && World.Memory.Read(0x55e9d4) != 0)
                    {
                        int at = 0x55e9d8+3*a[0];
                        World.Memory.Write(at,(uint)a[1],1);
                        World.Memory.Write(at+1,(uint)a[2],1);
                        World.Memory.Write(at+2,(uint)(0xff00 | (byte)a[4]),2);
                    }
                    break;
                case 0x27 when a[0] is >= 0 and <= 2:
                    // 0x5260C0 selects the image bank when the scene changes.
                    int imageArgument = 1+a[0];
                    int image = a[imageArgument];
                    var sceneArgs = (int[])a.Clone();
                    sceneArgs[imageArgument] = (byte)World.Memory.Variable(1017) == 1
                        ? unchecked((ushort)(image+0x100)) : (byte)image;
                    yield return op with { Args = sceneArgs };
                    break;
                case 0x0b:
                    if (a[1] == 0) Flags.Remove(a[0]); else Flags.Add(a[0]);
                    break;
                case 0x78:
                    World.Transfer(a);
                    break;
                case 0x0c:
                    abort = (op.Offset,section,!Flags.SetEquals(battle.Flags));
                    exit = true;
                    break;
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
                case 0x67:
                    Variables[0x4b0776] = (byte)Math.Max(0,a[0]-1);
                    yield return op;
                    break;
                case 0x71 when a[0] is 0 or 4:
                    World.Memory.Set(4088,CombatEngine.ScriptRoll(ref random,World.Memory.Variable(4088)));
                    break;
                case 0x71 when a[0] == 5: World.WriteSystemRecord(Progress); break;
                default:
                    if (!World.ApplyCommonCommand(op,Flags)) yield return op;
                    break;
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
