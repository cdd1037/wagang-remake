using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal sealed record StrategyImpact(BattleActor Unit, int HealthChange, string Description,
    int AppliedStatus = 0, int RaisedStats = 0, int LoweredStats = 0, int ClearedStatus = 0, int MagicChange = 0)
{
    public int FormationOutcome { get; init; }
    public bool Reactivates { get; init; }
    public bool MarksAssassination { get; init; }
    public int BunHealing { get; internal set; }
}
internal readonly record struct WeatherChange(int Level,int Kind,bool Changed);
internal sealed record StrategyPass(IReadOnlyList<StrategyImpact> Impacts)
{
    public BattleActor? FirstTarget { get; init; } = Impacts.FirstOrDefault()?.Unit;
    public StrategyImpact[] SettlementOrder { get; } = Impacts.OrderBy(i => i.Unit.Position.Y)
        .ThenBy(i => i.Unit.Position.X).ToArray();
    internal int AppliedCount { get; set; }
    public List<GrowthChange> ArmorGrowth { get; } = [];
}
internal sealed record StrategyCast(BattleActor Caster,BattleStrategy Spell,IReadOnlyList<StrategyImpact> Impacts,
    WeatherChange? Weather = null,bool Repeats = false)
{
    public StrategyPass First { get; } = new(Impacts);
    public StrategyPass? Second { get; internal set; }
    internal EventUnit[]? BeforeSettlement { get; set; }
    internal List<(int Person,bool Killed,bool Hurt)> Awards { get; } = [];
    // The native drain reads slot zero of the final pass, including a zero left by a fallen target.
    private StrategyImpact? DrainResult
    {
        get
        {
            var first = First.SettlementOrder.FirstOrDefault();
            if (Second == null) return first;
            var final = Second.SettlementOrder.FirstOrDefault();
            return final?.Unit == first?.Unit ? final : null;
        }
    }
    public int AbsorbedHealth => Spell.Id == 20 ? -(DrainResult?.HealthChange ?? 0) : 0;
    public int AbsorbedMagic => Spell.Id == 22 ? -(DrainResult?.MagicChange ?? 0) : 0;
}

internal sealed record BattleStrategy(int Id, string Name, int Effect, int Side, int Range, int Area, int Mp,int Icon,
    byte[] LearningLevels)
{
    private static readonly string[] Effects = "攻击(火) 攻击(水) 攻击(地) 攻击(风) 攻击 吸收HP 吸收MP 能力下降 防御下降 反应下降 士气下降 能力上升 防御上升 反应上升 士气上升 混乱 中毒 麻痹 穷计 恢复HP 恢复MP 恢复状态 再次行动 气候变化 谜 兵法 全部上升 机动上升".Split();
    public string EffectName => Effects[Effect];
    // Native cast-result category is FF for 八阵图 and C0 for the three weather spells.
    public bool FocusTargetBeforeCast => Id != 38 && Id is not (>= 58 and <= 60);

    public static BattleStrategy[] Load(RecordTable strategies)
    {
        // 0x40DDAF reads 70-byte records. 0x465A40 enumerates the first 68 of the 73 stored records.
        var result = new BattleStrategy[68];
        for (int i = 0; i < result.Length; i++)
        {
            var row = strategies[i];
            result[i] = new(i, OriginalText.ReadField(row[..10]),
                row[11],row[12],row[13],row[14],row[15],row[16],row[17..].ToArray());
        }
        return result;
    }
}

internal sealed partial class CampaignSession
{
    internal readonly BattleStrategy[] strategies;
    private readonly Cell[] strategyAreaOffsets = new Cell[12];
    private int currentWeatherLevel;
    private StrategyCast? pendingCast;
    private static readonly byte[,] WeatherTable =
    {
        {0,0,0,1,2,3}, {0,0,0,0,1,2}, {0,1,2,2,3,3}, {0,0,1,1,4,4}, {0,1,4,4,4,4}
    };

    // Original S slots preserve the live climate even when the deployment specifies another row.
    internal const int BattleClimate = 0x4b3d19;
    private int Climate => variables.GetValueOrDefault(BattleClimate,Setup.Climate);
    public int WeatherKind => WeatherTable[Climate,currentWeatherLevel];
    private void UpdateWeather(int level = 6)
    {
        int roll = combat.Roll(8); // 0x449F91 draws even when setting an explicit level.
        if (level < 6)
        {
            currentWeatherLevel = level;
            return;
        }
        int position = currentWeatherLevel + 1;
        position += Math.Sign(roll - position);
        currentWeatherLevel = (position + 5) % 6;
    }

