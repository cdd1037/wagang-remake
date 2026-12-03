using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Wagang.Original;

namespace Wagang.Rules;

// R_01 checkpoints sit between scenes. Story commands operate on a working copy until the scene ends.
internal sealed class AftermathProgress
{
    public int Scene { get; set; }
    public const int SceneCount = 5;
    public int Alignment { get; set; } = 50; // R_00 initial value for the standalone battle entry.
    public byte SystemRecord { get; set; }
    public Dictionary<int,int> Portraits { get; } = [];
    public Dictionary<int,int> PersonBytes { get; } = [];
    public HashSet<int> Recruits { get; } = [];
    public byte[] Source { get; set; } = [];

    public void Write(BinaryWriter w)
    {
        w.Write((byte)Scene);
        w.Write((byte)Alignment);
        w.Write(SystemRecord);
        w.Write(Source);
        foreach (var map in new[] {Portraits,PersonBytes})
        {
            w.Write(map.Count);
            foreach (var (key,value) in map.OrderBy(p => p.Key)) { w.Write(key); w.Write(value); }
        }
        w.Write(Recruits.Count);
        foreach (int person in Recruits.Order()) w.Write(person);
    }

    public static AftermathProgress Read(BinaryReader r)
    {
        var p = new AftermathProgress { Scene = r.ReadByte(), Alignment = r.ReadByte(), SystemRecord = r.ReadByte() };
        if (p.Scene > SceneCount || p.Alignment > 100) throw new InvalidDataException("剧情存档阶段无效。");
        p.Source = p.Scene == 0 ? [] : r.ReadBytes(32);
        int Count()
        {
            int count = r.ReadInt32();
            return count is >= 0 and <= 1024 ? count : throw new InvalidDataException("剧情存档人物数量无效。");
        }
        foreach (var map in new[] {p.Portraits,p.PersonBytes})
            for (int i = Count(); i > 0; i--) map.Add(r.ReadInt32(),r.ReadInt32());
        for (int i = Count(); i > 0; i--) p.Recruits.Add(r.ReadInt32());
        return p;
    }

    public AftermathProgress Copy()
    {
        var copy = new AftermathProgress { Scene = Scene, Alignment = Alignment, SystemRecord = SystemRecord, Source = Source };
        foreach (var p in Portraits) copy.Portraits.Add(p.Key,p.Value);
        foreach (var p in PersonBytes) copy.PersonBytes.Add(p.Key,p.Value);
        copy.Recruits.UnionWith(Recruits);
        return copy;
    }
}

internal sealed class AftermathScene
{
    private readonly EexSection section;
    private readonly Dictionary<string,int> speakers = [];
    private readonly byte[] people;
    internal AftermathProgress Progress { get; }
    internal HashSet<int> Flags { get; }
    internal Dictionary<int,int> Variables { get; }
    internal bool Finished { get; private set; }
    private bool started;
    public string Title => section.Title;
    public int Speaker(string name) => speakers.GetValueOrDefault(name,-1);
    public int Face(int id) => Progress.Portraits.GetValueOrDefault(id,BitConverter.ToUInt16(people,id*32+13));

    internal AftermathScene(string path,AftermathProgress previous,IEnumerable<int> flags,
        Dictionary<int,int> variables,IEnumerable<BattleActor> actors)
    {
        Progress = previous.Copy();
        Flags = new(flags);
        Variables = new(variables);
        byte[] script = File.ReadAllBytes(Path.Combine(path,"R_01.wagan"));
        byte[] digest = SHA256.HashData(script);
        if (Progress.Source.Length != 0 && !Progress.Source.AsSpan().SequenceEqual(digest))
            throw new InvalidDataException("存档使用的战后剧本与当前目录不同。");
        Progress.Source = digest;
        using var r = new BinaryReader(new MemoryStream(script,false));
        section = EexSection.Read(r,previous.Scene,0,0,(_,_) => null)[0];
        people = StoredArchive.ReadEntry(Path.Combine(path,"data.wa"),0,1024*32);
        var encoding = Encoding.GetEncoding(936);
        for (int id = 0; id < people.Length/32; id++)
        {
            var name = people.AsSpan(id*32,13);
            int end = name.IndexOf((byte)0);
            if (end != 0) speakers.TryAdd(encoding.GetString(end < 0 ? name : name[..end]),id);
        }
        if (previous.Scene == 0)
            foreach (var a in actors) Progress.Portraits.TryAdd(a.Data.PersonId,a.Portrait);
    }

    public IEnumerable<EexInstruction> Play(Func<int> answer)
    {
        if (started) throw new InvalidOperationException("本段剧情已开始。");
        started = true;
        for (int pc = 0; pc < section.Body.Length;)
        {
            var op = section.Body[pc++];
            var a = op.Args;
            if (op.SkipTo >= 0)
            {
                bool enter = op.Code switch
                {
                    2 or 0x12 => true,
                    5 => a.All(Flags.Contains) && !op.FlagsOff!.Any(Flags.Contains),
                    0x13 => answer() == a[0],
                    _ => throw BattleScript.Unsupported(op)
                };
                if (!enter) pc = op.SkipTo;
                if (op.Code == 0x12) yield return op;
                continue;
            }
            switch (op.Code)
            {
                case 0x0a: Flags.RemoveWhere(flag => flag < 256); break;
                case 0x08: case 0x0d: break;
                case 0x3a when a[0] == 2:
                    Progress.Alignment = Math.Clamp(Progress.Alignment + (a[1] == 1 ? a[2] : -a[2]),0,100);
                    yield return op;
                    break;
                case 0x77 when a[0] == 2 && a[3] == 0:
                    Variables[a[1]] = a[2] == 2 ? a[4] : Variables.GetValueOrDefault(a[1])+(a[2] == 0 ? a[4] : -a[4]);
                    break;
                case 0x78 when a[3] == 1:
                    if (a[1] == 0) Variables[a[0]] = Face(a[2]);
                    else Progress.Portraits[a[2]] = Variables.GetValueOrDefault(a[0]);
                    break;
                case 0x3b when a[1] == 0: Progress.Recruits.Add(a[0]); break;
                case 0x75: Progress.PersonBytes[a[0]] = a[1]; break;
                case 0x71 when a[0] == 5: Progress.SystemRecord = (byte)Variables.GetValueOrDefault(2699); break;
                default: yield return op; break;
            }
        }
        Finished = true;
    }
}

internal sealed partial class BattleSession
{
    public AftermathProgress Aftermath { get; private set; } = new();
    public bool CanContinueStory => Outcome == BattleOutcome.Victory && Aftermath.Scene < AftermathProgress.SceneCount;
    public AftermathScene BeginStory(string path) => CanContinueStory ? new(path,Aftermath,Flags,variables,Actors) :
        throw new InvalidOperationException("当前没有待播放的战后剧情。");

    public void FinishStory(AftermathScene story)
    {
        if (!CanContinueStory || !story.Finished || story.Progress.Scene != Aftermath.Scene) return;
        Flags.Clear();
        Flags.UnionWith(story.Flags);
        variables.Clear();
        foreach (var p in story.Variables) variables.Add(p.Key,p.Value);
        Aftermath = story.Progress.Copy();
        Aftermath.Scene++;
    }
}
