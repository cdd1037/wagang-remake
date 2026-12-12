using System;
using System.Collections.Generic;
using System.Linq;

namespace Wagang.Rules;

internal sealed partial class CombatEngine
{
    internal const int MaxCharacterLevel = 70;

    public int Level(int pid) => units[pid].Level;
    public int Experience(int pid) => units[pid].Experience;
    public int Magic(int pid) => units[pid].Magic;
    public int MaxMagic(int pid) => units[pid].MaxMagic;
    public int Equipment(int pid, int slot) => units[pid].Gear.Id(slot);
    public int BaseMovement(int pid)
    {
        var unit = units[pid];
        int points = unit.Gear.Movement(unit.Deployment.Movement);
        return World?.MountedMovement(pid,unit.Gear.Id(2),points) ?? points;
    }
    public int EquipmentLevel(int pid, int slot) => units[pid].Gear.Level(slot);
    public int EquipmentExperience(int pid,int slot) => units[pid].Gear.Experience(slot);
    public int EquipmentNextLevel(int pid,int slot) => units[pid].Gear.NextLevel(slot);
    public int BaseStat(int pid,int stat)
    {
        var unit = units[pid];
        return unit.ScaleStat(unit.BaseStat(stat));
    }
    public int RangeCode(int pid) => units[pid].Range;
    public int RawStat(int pid, int stat) => units[pid].Raw[stat];
    public int Buff(int pid, int stat) => units[pid].Buffs[stat];
    public void SetBuff(int pid, int stat, int stage) => units[pid].Buffs[stat] = stage;
    public int? EquipmentEffect(int pid, int effect) => units[pid].Gear.Effect(effect);

    public void ResetMagicAndBuffs(int pid)
    {
        var u = units[pid];
        u.Magic = u.MaxMagic;
        Array.Fill(u.Buffs,3);
    }

    public int ChangeMagic(int pid, int delta)
    {
        var u = units[pid];
        int previous = u.Magic;
        u.Magic = delta <= 0 ? Math.Max(0,previous+delta) : (int)Math.Min((long)previous+delta,u.MaxMagic);
        return u.Magic - previous;
    }

    public int ChangeHealth(int pid, int delta)
    {
        var u = units[pid];
        int previous = u.Health;
        u.Health = delta <= 0 ? Math.Max(0,previous+delta) : (int)Math.Min((long)previous+delta,u.MaxHealth);
        return u.Health - previous;
    }

    public void ChangeBuff(int pid, int stat, bool up)
    {
        var b = units[pid].Buffs;
        b[stat] = up ? (b[stat] < 3 ? 3 : 6) : (b[stat] > 3 ? 3 : 0);
    }

    public bool TryUseFruit(int pid, int stat, int value)
    {
        var u = units[pid];
        if (u.Raw[stat] >= 100) return false;
        u.Raw[stat] = Math.Min(100, u.Raw[stat] + value);
        AddStat(pid,stat,value);
        ChangeBuff(pid,stat,true);
        return true;
    }

    internal void ApplyPromotionVitals(int pid)
    {
        var u = units[pid];
        u.BaseHealth = Math.Min(9999,u.BaseHealth+(byte)(2*u.Growth[5]));
        if (u.BaseMagic != 1) u.BaseMagic = Math.Min(255,u.BaseMagic+(byte)(2*u.Growth[6]));
        u.Health = u.MaxHealth;
        u.Magic = u.MaxMagic;
    }

    internal void AwardLevelFruit(int pid,int points)
    {
        var u = units[pid];
        if (!SuppressCharacterExperience)
        {
            scriptTables.GradeBonus = 5;
            GrantExperience(u,points);
        }
        u.Health = u.MaxHealth;
        u.Magic = u.MaxMagic;
    }

    internal bool SuppressCharacterExperience { get; set; }

    private static int CatchupPenalty(int level,int average,int divisor)
    {
        int gap = Math.Max(0,level-average);
        return divisor == 0 ? gap : (gap+divisor-1)/divisor;
    }

