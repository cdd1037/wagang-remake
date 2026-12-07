using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class PhysicalDamageChecks
{
    internal static void CheckDamageModifiers(CampaignSession battle,string directory)
    {
        const int wang = 13, luo = 19, target = 59;
        CombatEngine Deploy(int person)
        {
            var sortie = BattleSetup.Load(battle.Data,battle.Events.Introduction,[new(person,10)]);
            return CombatEngine.Load(battle.Data,sortie,battle.World.Tables,42);
        }
        var combat = Deploy(wang);
        Check(battle.World.Tables.SelfSacrificeHolder == 1024,"standalone entry has no 舍命 holder");
        battle.World.Memory.Set(3980,wang);
        combat.SetScriptField(target,7,9999);
        combat.RestoreHealth(target);
        int Preview(int person) => combat.PreviewDamage(person,target,0,0);
        int baseDamage = Preview(wang);
        int threshold = combat.MaxHealth(wang)*60/100;
        combat.LoseHealth(wang,combat.Health(wang)-threshold);
        Check(Preview(wang) == baseDamage,"舍命 excludes the exact threshold");
        combat.LoseHealth(wang,1);
        Check(baseDamage >= 4 && Preview(wang) == baseDamage*130/100,"舍命 increases the physical forecast below the threshold");
        combat.LoseHealth(target,combat.Health(target)-1);
        Check(Preview(wang) == 1,"舍命 damage capped at remaining HP");

        combat.RestoreHealth(target);
        combat.SetScriptField(wang,20,21); // 墨阳剑
        combat.SetScriptField(wang,21,1);
        Check(Preview(wang) == 60*130/100,"fixed damage still receives 舍命");
        battle.World.Memory.Set(3980,1024);
        combat.SetScriptField(wang,21,10);
        Check(combat.PreviewDamage(wang,target,1,9) == 168,"墨阳剑 level ten ignores terrain and base damage");
        combat.AddStat(wang,3,1000);
        int distance = Enumerable.Range(1,5).First(dx => combat.CanReach(wang,dx,0));
        var counter = combat.CounterOnly(wang,target,1,9,distance,0).Single();
        Check(counter.Damage == (counter.Critical ? 252 : 168),"fixed counter damage skips counter scaling and random variation");

        combat = Deploy(luo);
        combat.AddStat(luo,0,300);
        combat.SetScriptField(luo,26,55); // 阵谱 takes the higher battle attack and spirit.
        combat.AddStat(target,3,1000);
        int spirit = combat.Stat(luo,0);
        Check(spirit > combat.Stat(luo,2) && combat.Spirit(luo) == spirit,"阵谱 calibrates the spirit used for 智将");
        combat.SetScriptField(target,7,9999);
        combat.RestoreHealth(target);
        combat.RandomState = 42; // The first percent roll is 81.
        Check(combat.PhysicalHitChance(luo,target,false) < 81,"智将 miss fixture");
        var hit = combat.Strike(luo,target,0,0,1,0,allowCounter:false).First();
        int extra = spirit*15/100;
        Check(hit.Damage == (hit.Critical ? extra*3/2 : extra),"智将 adds calibrated spirit on a miss before critical damage");
    }

    internal static void CheckGrudge(CampaignSession battle,string directory)
    {
        var combat = battle.combat;
        var hero = battle.Actor(0);
        var primary = battle.Actor(210);
        var extra = battle.Actor(234);
        hero.Position = (4,5);
        primary.Position = (5,5);
        extra.Position = (6,5);
        hero.Status = 0;
        primary.Status = extra.Status = 8;
        battle.World.SetField(0,20,31); // Four-neighbor splash.
        battle.World.SetField(0,23,46); // 天玉玲珑铠.
        foreach (var target in new[] {primary,extra})
        {
            battle.World.SetField(target.Data.PersonId,7,9999);
            combat.RestoreHealth(target.Data.PersonId);
        }
        int Preview() => combat.PreviewDamage(0,210,0,0);
        var tables = battle.World.Tables;
        int normal = Preview();
        battle.World.Memory.Write(ScriptTables.GrudgeCounters+hero.Data.Slot,5,1);
        Check(Preview() == normal*15/10 && tables.Grudge(primary.Data.Slot) == 0,"grudge forecast reads without counting a hit");
        var hits = combat.Strike(0,210,0,0,1,0,allowCounter:false);
        int swings = hits.Count(h => !h.Secondary);
        Check(swings > 0 && hits.Count == 2*swings && tables.Grudge(primary.Data.Slot) == swings+1 &&
            tables.Grudge(extra.Data.Slot) == swings-1,"splash credits the previous index, including across swings");
        using var files = new TestFiles();
        string save = files.PathFor();
        battle.Save(save);
        battle = CampaignSession.FromSave(directory,save);
        tables = battle.World.Tables;
        Check(tables.Grudge(hero.Data.Slot) == 5 && tables.PreviousStrikeTarget == 1,"grudge and strike cursor survive a save");
        battle.World.SetField(0,20,255); // Drop the splash weapon for a single-target blow.
        battle.combat.SpecialBlow(0,210,0,0);
        Check(tables.Grudge(255) == 1 && tables.PreviousStrikeTarget == 0,"single target after splash credits the empty slot");
        battle.AdvancePhase();
        battle.StartPhaseEffects().ToArray();
        Check(tables.Grudge(hero.Data.Slot) == 5,"friend phase keeps grudge");
        battle.AdvancePhase();
        battle.StartPhaseEffects().ToArray();
        Check(tables.Grudge(hero.Data.Slot) == 0 && tables.Grudge(primary.Data.Slot) > 0,"enemy phase clears player-side slots");
        battle.AdvancePhase();
        battle.StartPhaseEffects().ToArray();
        Check(tables.Grudge(primary.Data.Slot) == 0,"player phase clears enemy slots");
    }

    internal static void CheckFormationStats(CampaignSession battle)
    {
        var hero = battle.Actor(0);
        var ally = battle.Actor(35);
        var enemy = battle.Actor(210);
        hero.Position = (4,5);
        enemy.Position = (5,5);
        ally.Position = (3,4);
        hero.Status = ally.Status = enemy.Status = 0;
        battle.World.SetField(0,17,46);
        battle.World.SetField(35,17,46);
        battle.World.SetField(210,17,46); // Same family, opposite slot group.
        battle.World.SetField(0,2,350);
        foreach (var unit in new[] {hero,enemy})
        {
            battle.World.SetField(unit.Data.PersonId,7,3000);
            battle.combat.RestoreHealth(unit.Data.PersonId);
        }
        int Attack() => battle.combat.PreviewDamage(0,210,0,0);
        int Defense() => battle.combat.PreviewDamage(210,0,0,0);
        ally.Status = 8;
        int alone = Attack(), exposed = Defense();
        ally.Status = 0;
        Check(Attack() > alone && Defense() < exposed,"狄骑 gains attack and defense from a diagonal friendly slot");
        ally.Status = 0x40;
        Check(Attack() == alone && Defense() == exposed,"lost and confused neighbors are excluded");

        battle.World.SetField(0,17,18);
        battle.World.SetField(35,17,20);
        battle.World.SetField(0,20,25);
        battle.World.SetField(0,5,160);
        battle.World.SetField(210,5,130);
        Check(hero.BaseStat(3) == 200,"八卦宣花斧 adds 25 percent of base agility");
        int chance = battle.combat.PhysicalHitChance(0,210,false);
        ally.Status = 0;
        Check(battle.combat.PhysicalHitChance(0,210,false) > chance && hero.Stat(3) == 200,
            "武师 gets formation agility for physical hit rate while its officer stat stays at 200");
        battle.World.SetField(0,20,24);
        battle.World.SetField(0,6,160);
        Check(hero.BaseStat(4) == 192,"瓦面金装锏 adds 20 percent of base morale");
    }
}
