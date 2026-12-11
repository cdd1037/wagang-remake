using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal readonly record struct CombatTarget(int PersonId, byte Terrain);
internal readonly record struct PhysicalForecastDetails(int SecondStrikeChance,int CriticalChance,int MatchupPercent,int ReverseMatchupPercent);

internal sealed partial class CombatEngine
{
    internal const int DefaultEnemyStatPercent = 100;
    internal const int MinEnemyStatPercent = 1;
    internal const int MaxEnemyStatPercent = 1000;

    private const int TerrainCount = 30;
    private const int Attack = 0;
    private const int Defense = 1;
    private const int Agility = 3;
    private const int MoraleStat = 4;

    private readonly OriginalData data;
    private readonly Dictionary<int, Combatant> units = new();
    private uint randomState;
    internal uint RandomState { get => randomState; set => randomState = value; }
    private readonly ScriptTables scriptTables;
    internal int EnemyStatPercent { get; set; } = DefaultEnemyStatPercent;
    private ICombatField? battlefield;
    private ScriptWorld? World => battlefield?.World;

    // Deployment growth is calculated before actors and their script fields exist.
    internal void BindField(ICombatField context) => battlefield = context;
    private readonly int bossId;
    private readonly int mapId;

    private CombatEngine(OriginalData data, uint seed,ScriptTables scriptTables,int bossId,int mapId)
    {
        this.data = data;
        this.scriptTables = scriptTables;
        this.bossId = bossId;
        this.mapId = mapId;
        randomState = seed;
    }

    public static CombatEngine Load(OriginalData data, BattleSetup opening,ScriptTables scriptTables,uint? seed = null)
    {
        var combat = new CombatEngine(data, seed ?? (uint)Environment.TickCount,scriptTables,opening.BossId,opening.MapId);

        foreach (DeployedUnit unit in opening.Units)
        {
            ReadOnlySpan<byte> dataPerson = data.People[unit.PersonId];
            ReadOnlySpan<byte> dataClass = data.Classes[unit.ClassId];
            combat.units.Add(unit.BattleId, combat.InitializeUnit(unit, dataPerson, dataClass, data.Items));
        }
        return combat;
    }

    public int Health(int pid) => units[pid].Health;

    public int MaxHealth(int pid) => units[pid].MaxHealth;
    public int Status(int pid) => units[pid].Status;
    public void SetStatus(int pid, int status) => units[pid].Status = status;

    public int Morale(int pid) => units[pid].Morale;

    public int RawMorale(int pid) => RawStat(pid, MoraleStat);

    public int Stat(int pid, int stat) => units[pid].Stat(stat);
    public int Spirit(int pid) => units[pid].Spirit;

    public int RollPercent() => Roll(100);

    public void RestoreHealth(int pid) => units[pid].Health = units[pid].MaxHealth;

    public void AddStat(int pid, int stat, int amount)
    {
        Combatant unit = units[pid];
        unit.Stats[stat] = Math.Clamp(unit.Stats[stat] + amount, 0, 9999);
    }

    public void LoseHealth(int pid, int amount)
    {
        Combatant unit = units[pid];
        unit.Health -= Math.Clamp(amount, 0, unit.Health);
    }

    public bool CanReach(int pid, int dx, int dy)
    {
        return InRange(units[pid].Range, dx, dy);
    }

    internal int SpecialRange(int person) => units[person].Deployment.PersonId switch
        { 8 => 6, 5 or 14 or 19 or 26 => 0, _ => units[person].EquipmentRange };

    internal int AttackArea(int pid,SpecialMove? move = null,AttackTechnique? technique = null)
    {
        if (technique == AttackTechnique.PhoenixDance) return 2;
        var unit = units[pid];
        int cls = unit.Deployment.ClassId;
        int area = unit.Deployment.PersonId == 178 ? 6 : scriptTables.ClassAttackArea(cls);
        if (technique == AttackTechnique.BroadSweep) area = 10;
        if (move == SpecialMove.Charge) area = 12;
        if (move == SpecialMove.SpinningMace)
            area = cls switch { >= 33 and <= 35 or 43 => 4, 36 => 0, _ => area };
        if (area < 4 && cls is >= 15 and <= 17 && unit.Gear.Effect(21).HasValue)
            return cls == 17 ? 2 : 1;
        return unit.Gear.Effect(43) ?? area;
    }