    private WeatherChange WeatherForStrategy(int id)
    {
        // 0x44A1F9 searches backwards for precipitation, forwards for clear or cloudy skies.
        for (int i = 0; i < 6; i++)
        {
            int level = id == 58 ? 5-i : i;
            int kind = WeatherTable[Climate,level];
            if (id == 58 ? kind >= 2 : kind == id-59)
                return new(level,kind,level != currentWeatherLevel);
        }
        throw new InvalidDataException("气候表缺少对应天气。");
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
        if (!combat.EquipmentEffect(actor.Data.BattleId,51).HasValue) return false;
        return Actors.Any(other => other.Presence == UnitPresence.OnMap &&
            Math.Abs(other.Position.X-actor.Position.X) + Math.Abs(other.Position.Y-actor.Position.Y) == 1 &&
            Learned(other,spell));
    }

    public int BaseStrategyCost(BattleStrategy spell) => World.Tables.SecondCast ? 2*spell.Mp : spell.Mp;

    public int StrategyCost(BattleActor caster,BattleStrategy spell,Cell from)
    {
        int discount = combat.EquipmentEffect(caster.Data.BattleId,49) ?? 0;
        int cost = BaseStrategyCost(spell);
        cost -= cost * discount / 100;
        return AdjacentAlly(179,caster,from) ? Math.Max(1,cost/2) : cost;
    }

    private static bool Learned(int cls,int actorLevel,BattleStrategy spell)
    {
        int level = spell.LearningLevels[cls];
        return level > 0 && level <= actorLevel;
    }

    internal static bool SupportsStrategy(BattleStrategy spell) =>
        spell.Id is >= 0 and <= 63;

    // These native handlers select the acting unit directly or operate on the whole map.
    internal static bool SkipsStrategyPicker(int id) => id is 14 or >= 58 and <= 63;

    // wagan.wa 0x5281C0 preserves the map-wide code. Only Su Lie receives the override.
    public static int EffectiveCastRange(BattleActor caster,BattleStrategy spell) =>
        caster.Data.PersonId == 35 && spell.Range != 10 ? 13 : spell.Range;

    private bool HasLieMo(BattleActor caster)
    {
        for (int slot=3985; slot<=3988; slot++)
            if (World.Memory.Variable(slot) == caster.Data.PersonId) return true;
        return false;
    }

    internal int StrategyArea(BattleActor caster,BattleStrategy spell) => HasLieMo(caster)
        ? spell.Area switch { 0 => 1, 1 => 2, 2 => 3, _ => 6 } : spell.Area;

    private bool UsesPlayerStrategyRules(BattleActor caster) => caster.AiMode == 7 ||
        caster == Selected && AcceptsPlayerOrders(caster);

    public bool CanCastAt(BattleActor caster,Cell from,BattleStrategy spell,BattleActor target)
    {
        if (spell.Id == 57 && UsedReactivation(caster)) return false;
        if (!caster.Active || !target.Active || (caster.Status & (4|8|0x40)) != 0 ||
            caster.MP < StrategyCost(caster,spell,from) || !SupportsStrategy(spell)) return false;
        if (spell.Id == 62 && caster.HP < 3) return false;
        if (!(UsesPlayerStrategyRules(caster) ? KnowsCommandStrategy(caster,spell) : Learned(caster,spell))) return false;
        if (SkipsStrategyPicker(spell.Id)) return target == caster && EligibleStrategyTarget(caster,spell,target);
        bool ally = (caster.Data.Side >= 2) == (target.Data.Side >= 2);
        if (ally != (spell.Side == 1)) return false;
        var dest = target == caster ? from : target.Position;
        if (!CombatEngine.InRange(EffectiveCastRange(caster,spell),dest.X-from.X,dest.Y-from.Y,ally)) return false;
        int pid = caster.Data.BattleId;
        if (spell.Effect == 0 && WeatherKind > 1 && combat.EquipmentEffect(pid,50) == null) return false;
        if (!FitsTerrain(spell,Terrain(dest)) && combat.EquipmentEffect(pid,50) == null) return false;
        return EligibleStrategyTarget(caster,spell,target);
    }

