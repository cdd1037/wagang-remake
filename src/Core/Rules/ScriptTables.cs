using System;
using System.Collections.Generic;
using Wagang.Original;

namespace Wagang.Rules;

// The two S_11 dword updates and S_12's overlapping word copies address these byte ranges.
internal sealed class ScriptTables
{
    private const int Families = 0x43f4ac, RiverName = 0x48c44c;
    private readonly Dictionary<int,byte> original;
    private readonly Dictionary<int,int> changes;

    internal ScriptTables(NativeResources engine,Dictionary<int,int> changes)
    {
        this.changes = changes;
        original = [];
        foreach (var (start,length) in new[] {(Families,30),(0x43ffec,4),(RiverName,8)})
            for (int i = 0; i < length; i++) original.Add(start+i,engine.ByteAt(start+i));
    }

    private ScriptTables(Dictionary<int,byte> original,Dictionary<int,int> changes)
    {
        this.original = original;
        this.changes = changes;
    }

    internal ScriptTables Fork(Dictionary<int,int> values) => new(original,values);
    // The standalone battle entry skips R_00's initialization. Older saves can omit these EVs too.
    internal void FillUnassignedSkillHolders()
    {
        for (int i = 3970; i <= 3999; i++) changes.TryAdd(i,1024);
    }
    internal int SelfSacrificeHolder => changes[3980];
    internal bool Contains(int address) => original.ContainsKey(address);
    internal byte Read(int address) => (byte)changes.GetValueOrDefault(address,original[address]);
    internal int MovementClass(int family) => Read(Families+family);
    internal string TerrainName(int id,string fallback)
    {
        if (id != 13) return fallback;
        Span<byte> text = stackalloc byte[8];
        int length = 0;
        while (length < text.Length && (text[length] = Read(RiverName+length)) != 0) length++;
        return OriginalText.Gbk.GetString(text[..length]);
    }
}