    public int PreviewDamage(int attacker, int defender, byte terrainA, byte terrainD,bool special = false)
    {
        Combatant source = units[attacker];
        Combatant target = units[defender];
        return source.Health == 0 ? 0 : FinishDamage(source, target,
            HitDamage(source, target, terrainA, terrainD, counter:false, rollVariation:false,special:special));
    }

    internal PhysicalForecastDetails PreviewPhysicalDetails(int attacker,int defender,bool special)
    {
        var source = units[attacker];
        var target = units[defender];
        int sourceFamily = source.Deployment.Family, targetFamily = target.Deployment.Family;
        return new(special ? 0 : SecondStrikeChance(source,target,0),
            special ? (SpecialCritical(source) ? 100 : 0) : CriticalChance(source,0,source.Morale,target.Morale),
            ClassMatchupPercent(sourceFamily,targetFamily),ClassMatchupPercent(targetFamily,sourceFamily));
    }

    public IReadOnlyList<CombatHit> Strike(int attacker, int defender, byte terrainA, byte terrainD,
        int dx, int dy, bool allowCounter = true)
    {
        Combatant source = units[attacker];
        Combatant target = units[defender];
        if (!source.CanStrike || target.Health == 0 || !CanReach(attacker, dx, dy))
            return [];

        var hits = new List<CombatHit>();
        Exchange(source,target,terrainA,terrainD,dx,dy,hits,allowCounter);
        return hits;
    }

    private bool Exchange(Combatant source,Combatant target,byte terrainA,byte terrainD,int dx,int dy,
        List<CombatHit> hits,bool allowCounter,AttackTechnique? technique = null,Initiative? initiative = null)
    {
        hits.AddRange(ResolveSwings(source,target,terrainA,terrainD,0,technique:technique,initiative:initiative));
        if (!allowCounter || source.Gear.Effect(44).HasValue) return false;
        var reply = CounterOnly(target,source,terrainD,terrainA,-dx,-dy,initiative);
        hits.AddRange(reply);
        return reply.Count > 0 && (!source.Gear.Effect(40).HasValue || reply[^1].Attacker == source.Deployment.BattleId);
    }

    public IReadOnlyList<CombatHit> CounterOnly(int defender, int attacker, byte terrainD, byte terrainA,
        int dx, int dy) => CounterOnly(units[defender],units[attacker],terrainD,terrainA,dx,dy,null);

    private List<CombatHit> CounterOnly(Combatant counter,Combatant source,byte terrainD,byte terrainA,
        int dx,int dy,Initiative? initiative)
    {
        if (!counter.CanStrike || source.Health == 0 || !CanReach(counter.Deployment.BattleId,dx,dy)) return [];
        AttackTechnique? banner = initiative?.ThunderPhase == 2 ? AttackTechnique.TwinThunder : null;
        var hits = ResolveSwings(counter,source,terrainD,terrainA,1,technique:banner,initiative:initiative);
        // 0x40639A allows one reply by the original attacker (the leader in a siege).
        if (source.CanStrike && counter.Health > 0 && source.Gear.Effect(40).HasValue &&
            !counter.Gear.Effect(44).HasValue && CanReach(source.Deployment.BattleId,-dx,-dy))
            hits.AddRange(ResolveSwings(source,counter,terrainA,terrainD,2,technique:banner,initiative:initiative));
        return hits;
    }

    private List<CombatHit> ResolveSwings(Combatant attacker, Combatant defender, byte terrainA, byte terrainD,
        int counterDepth,bool special = false,SpecialMove? move = null,AttackTechnique? technique = null,Initiative? initiative = null,
        bool siegeHelper = false)
    {
        int person = attacker.Deployment.BattleId;
        int area = AttackArea(person,move,technique);
        IReadOnlyList<CombatTarget> secondary = area is 0 or 255 ? [] :
            battlefield?.CollectPhysicalTargets(person,defender.Deployment.BattleId,area) ?? [];
        bool halfDamage = attacker.Deployment.PersonId == 33 ? area == 1 : area is 1 or 2 or 3 or 12;
        var hits = new List<CombatHit>(2 * (1 + secondary.Count));
        AddVolley(attacker,defender,terrainA,terrainD,counterDepth,secondary,halfDamage,hits,false,special,technique,initiative?.ThunderPhase == 1);
        if (technique.HasValue) hits[0] = hits[0] with { Technique = technique };
        if (!special)
        {
            int chance = SecondStrikeChance(attacker,defender,counterDepth);
            bool again = initiative?.ThunderPhase == 2 || RollPercent() < chance;
            if (!again && initiative is { SpearFollowup:true })
            {
                again = true;
                initiative.SpearFollowup = false;
            }
            if (initiative is { ThunderPhase:1 }) initiative.ThunderPhase = 2;
            scriptTables.SetSecondStrike(again,siegeHelper);
            if (again) AddVolley(attacker,defender,terrainA,terrainD,counterDepth,secondary,halfDamage,hits,true);
        }
        FinishPhysicalAttack(attacker,hits);
        return hits;
    }

