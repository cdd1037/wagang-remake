using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal sealed record StrategyImpact(BattleActor Unit, int HealthChange, string Description,
    bool Poison = false, int RaisedStats = 0, int LoweredStats = 0);
internal sealed record StrategyCast(BattleActor Caster, BattleStrategy Spell, IReadOnlyList<StrategyImpact> Impacts)
{
    public StrategyImpact[] SettlementOrder { get; } = Impacts.OrderBy(i => i.Unit.Position.Y)
        .ThenBy(i => i.Unit.Position.X).ToArray();
    public int AbsorbedHealth => Spell.Id == 20 ? -SettlementOrder[0].HealthChange : 0;
}

internal sealed record BattleStrategy(int Id, string Name, int Effect, int Side, int Range, int Area, int Mp,int Icon,
    byte[] LearningLevels)
{
    private static readonly string[] Effects = "攻击(火) 攻击(水) 攻击(地) 攻击(风) 攻击 吸收HP 吸收MP 能力下降 防御下降 反应下降 士气下降 能力上升 防御上升 反应上升 士气上升 混乱 中毒 麻痹 穷计 恢复HP 恢复MP 恢复状态 再次行动 气候变化 谜 兵法 全部上升 机动上升".Split();
    public string EffectName => Effects[Effect];

    public static BattleStrategy[] Load(string directory)
    {
        // 0x40DDAF reads 70-byte records. 0x465A40 enumerates the first 68 of the 73 stored records.
        byte[] data = StoredArchive.ReadEntry(Path.Combine(directory,"data.wa"),5,73*70);
        if (data.Length < 68 * 70) throw new InvalidDataException("策略表不完整。");
        var result = new BattleStrategy[68];
        for (int i = 0; i < result.Length; i++)
        {
            var row = data.AsSpan(i * 70,70);
            result[i] = new(i, OriginalText.ReadField(row[..10]),
                row[11],row[12],row[13],row[14],row[15],row[16],row[17..].ToArray());
        }
        return result;
    }
}

internal sealed partial class BattleSession
{
    internal readonly BattleStrategy[] strategies;
    private int currentWeatherLevel;
    private StrategyCast? pendingCast;
    private static readonly byte[,] WeatherTable =
    {
        {0,0,0,1,2,3}, {0,0,0,0,1,2}, {0,1,2,2,3,3}, {0,0,1,1,4,4}, {0,1,4,4,4,4}
    };

    public int WeatherKind => WeatherTable[Opening.Climate,currentWeatherLevel];
    private void AdvanceWeather()
    {
        int position = currentWeatherLevel + 1;
        position += Math.Sign(combat.Roll(8) - position);
        currentWeatherLevel = (position + 5) % 6;
    }

    public IReadOnlyList<BattleStrategy> LearnedStrategies(BattleActor actor) =>
        LearnedStrategies(actor.Data.ClassId,actor.Level);

    internal IReadOnlyList<BattleStrategy> LearnedStrategies(int cls,int level) =>
        strategies.Where(s => Learned(cls,level,s)).ToArray();

    private static bool Learned(BattleActor actor,BattleStrategy spell) => Learned(actor.Data.ClassId,actor.Level,spell);

    private static bool Learned(int cls,int actorLevel,BattleStrategy spell)
    {
        int level = spell.LearningLevels[cls];
        return level > 0 && level <= actorLevel;
    }

    // All strategies available to the opening deployment and to the hero's current class as he gains levels.
    internal static bool SupportsStrategy(BattleStrategy spell) =>
        spell.Id is 0 or 2 or 5 or 10 or 15 or 20 or 25 or 27 or 33 or 39 or 49 or 55 or 61 or 63;

    // wagan.wa 0x5281C0 preserves the map-wide code. Only Su Lie receives the override.
    public static int EffectiveCastRange(BattleActor caster,BattleStrategy spell) =>
        caster.Data.PersonId == 35 && spell.Range != 10 ? 13 : spell.Range;

