using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal readonly record struct CombatReading(int HP,int MaxHP,int MP,int MaxMP,int Level,int Experience,
    int WeaponLevel,int WeaponExperience,int ArmorLevel,int ArmorExperience);

internal readonly record struct GrowthChange(int Person,CombatReading Before,CombatReading After,
    int WeaponGain = 0,int ArmorGain = 0);

internal readonly record struct StrikeFacing(int AttackerBefore,int AttackDirection,int DefenderBefore,int ReactionDirection);

internal readonly record struct CombatHit(int Attacker,int Defender,CombatReading Before,int RemainingHP,
    bool Critical,int StatusBefore,bool Secondary = false,IReadOnlyList<GrowthChange>? Growth = null,int StatusAfter = 0)
{
    public int Damage => Before.HP-RemainingHP;
    public bool TurnsDefender => !Secondary && Before.HP > 0 && Damage == 0 && MagicLoss == 0;
    public StrikeFacing? Facing { get; init; }
    public int MagicLoss { get; init; }
    public int SilentMagicLoss { get; init; }
    public int ArmorGain { get; init; }
    public CombatReading ArmorBefore { get; init; }
    public AttackTechnique? Technique { get; init; }
    public int? CriticalText { get; init; }
    public bool MovementLowered { get; init; }
    public int BunHealing { get; init; }
    public GrowthChange? LifeDrain { get; init; }
    public int? AttackerActionFlagsBefore { get; init; }
}

internal sealed partial class CombatEngine
{
    internal CombatReading Reading(int person)
    {
        var u = units[person];
        return new(u.Health,u.MaxHealth,u.Magic,u.MaxMagic,u.Level,u.Experience,
            u.Gear.Level(0),u.Gear.Experience(0),u.Gear.Level(1),u.Gear.Experience(1));
    }

    internal GrowthChange[] RecordGrowth(IEnumerable<int> participants,Action award)
    {
        var before = participants.Distinct().Where(id => units[id].Deployment.Side == 0)
            .ToDictionary(id => id,Reading);
        award();
        return before.Select(pair => new GrowthChange(pair.Key,pair.Value,Reading(pair.Key)))
            .Where(change => change.Before != change.After).ToArray();
    }
}