    internal List<CombatHit> UnansweredBlow(int person,int target,byte terrainA,byte terrainD,bool siegeHelper = false) =>
        ResolveSwings(units[person],units[target],terrainA,terrainD,0,siegeHelper:siegeHelper);

    internal List<CombatHit> SpecialBlow(int attacker,int target,byte terrainA,byte terrainD,SpecialMove? move = null) =>
        ResolveSwings(units[attacker],units[target],terrainA,terrainD,0,special:true,move:move);

    internal GrowthChange[] SkippedSpecialGrowth(int person)
    {
        var attacker = units[person];
        if (!attacker.Deployment.PlayerControlled) return [];
        int gain = attacker.Gear.CombatAward(0,attacker.Gear.ScaleExperience(1));
        var before = Reading(person);
        attacker.Gear.Gain(0,gain);
        var after = Reading(person);
        return before == after || attacker.Deployment.Side != 0 ? [] : [new(person,before,after,WeaponGain:gain)];
    }

    private Combatant InitializeUnit(DeployedUnit unit, ReadOnlySpan<byte> person, ReadOnlySpan<byte> dataClass,
        RecordTable items)
    {
        var gear = new CombatGear(unit, dataClass, items);
        int[] raw = [person[18], person[19], person[20], person[21], person[22]];
        int baseHP = BinaryPrimitives.ReadUInt16LittleEndian(person[23..]);
        var result = new Combatant(this,unit, raw, dataClass.Slice(2,7).ToArray(), gear, baseHP, person[25],
            dataClass[1]);
        if (unit.PlayerControlled)
        {
            Grow(result, unit.Level);
        }
        else
        {
            int n = unit.Level - 1;
            for (int i = 0; i < 5; i++)
                result.Stats[i] += n * ((result.Growth[i] + Math.Max(2, AttributeGrade(raw[i]))) / 2);
            result.BaseHealth += n * result.Growth[5];
            if (result.BaseMagic != 1) result.BaseMagic = Math.Min(255, result.BaseMagic + n * result.Growth[6]);
        }
        result.Level = unit.Level;
        result.Experience = unit.PlayerControlled ? person[28] : 0;
        result.Health = result.MaxHealth;
        result.Magic = result.MaxMagic;
        return result;
    }

    private int JitterGrowth(int growth)
    {
        // 0x448B09 samples the independent +1 and -2 branches in that order.
        if (RollPercent() < 50)
            growth++;
        if (RollPercent() < 50)
            growth -= 2;
        return growth;
    }

    private static int AttributeGrade(int stat) => Math.Clamp(stat / 10 - 5, 0, 5);

    private void AddVolley(Combatant attacker, Combatant defender, byte terrainA, byte terrainD,
        int counterDepth, IReadOnlyList<CombatTarget> secondary, bool halfDamage, List<CombatHit> hits, bool secondSwing,bool special = false,
        AttackTechnique? technique = null,bool thunderOpening = false)
    {
        int first = hits.Count;
        // 0x406173 stores the previous target's index. The new target list fills unused entries with FF.
        int previous = scriptTables.PreviousStrikeTarget;
        int countedSlot = previous == 0 ? defender.Deployment.Slot : previous <= secondary.Count
            ? units[secondary[previous-1].PersonId].Deployment.Slot : 255;
        bool glare = technique == AttackTechnique.Glare;
        var main = ApplyHit(attacker,defender,terrainA,terrainD,counterDepth,null,countedSlot,out bool critical,special,secondSwing,glare:glare,thunderOpening:thunderOpening);
        hits.Add(main with { Facing = ApplyStrikeFacing(main) });
        countedSlot = defender.Deployment.Slot;
        foreach (var candidate in secondary)
        {
            var other = units[candidate.PersonId];
            hits.Add(ApplyHit(attacker, other, terrainA, candidate.Terrain, counterDepth, critical,countedSlot,out _,
                special,secondSwing,halfDamage,glare,thunderOpening) with { Secondary = true });
            countedSlot = other.Deployment.Slot;
        }
        scriptTables.PreviousStrikeTarget = secondary.Count;
        ApplyStrikeStatuses(attacker,hits,first,technique);
        for (int i = first; i < hits.Count; i++)
        {
            var hit = hits[i];
            int gain = ArmorAward(attacker.Deployment.BattleId,hit.Defender,hit.Damage > 0 || hit.MagicLoss > 0);
            var before = Reading(hit.Defender);
            hit = hit with { ArmorGain = gain, ArmorBefore = before, Growth = ApplyArmorAward(hit.Defender,gain) };
            if (hit.Damage > 0 && hit.RemainingHP > 0)
            {
                var target = units[hit.Defender];
                int silentLoss = target.Deployment.PersonId == 24 && scriptTables.Spirit.GuanshiActive
                    ? -ChangeMagic(hit.Defender,-hit.Damage) : 0;
                int healing = target.Health + 100 <= target.MaxHealth && target.Gear.Effect(62).HasValue
                    ? battlefield?.EatBunAfterStrike(hit.Defender) ?? 0 : 0;
                hit = hit with { MagicLoss = hit.MagicLoss+silentLoss, SilentMagicLoss = silentLoss, BunHealing = healing };
            }
            hits[i] = hit;
        }
    }

