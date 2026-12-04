using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal sealed record StrategyImpact(BattleActor Unit, int HealthChange, string Description,
    int AppliedStatus = 0, int RaisedStats = 0, int LoweredStats = 0, int ClearedStatus = 0);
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

    public IReadOnlyList<BattleStrategy> CommandStrategies(BattleActor actor) =>
        strategies.Where(spell => KnowsCommandStrategy(actor,spell)).ToArray();

    private bool KnowsCommandStrategy(BattleActor actor,BattleStrategy spell)
    {
        int cls = actor.Data.ClassId;
        // The command list alone uses the phoenix rider table for Qin Qiong's later spells.
        if ((actor.Data.PersonId & 255) == 8 && cls == 43 && spell.Id >= 41) cls = 35;
        if (Learned(cls,actor.Level,spell)) return true;
        if (!combat.EquipmentEffect(actor.Data.PersonId,51).HasValue) return false;
        return Actors.Any(other => other.Presence == UnitPresence.OnMap &&
            Math.Abs(other.Position.X-actor.Position.X) + Math.Abs(other.Position.Y-actor.Position.Y) == 1 &&
            Learned(other,spell));
    }

    public int StrategyCost(BattleActor caster,BattleStrategy spell,Cell from)
    {
        int discount = combat.EquipmentEffect(caster.Data.PersonId,49) ?? 0;
        int cost = spell.Mp - spell.Mp * discount / 100;
        return AdjacentAlly(179,caster,from) ? Math.Max(1,cost/2) : cost;
    }

    private static bool Learned(int cls,int actorLevel,BattleStrategy spell)
    {
        int level = spell.LearningLevels[cls];
        return level > 0 && level <= actorLevel;
    }

    internal static bool SupportsStrategy(BattleStrategy spell) =>
        spell.Id is >= 0 and <= 20 or >= 23 and <= 37 or >= 39 and <= 43 or >= 46 and <= 56 or 61 or 63;

    // wagan.wa 0x5281C0 preserves the map-wide code. Only Su Lie receives the override.
    public static int EffectiveCastRange(BattleActor caster,BattleStrategy spell) =>
        caster.Data.PersonId == 35 && spell.Range != 10 ? 13 : spell.Range;

    public bool CanCastAt(BattleActor caster,Cell from,BattleStrategy spell,BattleActor target)
    {
        if (!caster.Active || !target.Active || (caster.Status & (4|8|0x40)) != 0 ||
            caster.MP < StrategyCost(caster,spell,from) || !SupportsStrategy(spell)) return false;
        if (!(caster.Data.PlayerControlled ? KnowsCommandStrategy(caster,spell) : Learned(caster,spell))) return false;
        if (spell.Id == 14) return target == caster;
        bool ally = (caster.Data.Side >= 2) == (target.Data.Side >= 2);
        if (ally != (spell.Side == 1)) return false;
        var dest = target == caster ? from : target.Position;
        if (spell.Id is 61 or 63 && caster != target) return false;
        if (!OpeningCombat.InRange(EffectiveCastRange(caster,spell),dest.X-from.X,dest.Y-from.Y,ally)) return false;
        int pid = caster.Data.PersonId;
        if (spell.Effect == 0 && WeatherKind > 1 && combat.EquipmentEffect(pid,50) == null) return false;
        if (!FitsTerrain(spell,Terrain(dest)) && combat.EquipmentEffect(pid,50) == null) return false;
        return EligibleStrategyTarget(caster,spell,target);
    }

    private bool EligibleStrategyTarget(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        if (caster.Data.PlayerControlled) return true;
        return spell.Id switch
        {
            20 => caster.HP < caster.MaxHP,
            >= 23 and <= 30 => target.Buff(StrategyStat(spell.Id,target)) != 2,
            >= 31 and <= 37 => (target.Status & StrategyAilment(spell.Id)) == 0,
            >= 39 and <= 43 => target.HP < target.MaxHP,
            46 or 47 => target.Status != 0,
            >= 49 and <= 56 or 61 => target.Buff(StrategyStat(spell.Id,target)) < 4,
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

    private static int OffensiveStat(BattleActor target) => target.Data.Family is 8 or 9 or 10 or 18 ? 2 : 0;

    // 0x420BBD reads one stat for eligibility, even if the subsequent effect raises two.
    private static int StrategyStat(int id,BattleActor target) => id switch
    {
        23 or 24 or 49 or 50 => 3,
        25 or 26 or 51 or 52 => 4,
        27 or 28 or 53 or 54 or 61 or 63 => OffensiveStat(target),
        29 or 30 or 55 or 56 => 1,
        48 => 5,
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    private static readonly string[] StatNames = ["攻击","防御","精神","反应","士气","机动"];

    private static StrategyImpact StatImpact(int id,BattleActor target)
    {
        int mask = 1 << StrategyStat(id,target);
        bool up = id >= 48;
        if (id is 53 or 54 or 61 or 63 && target.Data.ClassId is >= 24 and <= 26 or 50)
            mask = (1 << 0) | (1 << 2);
        if (id == 63) mask |= (1 << 1) | (1 << 3) | (1 << 4);
        string names = string.Join("、",StatNames.Where((_,index) => (mask & (1 << index)) != 0));
        return new(target,0,names + (up ? "上升" : "下降"),RaisedStats:up ? mask : 0,LoweredStats:up ? 0 : mask);
    }

    private int StrategyDamage(BattleActor caster, BattleStrategy spell, BattleActor target)
    {
        int casterId = caster.Data.PersonId, targetId = target.Data.PersonId;
        int power = World.Tables.StrategyPower(spell.Id);
        int damage = Math.Max(0,caster.Level + 45 + (combat.Spirit(casterId)-combat.Spirit(targetId))/3) * power/100;
        damage = target.Data.ClassId switch
        {
            39 => damage * 9/10, 42 or 43 or 49 or 50 => damage * 11/10, 45 => damage * 13/10, _ => damage
        };
        if (spell.Id == 20 && caster.Data.Family == 12) damage *= 2;
        if (spell.Effect is 0 or 3)
            damage += damage * (combat.EquipmentEffect(casterId,spell.Effect == 0 ? 47 : 48) ?? 0) / 100;
        if (casterId == 22 && spell.Id is >= 20 and <= 37) damage += damage/2; // 徐茂功·秘计, 0x43C283
        return damage - damage * (combat.EquipmentEffect(targetId,59) ?? 0) / 100;
    }

    private int HealingAmount(BattleActor caster,BattleStrategy spell,BattleActor target,bool preview)
    {
        int spirit = combat.Spirit(caster.Data.PersonId);
        int heal = spell.Id is 39 or 41 ? 60+spirit/8 : 100+spirit/2;
        if (!preview && combat.Stat(target.Data.PersonId,4) > combat.Roll(200)) heal += combat.Roll(6)+5;
        return Math.Min(heal,target.MaxHP-target.HP);
    }

    public int PreviewStrategyAmount(BattleActor caster,BattleStrategy spell,BattleActor target) => spell.Id switch
    {
        >= 39 and <= 43 => HealingAmount(caster,spell,target,preview:true),
        >= 0 and <= 20 or >= 33 and <= 36 => Math.Clamp(StrategyDamage(caster,spell,target),1,Math.Max(1,target.HP)),
        _ => 0
    };

    internal int SpellHitChance(BattleActor caster,BattleStrategy spell,BattleActor target,bool forecast = false)
    {
        int c = caster.Data.PersonId,t = target.Data.PersonId;
        if (t == 137 || !EligibleStrategyTarget(caster,spell,target)) return 0; // 杜伏威·金刚, 0x43B7B9
        if (spell.Id is >= 39 and <= 43 or >= 46 and <= 56 or 61 or 63 || ((target.Status & 8) != 0 && spell.Id != 9)) return 100;
        int a = combat.Spirit(c) + combat.Stat(c,4), b = Math.Max(3,combat.Spirit(t)+combat.Stat(t,4));
        int chance = a >= 2*b ? 100 : a >= b ? 90+(a-b)*10/b
            : a >= b/2 ? 60+(a-b/2)*30/(b/2) : 30+Math.Max(0,a-b/3)*30/(b/3);
        chance = spell.Id switch
        {
            1 or 2 or 6 or 7 or 11 or 13 or 14 or 16 or 23 or 25 or 33 => chance*9/10,
            3 or 8 or 18 or 24 or 26 or 27 or 29 or 31 or 34 or 35 or 37 => chance*4/5,
            4 or 20 or 28 or 30 or 36 => chance*3/5,
            32 => chance/2,
            9 => target.Data.Slot == 0 || t == Opening.BossId ? 0 : chance/3,
            _ => chance
        };
        if (spell.Id == 20 && caster.Data.Family == 12) chance = chance * 3/2;
        chance = Math.Min(100,chance + (combat.EquipmentEffect(c,52) ?? 0));
        // 0x43BAE4 receives the caster in a forecast and the target in a real hit roll.
        var checkedUnit = forecast ? caster : target;
        if (AdjacentAlly(185,checkedUnit,checkedUnit.Position)) chance = Math.Min(100,chance+20);
        chance -= (combat.EquipmentEffect(t,54) ?? 0) + (combat.EquipmentEffect(t,55) ?? 0);
        return Math.Clamp(chance,0,100);
    }

    private bool SpellHits(BattleActor caster,BattleStrategy spell,BattleActor target) =>
        combat.RollPercent() < SpellHitChance(caster,spell,target);

    // The native area builder adds neighbours after the primary target in this order (0x435D6C).
    private static IEnumerable<Cell> ExtraStrategyCells(int area,Cell from,Cell target)
    {
        int dx = target.X-from.X, dy = target.Y-from.Y;
        if (area is 1 or 2)
        {
            for (int y=-1; y<=1; y++)
            for (int x=-1; x<=1; x++)
                if ((x != 0 || y != 0) && (area == 2 || x == 0 || y == 0))
                    yield return (target.X+x,target.Y+y);
        }
        else if (area == 5)
        {
            for (int step=1; step<=5; step++)
                yield return (target.X+step*Math.Sign(dx),target.Y+step*Math.Sign(dy));
        }
        else if (area == 10 && Math.Max(Math.Abs(dx),Math.Abs(dy)) == 1)
        {
            if (dx == 0 || dy == 0)
            {
                yield return (target.X+dy,target.Y+dx);
                yield return (target.X-dy,target.Y-dx);
            }
            else
            {
                yield return (target.X,from.Y);
                yield return (from.X,target.Y);
            }
        }
    }

    private IEnumerable<BattleActor> ExtraStrategyTargets(BattleActor caster,Cell from,BattleStrategy spell,BattleActor target)
    {
        // AI evaluates a cast from each reachable cell before actually moving the caster.
        var center = target == caster ? from : target.Position;
        foreach (var cell in ExtraStrategyCells(spell.Area,from,center))
        {
            var unit = cell == from ? caster : cell == caster.Position ? null : At(cell);
            if (unit != null && (unit.Data.Side >= 2) == (target.Data.Side >= 2)) yield return unit;
        }
    }

    private IEnumerable<BattleActor> HurricaneTargets(BattleActor caster,BattleStrategy spell) =>
        Actors.Where(u => u.Active && (u.Data.Side >= 2) != (caster.Data.Side >= 2) &&
            SuitableStrategyTerrain(caster,spell,u)).OrderBy(u => u.Data.Slot);

    private bool SuitableStrategyTerrain(BattleActor caster,BattleStrategy spell,BattleActor target) =>
        FitsTerrain(spell,Terrain(target.Position)) || combat.EquipmentEffect(caster.Data.PersonId,50) != null;

    private StrategyCast CastStrategy(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        var targets = spell.Id == 14 ? HurricaneTargets(caster,spell) :
            ExtraStrategyTargets(caster,caster.Position,spell,target).Where(u => SuitableStrategyTerrain(caster,spell,u)).Prepend(target);
        if (caster != target) caster.Face(caster.Position,target.Position);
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
            unit.Status |= hit.AppliedStatus;
            unit.Status &= ~hit.ClearedStatus;
            for (int stat = 0; stat < 6; stat++)
            {
                if ((hit.RaisedStats & (1 << stat)) != 0) combat.ChangeBuff(pid,stat,true);
                if ((hit.LoweredStats & (1 << stat)) != 0) combat.ChangeBuff(pid,stat,false);
            }
            results.Add((pid,unit.HP == 0,hit.HealthChange < 0));
        }
        combat.ChangeMagic(caster.Data.PersonId,-StrategyCost(caster,cast.Spell,caster.Position));
        if (cast.AbsorbedHealth != 0) combat.ChangeHealth(caster.Data.PersonId,cast.AbsorbedHealth);
        var growth = combat.RecordGrowth(results.Select(r => r.Person).Append(caster.Data.PersonId),
            () => combat.AwardStrategyExperience(caster.Data.PersonId,cast.Spell.Side,results,
                emptyHurricane: cast.Spell.Id == 14 && results.Count == 0));
        RecordCombatResult(caster,before);
        pendingCast = null;
        return growth;
    }

    private StrategyImpact RollImpact(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        int pid = target.Data.PersonId;
        switch (spell.Id)
        {
            case >= 39 and <= 43:
                int heal = HealingAmount(caster,spell,target,preview:false);
                return new(target,heal,$"兵力 +{heal}");
            case 46 or 47:
                if (!SpellHits(caster,spell,target)) return new(target,0,"未命中");
                return new(target,0,"解除异常状态",ClearedStatus:0x7e);
            case >= 23 and <= 30 or >= 48 and <= 56 or 61 or 63:
                if (spell.Id < 61 && !SpellHits(caster,spell,target)) return new(target,0,"未命中");
                return StatImpact(spell.Id,target);
            default:
                return RollOffensiveImpact(caster,spell,target);
        }
    }
}