    private bool EligibleStrategyTarget(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        bool playerCommand = UsesPlayerStrategyRules(caster);
        if (spell.Id == 22) return playerCommand || (caster.MP & 255) != caster.MaxMP;
        if (spell.Id is 44 or 45 or 57)
            return caster != target && (playerCommand ||
                (target.Data.Side != 0 && (LiveField(target,31).GetValueOrDefault() & 6) != 0 &&
                 (spell.Id != 57 || CanTakeAutomaticTurn(target))));
        if (playerCommand) return true;
        return spell.Id switch
        {
            20 => caster.HP < caster.MaxHP,
            21 => !World.HasPendingAssassination(target.Data.Slot),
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
        int casterId = caster.Data.BattleId, targetId = target.Data.BattleId;
        int power = World.Tables.StrategyPower(spell.Id);
        int damage = Math.Max(0,caster.Level + 45 + (combat.Spirit(casterId)-combat.Spirit(targetId))/3) * power/100;
        damage = target.Data.ClassId switch
        {
            39 => damage * 9/10, 42 or 43 or 49 or 50 => damage * 11/10, 45 => damage * 13/10, _ => damage
        };
        if (spell.Id == 20 && caster.Data.Family == 12) damage *= 2;
        if (spell.Effect is 0 or 3)
            damage += damage * (combat.EquipmentEffect(casterId,spell.Effect == 0 ? 47 : 48) ?? 0) / 100;
        if (caster.Data.PersonId == 22 && spell.Id is >= 20 and <= 37) damage += damage/2; // 徐茂功·秘计, 0x43C283
        return damage - damage * (combat.EquipmentEffect(targetId,59) ?? 0) / 100;
    }

    private int HealingAmount(BattleActor caster,BattleStrategy spell,BattleActor target,bool preview)
    {
        int spirit = combat.Spirit(caster.Data.BattleId);
        int heal = spell.Id is 39 or 41 ? 60+spirit/8 : 100+spirit/2;
        if (!preview && combat.Stat(target.Data.BattleId,4) > combat.Roll(200)) heal += combat.Roll(6)+5;
        return Math.Min(heal,target.MaxHP-target.HP);
    }

    public int PreviewStrategyAmount(BattleActor caster,BattleStrategy spell,BattleActor target) => spell.Id switch
    {
        22 => Math.Min(target.MP,Math.Max(1,StrategyDamage(caster,spell,target))),
        44 or 45 => Math.Min(spell.Mp,target.MaxMP-target.MP),
        62 => Math.Min(MeditationHealth(target)/2,target.MaxMP-target.MP),
        >= 39 and <= 43 => HealingAmount(caster,spell,target,preview:true),
        >= 0 and <= 20 or >= 33 and <= 36 or 38 => Math.Clamp(StrategyDamage(caster,spell,target),1,Math.Max(1,target.HP)),
        _ => 0
    };

    internal int SpellHitChance(BattleActor caster,BattleStrategy spell,BattleActor target,bool forecast = false)
    {
        int c = caster.Data.BattleId,t = target.Data.BattleId;
        if (target.Data.PersonId == 137 || !EligibleStrategyTarget(caster,spell,target)) return 0; // 杜伏威·金刚, 0x43B7B9
        if (spell.Id == 21) return target.Data.Side != 0 && target.Data.PersonId < 210 ? 0 : 100;
        if (spell.Id is >= 38 and <= 57 or 61 or 63 || ((target.Status & 8) != 0 && spell.Id != 9)) return 100;
        int a = combat.Spirit(c) + combat.Stat(c,4), b = Math.Max(3,combat.Spirit(t)+combat.Stat(t,4));
        int chance = a >= 2*b ? 100 : a >= b ? 90+(a-b)*10/b
            : a >= b/2 ? 60+(a-b/2)*30/(b/2) : 30+Math.Max(0,a-b/3)*30/(b/3);
        chance = spell.Id switch
        {
            1 or 2 or 6 or 7 or 11 or 13 or 14 or 16 or 22 or 23 or 25 or 33 => chance*9/10,
            3 or 8 or 18 or 24 or 26 or 27 or 29 or 31 or 34 or 35 or 37 => chance*4/5,
            4 or 20 or 28 or 30 or 36 => chance*3/5,
            32 => chance/2,
            9 => target.Data.Slot == 0 || target.Data.PersonId == Setup.BossId ? 0 : chance/3,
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

    private bool SpellHits(BattleActor caster,BattleStrategy spell,BattleActor target,Cell? from = null)
    {
        bool hit = combat.RollPercent() < SpellHitChance(caster,spell,target);
        // A strategy consumes the miss roll but does not enter the physical critical handler.
        if (!hit) combat.RollXuanyuanMiss(caster.Data.BattleId,target.Data.BattleId,from);
        return hit;
    }

    // The native area builder adds neighbours after the primary target in this order (0x435D6C).
    private IEnumerable<Cell> ExtraStrategyCells(int area,Cell from,Cell target)
    {
        int dx = target.X-from.X, dy = target.Y-from.Y;
        if (area is 1 or 2 or 3)
        {
            for (int i=0; i<4*area; i++)
            {
                var offset = strategyAreaOffsets[i];
                yield return (unchecked((byte)(target.X+offset.X)),unchecked((byte)(target.Y+offset.Y)));
            }
        }
        else if (area is 5 or 6 && (dx != 0 || dy != 0))
        {
            int length = area == 5 ? 5 : 2;
            for (int step=1; step<=length; step++)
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
        foreach (var cell in ExtraStrategyCells(StrategyArea(caster,spell),from,center))
        {
            var unit = cell == from ? caster : cell == caster.Position ? null : At(cell);
            if (unit != null && (unit.Data.Side >= 2) == (target.Data.Side >= 2)) yield return unit;
        }
    }

    private IEnumerable<BattleActor> HurricaneTargets(BattleActor caster,BattleStrategy spell) =>
        Actors.Where(u => u.Active && (u.Data.Side >= 2) != (caster.Data.Side >= 2) &&
            SuitableStrategyTerrain(caster,spell,u)).OrderBy(u => u.Data.Slot);

    private bool SuitableStrategyTerrain(BattleActor caster,BattleStrategy spell,BattleActor target) =>
        FitsTerrain(spell,Terrain(target.Position)) || combat.EquipmentEffect(caster.Data.BattleId,50) != null;

    private StrategyCast CastStrategy(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        if (pendingCast != null) throw new InvalidOperationException("上一次策略尚未结算。");
        variables[ScriptWorld.CombatPerson] = caster.Data.PersonId;
        if (spell.Id == 57) variables[ScriptWorld.ReactivationUsed+caster.Data.Slot] = 1;
        if (spell.Id is >= 58 and <= 60)
            return pendingCast = new(caster,spell,[],WeatherForStrategy(spell.Id));
        IEnumerable<BattleActor> targets = spell.Id switch
        {
            14 => HurricaneTargets(caster,spell),
            61 or 62 or 63 => [caster],
            _ => ExtraStrategyTargets(caster,caster.Position,spell,target).Where(u => SuitableStrategyTerrain(caster,spell,u)).Prepend(target)
        };
        var impacts = targets.Select(unit => RollImpact(caster,spell,unit)).ToArray();
        bool repeats = HasLieMo(caster) && spell.Id is <= 13 or >= 15 and <= 22 or >= 31 and <= 37 or 46 or 47 or 65;
        var cast = new StrategyCast(caster,spell,impacts,Repeats:repeats);
        if (cast.First.FirstTarget is {} first) caster.Face(caster.Position,first.Position);
        PlanStrategyBuns(spell,cast.First);
        return pendingCast = cast;
    }

    internal StrategyPass? BeginRepeat(StrategyCast cast)
    {
        if (!ReferenceEquals(cast,pendingCast) || !cast.Repeats || cast.Second != null) return null;
        cast.BeforeSettlement ??= EventUnits();
        ApplyStrategyPass(cast,cast.First);
        // 0x4231BD and 0x4235DB reroll the whole sorted list, even slots reduced to zero HP.
        var impacts = cast.First.SettlementOrder.Select(hit => RollImpact(cast.Caster,cast.Spell,hit.Unit))
            .Where(hit => hit.Unit.Active).ToArray();
        // The repeat still turns toward slot zero of the sorted list, even after a lethal first pass.
        cast.Second = new(impacts) { FirstTarget = cast.First.SettlementOrder.FirstOrDefault()?.Unit };
        if (cast.Second.FirstTarget is {} first) cast.Caster.Face(cast.Caster.Position,first.Position);
        PlanStrategyBuns(cast.Spell,cast.Second);
        return cast.Second;
    }

    private void ApplyStrategyPass(StrategyCast cast,StrategyPass pass)
    {
        while (pass.AppliedCount < pass.SettlementOrder.Length) ApplyNextStrategyImpact(cast,pass);
    }

    private static bool CountsAsDamage(StrategyCast cast,StrategyImpact hit) =>
        hit.HealthChange < 0 || hit.MagicChange < 0 || cast.Spell.Id == 38 && hit.HealthChange > 0;

    internal int StrategyArmorAward(StrategyCast cast,StrategyImpact hit) =>
        cast.Spell.Side == 0 && CountsAsDamage(cast,hit)
            ? combat.ArmorAward(cast.Caster.Data.BattleId,hit.Unit.Data.BattleId,true) : 0;

    // Both playback and headless resolution advance the same ordered list exactly once.
    internal void ApplyNextStrategyImpact(StrategyCast cast,StrategyPass pass)
    {
        cast.BeforeSettlement ??= EventUnits();
        var hit = pass.SettlementOrder[pass.AppliedCount];
        int armor = StrategyArmorAward(cast,hit);
        var unit = hit.Unit;
        int pid = unit.Data.BattleId;
        combat.ChangeHealth(pid,hit.HealthChange);
        if (hit.MagicChange != 0) combat.ChangeMagic(pid,hit.MagicChange);
        unit.Status |= hit.AppliedStatus;
        unit.Status &= ~hit.ClearedStatus;
        if (hit.BunHealing > 0) EatBun(unit,hit.BunHealing);
        if (hit.Reactivates) ResetActionFlags(unit);
        for (int stat = 0; stat < 6; stat++)
        {
            if ((hit.RaisedStats & (1 << stat)) != 0) combat.ChangeBuff(pid,stat,true);
            if ((hit.LoweredStats & (1 << stat)) != 0) combat.ChangeBuff(pid,stat,false);
        }
        if (armor > 0)
            pass.ArmorGrowth.AddRange(combat.ApplyArmorAward(pid,armor));
        bool formationHeal = cast.Spell.Id == 38 && hit.HealthChange > 0;
        cast.Awards.Add((pid,unit.HP == 0 || formationHeal,CountsAsDamage(cast,hit)));
        pass.AppliedCount++;
    }

    internal (int Experience,int Weapon) CasterAward(StrategyCast cast) =>
        combat.StrategyAward(cast.Caster.Data.BattleId,cast.Spell.Side,cast.Awards,
            cast.Spell.Id == 14 && cast.Awards.Count == 0);

    public IReadOnlyList<GrowthChange> FinishCast(StrategyCast cast)
    {
        if (!ReferenceEquals(cast,pendingCast)) return [];
        BeginRepeat(cast);
        var before = cast.BeforeSettlement ?? EventUnits();
        var caster = cast.Caster;
        if (cast.Weather is { Changed:true } weather) UpdateWeather(weather.Level);
        ApplyStrategyPass(cast,cast.Second ?? cast.First);
        var results = cast.Awards;
        combat.ChangeMagic(caster.Data.BattleId,-StrategyCost(caster,cast.Spell,caster.Position));
        if (cast.AbsorbedHealth != 0) combat.ChangeHealth(caster.Data.BattleId,cast.AbsorbedHealth);
        if (cast.AbsorbedMagic != 0) combat.ChangeMagic(caster.Data.BattleId,cast.AbsorbedMagic);
        var growth = combat.RecordGrowth(results.Select(r => r.Person).Append(caster.Data.BattleId),
            () => combat.AwardStrategyExperience(caster.Data.BattleId,cast.Spell.Side,results,
                emptyHurricane: cast.Spell.Id == 14 && results.Count == 0,awardArmor:false));
        RecordCombatResult(caster,before);
        pendingCast = null;
        // 0x43DC99 is shared with AI. Its flag applies to the next cast, even by another unit.
        World.Tables.SecondCast = !World.Tables.SecondCast && combat.EquipmentEffect(caster.Data.BattleId,83).HasValue;
        if (caster == Selected && World.Tables.SecondCast) Input = PlayerInput.RepeatStrategy;
        return [..cast.First.ArmorGrowth,..cast.Second?.ArmorGrowth ?? [],..growth];
    }

    private static int MeditationHealth(BattleActor target) => Math.Clamp(target.HP-1,0,50);

    private StrategyImpact RollImpact(BattleActor caster,BattleStrategy spell,BattleActor target)
    {
        switch (spell.Id)
        {
            case 21:
                if (!SpellHits(caster,spell,target)) return new(target,0,"未命中");
                if (target.Active) World.MarkAssassination(target.Data.Slot,caster.Data.Slot);
                return new(target,0,"暗杀") { MarksAssassination = true };
            case 57:
                return SpellHits(caster,spell,target) ? new(target,0,"再次行动") { Reactivates = true } : new(target,0,"未命中");
            case 22:
                int damage = RolledStrategyDamage(caster,spell,target);
                int drained = Math.Min(target.MP,damage);
                return new(target,0,damage == 0 ? "未命中" : $"策略值 −{drained}",MagicChange:-drained);
            case 44 or 45 or 62:
                int hpCost = spell.Id == 62 ? MeditationHealth(target) : 0;
                int gain = PreviewStrategyAmount(caster,spell,target);
                return new(target,-hpCost,hpCost > 0 ? $"血量 −{hpCost}　策略值 +{gain}" : $"策略值 +{gain}",MagicChange:gain);
            case 38:
                return RollEightFormations(caster,spell,target);
            case >= 39 and <= 43:
                int heal = HealingAmount(caster,spell,target,preview:false);
                return new(target,heal,$"血量 +{heal}");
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