    private CombatHit ApplyHit(Combatant attacker, Combatant defender, byte terrainA, byte terrainD,
        int counterDepth, bool? sharedCritical, int countedSlot, out bool critical, bool special, bool secondSwing, bool halfDamage = false,bool glare = false,bool thunderOpening = false)
    {
        int person = attacker.Deployment.BattleId;
        int hitChance = PhysicalHitChance(person, defender.Deployment.BattleId, (defender.Status & 8) != 0,special,thunderOpening);
        bool landed = RollPercent() < hitChance;
        bool spearCounter = !landed && RollXuanyuanMiss(person,defender.Deployment.BattleId);
        if (landed) scriptTables.CountPhysicalHit(countedSlot);
        int damage = landed ? HitDamage(attacker, defender, terrainA, terrainD, counterDepth != 0, rollVariation:true,halfDamage:halfDamage,special:special) : 0;
        damage = FinishDamage(attacker, defender, damage);
        critical = sharedCritical ?? (special ? SpecialCritical(attacker) : RollCritical(attacker,defender,counterDepth));
        if (spearCounter && sharedCritical == null && !special && defender.Health > 0) attacker.Status |= 2;
        int? criticalText = null;
        if (critical && sharedCritical == null)
        {
            int lineRoll = RollPercent();
            if (battlefield != null && (special ? attacker.Deployment.PersonId != 1 : lineRoll < 25))
                criticalText = OfficerRecords.CriticalTextId(data,attacker.Deployment.PersonId,Roll);
        }
        // 0x433418 sends a shared critical straight to the multiplier. The second-swing
        // protection at 0x405F73 is checked for every target.
        if ((secondSwing || (critical && sharedCritical == null && !special)) && defender.Gear.Effect(57).HasValue)
            damage = 0;
        else if (critical)
            damage = Math.Min(defender.Health, damage * 3 / 2);
        int target = defender.Deployment.BattleId;
        var before = Reading(target);
        defender.Health -= damage;
        int magicLoss = glare ? -ChangeMagic(target,-defender.Magic) : 0;
        return new CombatHit(attacker.Deployment.BattleId,target,before,defender.Health,critical,defender.Status)
            { MagicLoss = magicLoss,CriticalText = criticalText };
    }

    private bool RollCritical(Combatant attacker,Combatant defender,int counterDepth)
    {
        int morale = attacker.Morale, targetMorale = defender.Morale;
        World?.RecordCriticalCheck(defender.Deployment.PersonId,morale,targetMorale);
        int chance = CriticalChance(attacker,counterDepth,morale,targetMorale);
        return RollPercent() < chance;
    }

    private int CriticalChance(Combatant attacker,int counterDepth,int morale,int targetMorale) =>
        World?.HasPairedCritical(attacker.Deployment.PersonId,counterDepth) == true || attacker.Gear.Effect(41).HasValue
            ? 100 : FollowupChance(morale,targetMorale);

    private static bool SpecialCritical(Combatant attacker) => attacker.Deployment.PersonId is not (7 or 26);

    private int SecondStrikeChance(Combatant attacker,Combatant defender,int counterDepth) =>
        attacker.Gear.Effect(84).HasValue ? 100 : counterDepth != 0 ? 0 :
            FollowupChance(FormationStat(attacker,Agility),FormationStat(defender,Agility));

