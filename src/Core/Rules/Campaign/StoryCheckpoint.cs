using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Wagang.Rules;

// Story checkpoints sit between sections. Story commands operate on a working copy until the scene ends.
internal sealed class StoryCheckpoint
{
    public TownView? View { get; set; }
    public int Scene { get; set; }
    public int ScriptNumber { get; set; }
    public int SceneCount { get; set; }
    public int? NextFile { get; set; }
    public bool Ended { get; set; }
    public int Alignment { get; set; } = 50;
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

    public static StoryCheckpoint Read(BinaryReader r)
    {
        var p = new StoryCheckpoint { View = r.ReadBoolean() ? TownView.Read(r) : null, Scene = r.ReadByte(), Alignment = r.ReadByte(), SystemRecord = r.ReadByte() };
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

    public StoryCheckpoint Copy()
    {
        var copy = new StoryCheckpoint { View = View, ScriptNumber = ScriptNumber, NextFile = NextFile, SceneCount = SceneCount, Ended = Ended, Scene = Scene, Alignment = Alignment, SystemRecord = SystemRecord, Source = Source };
        copy.Recruits.UnionWith(Recruits);
        return copy;
    }
}