    public bool CanCastAt(BattleActor caster,Cell from,BattleStrategy spell,BattleActor target)
    {
        if (!caster.Active || !target.Active || (caster.Status & (4|8|0x40)) != 0 || caster.MP < spell.Mp
            || !SupportsStrategy(spell) || !Learned(caster,spell)) return false;
        bool ally = (caster.Data.Side >= 2) == (target.Data.Side >= 2);
        if (ally != (spell.Side == 1)) return false;
        var dest = target == caster ? from : target.Position;
        if (spell.Id is 61 or 63 && caster != target) return false;
        if (!OpeningCombat.InRange(EffectiveCastRange(caster,spell),dest.X-from.X,dest.Y-from.Y,ally)) return false;
        int pid = caster.Data.PersonId;
        if (spell.Effect == 0 && WeatherKind > 1 && combat.EquipmentEffect(pid,50) == null) return false;
        if (!FitsTerrain(spell,Terrain(dest)) && combat.EquipmentEffect(pid,50) == null) return false;
        if (caster.Data.PlayerControlled) return true;
        return spell.Id switch
        {
            20 => caster.HP < caster.MaxHP,
            25 => combat.Buff(target.Data.PersonId,4) != 2,
            27 => combat.Buff(target.Data.PersonId,0) != 2,
            33 => (target.Status & 16) == 0,
            39 => target.HP < target.MaxHP,
            49 => combat.Buff(target.Data.PersonId,3) < 4,
            55 => combat.Buff(target.Data.PersonId,1) < 4,
            61 => combat.Buff(target.Data.PersonId,0) < 4,
            _ => true
        };
    }

    private static bool FitsTerrain(BattleStrategy spell, byte t) => spell.Effect switch
    {
        0 => t is 0 or 1 or 2 or 8 or 16 or >= 18 and <= 24,
        1 => t is >= 7 and <= 10 or 13,
        2 => t is 3 or 4,
        3 => t is 0 or 1 or 3 or 4 or >= 7 and <= 10 or 13,
        _ => true
    };

    private int StrategyDamage(BattleActor caster, BattleStrategy spell, BattleActor target)
    {
        int casterId = caster.Data.PersonId, targetId = target.Data.PersonId;
        int power = spell.Id switch { 0 or 5 => 75, 2 or 10 => 50, 15 or 20 or 33 => 70, _ => 0 };
        int damage = Math.Max(0,caster.Level + 45 + (combat.Stat(casterId,2)-combat.Stat(targetId,2))/3) * power/100;
        damage = target.Data.ClassId switch
        {
            39 => damage * 9/10, 42 or 43 or 49 or 50 => damage * 11/10, 45 => damage * 13/10, _ => damage
        };
        if (spell.Id == 20 && caster.Data.Family == 12) damage *= 2;
        if (spell.Effect is 0 or 3)
            damage += damage * (combat.EquipmentEffect(casterId,spell.Effect == 0 ? 47 : 48) ?? 0) / 100;
        return damage - damage * (combat.EquipmentEffect(targetId,59) ?? 0) / 100;
    }

    public int PreviewStrategyAmount(BattleActor caster,BattleStrategy spell,BattleActor target) => spell.Id switch
    {
        39 => Math.Min(target.MaxHP-target.HP,60+combat.Stat(caster.Data.PersonId,2)/8),
        0 or 2 or 5 or 10 or 15 or 20 or 33 => Math.Clamp(StrategyDamage(caster,spell,target),1,Math.Max(1,target.HP)),
        _ => 0
    };

    internal int SpellHitChance(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        int c = caster.Data.PersonId,t = target.Data.PersonId;
        if (spell.Id is 39 or 49 or 55 or 61 or 63 || (target.Status & 8) != 0) return 100;
        int a = combat.Stat(c,2) + combat.Stat(c,4), b = Math.Max(3,combat.Stat(t,2)+combat.Stat(t,4));
        int chance = a >= 2*b ? 100 : a >= b ? 90+(a-b)*10/b
            : a >= b/2 ? 60+(a-b/2)*30/(b/2) : 30+Math.Max(0,a-b/3)*30/(b/3);
        chance = spell.Id switch
        {
            2 or 25 or 33 => chance*9/10, 27 => chance*4/5, 20 => chance*3/5, _ => chance
        };
        if (spell.Id == 20 && caster.Data.Family == 12) chance = chance * 3/2;
        chance = Math.Min(100,chance + (combat.EquipmentEffect(c,52) ?? 0));
        chance -= (combat.EquipmentEffect(t,54) ?? 0) + (combat.EquipmentEffect(t,55) ?? 0);
        return Math.Clamp(chance,0,100);
    }