    // 0x4dc9e0 runs even on misses, before the caller's critical multiplier.
    private int FinishDamage(Combatant attacker, Combatant defender, int damage)
    {
        int person = attacker.Deployment.PersonId;
        if (person == scriptTables.SelfSacrificeHolder && attacker.Health < attacker.MaxHealth * 60 / 100)
            damage = damage * 130 / 100;
        else if (person == 19)
            damage += attacker.Spirit * 15 / 100;
        return Math.Min(defender.Health, damage);
    }

    public int PhysicalHitChance(int attacker, int defender, bool confused,bool special = false,bool thunderOpening = false)
    {
        var source = units[attacker];
        var target = units[defender];
        if (special)
        {
            if (source.Deployment.PersonId != 1 || confused) return 100;
            int training = scriptTables.Spirit.AxeTraining;
            return 50 + (source.Gear.Id(0) == 25 && training > 0 ? source.Gear.Level(0)*(training >= 3 ? 4 : 2) : 0);
        }
        if (IsRanged(source) && target.Gear.Effect(56).HasValue) return 0;
        if (confused) return 100;
        int chance = Math.Min(100,HitChance(FormationStat(source,Agility),FormationStat(target,Agility)) + (source.Gear.Effect(39) ?? 0));
        chance = Math.Max(0,chance - (target.Gear.Effect(53) ?? 0));
        if (target.Gear.Effect(55) is not int defense) return chance;
        chance = Math.Max(0,chance-defense);
        return thunderOpening ? Math.Max(1,chance-26) : chance;
    }

    private static bool IsRanged(Combatant unit) => unit.Deployment.Family is 4 or 5 or 15 or 23;

    private int HitDamage(Combatant attacker, Combatant defender, byte terrainA, byte terrainD, bool counter, bool rollVariation,bool halfDamage = false,bool special = false)
    {
        // 0x4d7e77 bypasses terrain, counter scaling and the damage roll for effect 85.
        if (attacker.Gear.Effect(85) is int fixedDamage) return fixedDamage;
        int offense = FormationStat(attacker,Attack) * TerrainModifier(attacker, terrainA) / 10;
        int defense = special && attacker.Deployment.PersonId == 17 ? 0 :
            FormationStat(defender,Defense) * TerrainModifier(defender, terrainD) / 10;
        int damage = Math.Max(1, attacker.Level + 35 + (offense - defense) / 2);
        damage = damage * ClassMatchupPercent(attacker.Deployment.Family,defender.Deployment.Family) / 100;
        if (IsRanged(attacker)) damage -= damage * (defender.Gear.Effect(61) ?? 0) / 100;
        int movementClass = scriptTables.MovementClass(defender.Deployment.Family);
        if (movementClass == 0)
            damage += damage * (attacker.Gear.Effect(45) ?? 0)/100;
        else if (movementClass == 2)
            damage += damage * (attacker.Gear.Effect(88) ?? 0)/100;
        if (attacker.Gear.Effect(89).HasValue && battlefield != null)
        {
            int distance = battlefield.ChargeDistance(attacker.Deployment.BattleId);
            for (int i = 0; i < distance; i++) damage = (int)(unchecked((uint)damage*110)/100);
        }
        if (counter) damage = Math.Max(1, damage * 3 / 4);
        if (halfDamage) damage = Math.Max(1, damage / 2);
        if (!counter && !halfDamage && attacker.Gear.Effect(87).HasValue)
            damage = (int)(unchecked((uint)damage * (10u+(uint)scriptTables.Grudge(attacker.Deployment.Slot))) / 10);
        if (!rollVariation) return damage;
        int roll = Roll(7);
        return Math.Max(1, damage + (roll > 2 ? roll - 2 : -roll));
    }

    // The current matchup jump table starts at 0x4D2140.
    private static int ClassMatchupPercent(int attackerFamily,int defenderFamily) => (attackerFamily,defenderFamily) switch
    {
        (1, 3) or (21, 6) => 75,
        (1, 4) or (4, 3 or 7 or 13 or 20 or 24) or (7, 2) or (8, 6 or 19)
            or (15, 3 or 7 or 13 or 16 or 17 or 20 or 24) or (20, 1 or 2) => 150,
        (0, 16 or 17) or (2, 4) or (5, 9 or 10 or 18) or (6, 5 or 21) => 125,
        (3, 1) => 200,
        _ => 100
    };