    private void Grow(Combatant u, int levels)
    {
        // 0x41D46E grants the first five growth rolls one higher grade without jitter.
        int lucky = Roll(5);
        var (member,average) = battlefield?.GrowthContext(u.Deployment.BattleId) ?? (true,u.Level);
        for (int i = 0; i < u.Growth.Length; i++)
        {
            bool bonus = scriptTables.GradeBonus != 0;
            bool jitter = member && !bonus;
            int growth = jitter ? JitterGrowth(u.Growth[i]) : u.Growth[i];
            if (i < 5)
            {
                int grade = AttributeGrade(u.Raw[i]);
                if (!jitter) grade = Math.Max(2,grade);
                int gain = AttributeGain(scriptTables,u.Deployment.PersonId,i,growth,grade,lucky);
                u.Stats[i] = Math.Min(9999,u.Stats[i] + levels*gain);
            }
            else
            {
                // HP and MP discard the jitter result. 0x4D806A compares the pre-level-up stats.
                int gain = u.Growth[i];
                if (member && u.BaseMagic != 1)
                {
                    int divisor = i == 5 ? (u.Level+490)/Math.Max(u.BaseHealth,1) : u.Level/Math.Max(u.BaseMagic,1);
                    gain -= CatchupPenalty(u.Level,average,divisor);
                }
                if (i == 5) u.BaseHealth = Math.Clamp(u.BaseHealth+levels*gain,1,9999);
                else if (u.BaseMagic != 1) u.BaseMagic = Math.Clamp(u.BaseMagic+levels*gain,1,255);
            }
        }
        u.Level += levels;
        u.Health = Math.Min(u.MaxHealth,u.Health + u.Growth[5]);
        u.Magic = Math.Min(u.MaxMagic,u.Magic + u.Growth[6]);
    }

    internal static int AttributeGain(ScriptTables tables,int person,int stat,int growth,int grade,int lucky)
    {
        if (tables.GradeBonus > 0)
        {
            tables.GradeBonus--;
            grade++;
        }
        int gain = (growth+grade)/2;
        if ((byte)person == 10 && stat == lucky) gain++;
        return Math.Max(1,gain);
    }

    private void AddExperience(Combatant u, int points) =>
        GrantExperience(u,points * (100 + u.Gear.Bonus(8)) / 100);

    public void AwardDuel(int person, int points) => GrantExperience(units[person],points);
    internal static int DuelExperience(int difference) => KillExperience(difference);

    // Record the actual rolled gains. Animation can run after several awards have already resolved.
    private readonly Dictionary<(int Id,int Level),int[]> levelChanges = [];
    public int[]? LevelChanges(int person,int level) => levelChanges.GetValueOrDefault((person,level));

    private void GrantExperience(Combatant u, int points)
    {
        if (SuppressCharacterExperience || u.Level >= MaxCharacterLevel) return;
        int total = u.Experience + points;
        while (total >= 100 && u.Level < MaxCharacterLevel)
        {
            var gains = new int[] { u.Stats[0],u.Stats[1],u.Stats[2],u.Stats[3],u.Stats[4],u.BaseHealth,u.BaseMagic };
            if (scriptTables.Spirit.BoostsLevelGrowth) scriptTables.GradeBonus = 5;
            Grow(u,1);
            for (int i=0;i<5;i++) gains[i] = u.Stats[i]-gains[i];
            gains[5] = u.BaseHealth-gains[5];
            gains[6] = u.BaseMagic-gains[6];
            levelChanges[(u.Deployment.BattleId,u.Level)] = gains;
            total -= 100;
        }
        u.Experience = u.Level >= MaxCharacterLevel ? 255 : total;
    }

    private static int KillExperience(int difference) => difference > 0
        ? Math.Min(200, 32 + difference*8) : Math.Max(10, 32 + difference*4);

    private int BattleKillExperience(int difference,int target) =>
        KillExperience(difference) * (target == bossId ? 2 : 1);

    // Award the maximum over the targets once per sequence.
    private void FinishPhysicalAttack(Combatant attacker,List<CombatHit> hits)
    {
        // 0x405C6C uses accumulated primary damage before experience or a counterattack.
        int person = attacker.Deployment.BattleId;
        if (attacker.Health < attacker.MaxHealth && attacker.Gear.Effect(81).HasValue)
        {
            var before = Reading(person);
            if (ChangeHealth(person,hits.Where(hit => !hit.Secondary).Sum(hit => hit.Damage)/2) > 0)
                hits[^1] = hits[^1] with { LifeDrain = new(person,before,Reading(person)) };
        }
        var start = Reading(person);
        int weapon = ApplyHitExperience(attacker,hits);
        var after = Reading(person);
        if (start != after && attacker.Deployment.Side == 0)
            hits[^1] = hits[^1] with { Growth = [..hits[^1].Growth ?? [],new(person,start,after,WeaponGain:weapon)] };
    }

    internal int ArmorAward(int attacker,int person,bool damaged)
    {
        var target = units[person];
        if (target.Deployment.Side != 0) return 0;
        int points = damaged ? target.Level > units[attacker].Level ? 3 : 4 : 1;
        return target.Gear.CombatAward(1,target.Gear.ScaleExperience(points));
    }

    internal GrowthChange[] ApplyArmorAward(int target,int points)
    {
        if (points == 0) return [];
        var before = Reading(target);
        units[target].Gear.Gain(1,points);
        var after = Reading(target);
        return before == after ? [] : [new(target,before,after,ArmorGain:points)];
    }