    private bool SpellHits(BattleActor caster,BattleStrategy spell,BattleActor target) =>
        combat.RollPercent() < SpellHitChance(caster,spell,target);

    private StrategyCast CastStrategy(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        // The native area table lists the centre first, then north, west, east and south.
        var targets = new List<BattleActor> { target };
        if (spell.Area == 1)
        {
            var (x,y) = target.Position;
            foreach (Cell cell in new Cell[] { (x,y-1),(x-1,y),(x+1,y),(x,y+1) })
                if (At(cell) is {} unit && (unit.Data.Side >= 2) == (target.Data.Side >= 2)
                    && (FitsTerrain(spell,Terrain(cell)) || combat.EquipmentEffect(caster.Data.PersonId,50) != null))
                    targets.Add(unit);
        }
        caster.Face(caster.Position,target.Position);
        if (pendingCast != null) throw new InvalidOperationException("上一次策略尚未结算。");
        variables[ScriptWorld.CombatPerson] = caster.Data.PersonId;
        var impacts = targets.Select(unit => RollImpact(caster,spell,unit)).ToArray();
        return pendingCast = new(caster,spell,impacts);
    }

    public IReadOnlyList<GrowthChange> FinishCast(StrategyCast cast)
    {
        if (!ReferenceEquals(cast,pendingCast)) return [];
        var before = EventUnits();
        var caster = cast.Caster;
        var results = new List<(int Person,bool Killed,bool Hurt)>();
        foreach (var hit in cast.SettlementOrder)
        {
            var unit = hit.Unit;
            int pid = unit.Data.PersonId;
            combat.ChangeHealth(pid,hit.HealthChange);
            if (hit.Poison) unit.Status |= 16;
            for (int stat = 0; stat < 5; stat++)
            {
                if ((hit.RaisedStats & (1 << stat)) != 0) combat.ChangeBuff(pid,stat,true);
                if ((hit.LoweredStats & (1 << stat)) != 0) combat.ChangeBuff(pid,stat,false);
            }
            results.Add((pid,unit.HP == 0,hit.HealthChange < 0));
        }
        combat.ChangeMagic(caster.Data.PersonId,-cast.Spell.Mp);
        if (cast.AbsorbedHealth != 0) combat.ChangeHealth(caster.Data.PersonId,cast.AbsorbedHealth);
        var growth = combat.RecordGrowth(results.Select(r => r.Person).Append(caster.Data.PersonId),
            () => combat.AwardStrategyExperience(caster.Data.PersonId,cast.Spell.Side,results));
        if (caster.Data.PlayerControlled) CollectDrops(before);
        pendingCast = null;
        return growth;
    }

    private StrategyImpact RollImpact(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        int pid = target.Data.PersonId;
        switch (spell.Id)
        {
            case 39:
                int heal = 60 + combat.Stat(caster.Data.PersonId,2)/8;
                if (combat.Stat(pid,4) > combat.Roll(200)) heal += combat.Roll(6)+5;
                heal = Math.Min(heal,target.MaxHP-target.HP);
                return new(target,heal,$"兵力 +{heal}");
            case 25 or 27:
                if (!SpellHits(caster,spell,target)) return new(target,0,"未命中");
                return new(target,0,spell.Id == 25 ? "士气下降" : "攻击下降",LoweredStats:1 << (spell.Id == 25 ? 4 : 0));
            case 49 or 55 or 61:
                int stat = spell.Id switch { 49 => 3,55 => 1,_ => 0 };
                return new(target,0,spell.Id switch { 49 => "反应上升",55 => "防御上升",_ => "攻击上升" },RaisedStats:1 << stat);
            case 63:
                return new(target,0,"反应、士气、攻击、防御上升",RaisedStats:0b11011);
            default:
                bool poisoned = spell.Id == 33 && SpellHits(caster,spell,target);
                int loss = 0;
                if (SpellHits(caster,spell,target))
                {
                    int r = combat.Roll(7);
                    int damage = Math.Max(1, StrategyDamage(caster,spell,target) + (r>2 ? r-2 : -r));
                    loss = Math.Min(target.HP,damage);
                }
                poisoned &= loss < target.HP;
                string description = (loss == 0 ? "未命中" : $"兵力 −{loss}") + (poisoned ? "　中毒" : "");
                return new(target,-loss,description,Poison:poisoned);
        }
    }
}