    internal int TerrainPercent(int person,byte terrain) => TerrainModifier(units[person],terrain)*10;

    private int TerrainModifier(Combatant unit, byte terrain)
    {
        if (terrain >= TerrainCount)
            return 0;
        int value = data.Families[unit.Deployment.Family][terrain];
        if (unit.Deployment.PersonId == 6 && terrain is 9 or 10 or 13) value = 11;
        if ((sbyte)value < 10 && EquipmentEffect(unit.Deployment.BattleId,86) != null) value = 10;
        return value == 0xff ? 0 : value;
    }

    private static int HitChance(int agility, int target)
    {
        if (agility >= target * 2)
            return 100;
        if (agility >= target)
            return 90 + (agility - target) * 10 / target;
        int half = target / 2;
        if (agility >= half)
            return 60 + (agility - half) * 30 / Math.Max(1,half);
        int third = target / 3;
        return 30 + Math.Max(0, agility - third) * 30 / Math.Max(1, third);
    }

    private static int FollowupChance(int stat, int target) =>
        stat >= target * 3 ? 100 :
        stat >= target * 2 ? 20 + (stat - target * 2) * 80 / target :
        stat >= target ? 2 + (stat - target) * 18 / target : 1;

    public int Roll(int count) => ScriptRoll(ref randomState,count);

    internal static int ScriptRoll(ref uint state,int count)
    {
        // The original executable's 0x47FAE7 generator and 0x47FB13 modulus.
        if (count < 2) return 0;
        state = unchecked(state * 0x41c64e6d + 0x3039);
        return (int)((state >> 16) & 0x7fff) % count;
    }

    private sealed class Combatant(CombatEngine combat,DeployedUnit unit, int[] raw, byte[] growth, CombatGear gear,
        int baseHealth, int baseMagic, int range)
    {
        public DeployedUnit Deployment { get; set; } = unit;
        public int[] Raw { get; } = raw;
        public byte[] Growth { get; } = growth;
        public int[] Stats { get; } = (int[])raw.Clone();
        public int[] Buffs { get; } = [3,3,3,3,3,3];
        public CombatGear Gear { get; } = gear;
        public int Level { get; set; }
        public int Experience { get; set; }
        public int BaseStat(int stat)
        {
            int value = Gear.EquippedStat(stat,Stats[stat]);
            return combat.World?.PairedStat(Deployment.PersonId,stat,value) ?? value;
        }
        public int ScaleStat(int value) => Deployment.Side >= 2
            ? (int)((long)value*combat.EnemyStatPercent/100) : value;
        public int StatBeforeDifficulty(int stat) => Math.Min(9999, BaseStat(stat)
            * combat.scriptTables.Spirit.BattleStatPercent(Deployment.Slot,(byte)Buffs[stat]) / 100);
        public int Stat(int stat) => ScaleStat(StatBeforeDifficulty(stat));
        private int CalibratedStat(int stat) => Gear.Effect(54).HasValue
            ? Math.Max(StatBeforeDifficulty(CombatEngine.Attack),StatBeforeDifficulty(2)) : StatBeforeDifficulty(stat);
        public int AttackBeforeDifficulty => CalibratedStat(CombatEngine.Attack);
        public int Spirit => ScaleStat(CalibratedStat(2));
        public int Morale => Stat(MoraleStat);
        public int BaseHealth { get; set; } = baseHealth;
        public int BaseMagic { get; set; } = baseMagic;
        public int MaxHealth => Math.Clamp(BaseHealth + Gear.Bonus(5), 1, 9999);
        public int MaxMagic => Math.Clamp(BaseMagic + Gear.Bonus(6), 1, 255);
        public int ClassRange { get; set; } = range;
        // 0x4D3417 gives 张公瑾 a 2–4 tile range as a 神羿骑 before the equipment lookup.
        public int Range
        {
            get
            {
                if (Deployment.PersonId == 204) return 12;
                if (Deployment.PersonId == 25 && Deployment.ClassId == 41) return 4;
                return EquipmentRange;
            }
        }
        public int EquipmentRange
        {
            get
            {
                if (Gear.Effect(42) is int range) return range;
                if (Deployment.ClassId is >= 15 and <= 17 && Gear.Effect(21).HasValue)
                    return Deployment.ClassId == 15 ? 7 : 8;
                return ClassRange;
            }
        }
        public int Health { get; set; }
        public int Status { get; set; }
        public bool CanStrike => Health > 0 && (Status & (8 | 0x20)) == 0;
        public int Magic { get; set; }
    }
}
