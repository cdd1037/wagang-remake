using System;
using System.Collections.Generic;
using Wagang.Original;

namespace Wagang.Rules;

// The two S_11 dword updates and S_12's overlapping word copies address these byte ranges.
internal sealed class ScriptTables
{
    private const int Families = 0x43f4ac, RiverName = 0x48c44c, StrategyPowerTable = 0x43c35c;
    private const int GradeBonusCounter = 0x4cf2b8;
    private const int ConsecutiveStrategy = 0x4d0d61;
    private const int AttackAreas = 0x409191;
    internal const int GrudgeCounters = 0x55a500, StrikeTargetIndex = 0x55a6cc;
    private readonly Dictionary<int,byte> original;
    private readonly Dictionary<int,int> changes;

    internal ScriptTables(NativeResources engine,Dictionary<int,int> changes)
    {
        this.changes = changes;
        original = [];
        foreach (var (start,length) in new[] {(Families,30),(GradeBonusCounter,4),(ConsecutiveStrategy,4),(0x43ffec,4),(RiverName,8),(StrategyPowerTable,66),(AttackAreas,53),(ScriptWorld.LastRangeUnit,4)})
            for (int i = 0; i < length; i++) original.Add(start+i,engine.ByteAt(start+i));
    }

    private ScriptTables(Dictionary<int,byte> original,Dictionary<int,int> changes)
    {
        this.original = original;
        this.changes = changes;
    }

    internal ScriptTables Fork(Dictionary<int,int> values) => new(original,values);
    // The standalone battle entry skips R_00's initialization.
    internal void FillUnassignedSkillHolders()
    {
        for (int i = 3970; i <= 3999; i++) changes.TryAdd(i,1024);
    }
    internal int SelfSacrificeHolder => changes[3980];
    internal bool GuanshiActive => (byte)changes.GetValueOrDefault(3223) >= 3;
    internal int AxeTraining => (byte)changes.GetValueOrDefault(3185);
    internal bool SecondCast { get => Read(ConsecutiveStrategy) != 0; set => changes[ConsecutiveStrategy] = value ? 1 : 0; }
    internal int GradeBonus { get => Read(GradeBonusCounter); set => changes[GradeBonusCounter] = (byte)value; }
    internal bool BoostsLevelGrowth => (byte)changes.GetValueOrDefault(3184) == 4;
    internal bool Contains(int address) => original.ContainsKey(address);
    internal byte Read(int address) => (byte)changes.GetValueOrDefault(address,original[address]);
    internal int MovementClass(int family) => Read(Families+family);
    internal int ClassAttackArea(int cls) => Read(AttackAreas+cls);

    // 0x44D158 selects the spirit bonuses by deployment slot, including a separate friendly slot group.
    internal int BattleStatPercent(int slot,byte stage) => stage switch
    {
        > 3 => slot < 15 && (byte)changes.GetValueOrDefault(3000) != 0 ? (byte)changes.GetValueOrDefault(3001) : 120,
        < 3 => slot >= 35 && (byte)changes.GetValueOrDefault(3002) != 0 ? (byte)changes.GetValueOrDefault(3003) : 80,
        _ => 100
    };

    internal bool SecondStrike { get => changes.GetValueOrDefault(ScriptWorld.AttackSlots+0x608) != 0; set => SetSecondStrike(value,false); }
    internal void SetSecondStrike(bool value,bool siegeHelper) =>
        changes[(siegeHelper ? ScriptWorld.HelperAttackSlots : ScriptWorld.AttackSlots)+0x608] = value ? 1 : 0;
    internal int Grudge(int slot) => (byte)changes.GetValueOrDefault(GrudgeCounters+slot);
    internal void CountPhysicalHit(int slot) => changes[GrudgeCounters+slot] = Math.Min(255,Grudge(slot)+1);
    internal int PreviousStrikeTarget
    {
        get => (byte)changes.GetValueOrDefault(StrikeTargetIndex);
        set
        {
            changes[StrikeTargetIndex] = value;
            for (int i = 1; i < 4; i++) changes.Remove(StrikeTargetIndex+i);
        }
    }
    internal void ClearGrudge(int first,int end)
    {
        for (int slot = first; slot < end; slot++) changes.Remove(GrudgeCounters+slot);
    }
    internal int StrategyPower(int spell) => (uint)spell < 66 ? Read(StrategyPowerTable+spell) : 0;
    internal string TerrainName(int id,string fallback)
    {
        if (id != 13) return fallback;
        Span<byte> text = stackalloc byte[8];
        int length = 0;
        while (length < text.Length && (text[length] = Read(RiverName+length)) != 0) length++;
        return OriginalText.Gbk.GetString(text[..length]);
    }
}