    private int ApplyHitExperience(Combatant attacker,IReadOnlyList<CombatHit> hits)
    {
        int exp = 0, weapon = 0;
        foreach (var hit in hits)
        {
            var target = units[hit.Defender];
            int difference = target.Level - attacker.Level;
            int points = hit.Damage > 0 && hit.RemainingHP == 0 ? BattleKillExperience(difference,target.Deployment.PersonId)
                : difference > 0 ? Math.Min(100,8+difference*2) : Math.Max(1,8+difference);
            exp = Math.Max(exp,points);
            bool damaged = hit.Damage > 0 || hit.MagicLoss > 0;
            weapon = Math.Max(weapon, damaged ? difference < 0 ? 2 : 3 : 1);
        }
        if (!attacker.Deployment.PlayerControlled) return 0;
        AddExperience(attacker,exp);
        weapon = attacker.Gear.CombatAward(0,attacker.Gear.ScaleExperience(weapon));
        attacker.Gear.Gain(0,weapon);
        return weapon;
    }

    internal (int Experience,int Weapon) StrategyAward(int caster,int side,
        IReadOnlyList<(int Person,bool Killed,bool Hurt)> results,bool emptyHurricane)
    {
        var u = units[caster];
        // 0x4242F9 scores an empty 飓风 against its own caster, skipping the weapon gain.
        int exp = emptyHurricane ? 10 : side >= 2 ? 20 : 0, weapon = side >= 2 ? 3 : 0;
        foreach (var result in results)
        {
            var target = units[result.Person];
            int difference = target.Level - u.Level;
            int points = side >= 2 ? 20 : result.Killed ? BattleKillExperience(difference,target.Deployment.PersonId) : difference > 0
                ? Math.Min(100,10 + difference*4) : Math.Max(5,10 + difference/2);
            exp = Math.Max(exp,points);
            weapon = Math.Max(weapon,difference < 0 ? 2 : 3);
        }
        if (!u.Deployment.PlayerControlled && u.Deployment.Side != 0) return default;
        return (SuppressCharacterExperience || u.Level >= MaxCharacterLevel ? 0 : exp*(100+u.Gear.Bonus(8))/100,u.Gear.CombatAward(0,weapon));
    }

    public void AwardStrategyExperience(int caster,int side,IReadOnlyList<(int Person,bool Killed,bool Hurt)> results,
        bool emptyHurricane = false,bool awardArmor = true)
    {
        if (awardArmor && side == 0)
            foreach (var result in results)
                if (result.Hurt) units[result.Person].Gear.Gain(1,ArmorAward(caster,result.Person,true));
        if (!units[caster].Deployment.PlayerControlled && units[caster].Deployment.Side != 0) return;
        var award = StrategyAward(caster,side,results,emptyHurricane);
        GrantExperience(units[caster],award.Experience);
        units[caster].Gear.Gain(0,award.Weapon);
    }

    public (int Weapon,int Armor) Regenerate(BattleActor actor,int terrain)
    {
        int pid = actor.Data.BattleId;
        var u = units[pid];
        int percent = terrain switch { 18 => 25, 19 or 20 or 22 => 20, 21 => 15, _ => 0 };
        int hp = u.MaxHealth * percent / 100;
        if (u.Gear.Effect(18) is int divisor && divisor > 0) hp += u.MaxHealth/divisor;
        ChangeHealth(pid,hp);
        ChangeMagic(pid,u.Gear.Effect(19) ?? 0);

        if (actor.Data.Side != 0) return default;
        int weapon = u.Gear.ScaleExperience(u.Gear.Effect(22) ?? 0);
        int armor = u.Gear.ScaleExperience(u.Gear.Effect(23) ?? 0);
        u.Gear.Gain(0,weapon);
        u.Gear.Gain(1,armor);
        return (weapon,armor);
    }

    public IEnumerable<int> DecayBuffs(int pid)
    {
        var u = units[pid];
        int halfMorale = u.Raw[MoraleStat]/2; // 0x43C798 and 0x43C77C both pass zero to GetAbility.
        int recovery = u.Gear.Effect(20).HasValue ? 100 : halfMorale;
        for (int i = 0; i < u.Buffs.Length; i++)
        {
            int stage = u.Buffs[i];
            int next = stage switch
            {
                >= 5 => stage-1, <= 1 => stage+1,
                4 when RollPercent() < (halfMorale > 50 ? 10 : 60-halfMorale) => 3,
                2 when RollPercent() < recovery => 3,
                _ => stage
            };
            if (stage != 3 && next == 3) yield return i;
            u.Buffs[i] = next;
        }
    }
}
