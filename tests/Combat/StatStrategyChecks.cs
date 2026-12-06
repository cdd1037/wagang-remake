using Wagang.Rules;
using static BattleFixture;

internal static class StatStrategyChecks
{
    internal static void Run(string directory)
    {
        CheckSpiritBattleStatPercents(directory);
        var battle = new CampaignSession(directory);
        var caster = battle.Actor(0);
        var ally = battle.Actors.First(u => u != caster && u.Data.Side < 2);
        var enemy = battle.Actors.First(u => u.Data.Side >= 2);
        foreach (var u in battle.Actors) u.Presence = UnitPresence.Hidden;
        foreach (var u in new[] { caster,ally,enemy })
        {
            u.Presence = UnitPresence.OnMap;
            u.Status = 0;
        }
        caster.Position = (5,5);
        ally.Position = (6,5);
        enemy.Position = (6,6);
        ally.Data = ally.Data with { ClassId = 24,Family = 8 };
        enemy.Data = enemy.Data with { ClassId = 27,Family = 9 };
        battle.World.SetField(0,8,200);

        void Cast(int id,BattleActor target)
        {
            caster.Acted = false;
            battle.combat.ChangeMagic(0,200);
            var spell = SelectStrategy(battle,caster,id);
            var cast = battle.UseCommand(target.Position).Cast;
            Check(cast != null,"cast "+spell.Name);
            battle.FinishCast(cast!);
            battle.FinishPlayerAction();
        }

        Cast(54,ally);
        Check(ally.Buff(0) == 6 && ally.Buff(2) == 6 && caster.Buff(0) == 6 && enemy.Buff(0) == 3,
            "点兵 raises both stats on hybrid classes and reaches only allies in the cross");
        int movement = ally.Movement;
        Cast(48,ally);
        Check(ally.Movement == movement+2,"急行 updates the movement budget");
        caster.Status = 16;
        ally.Status = 0x7f;
        enemy.Status = 8;
        Cast(47,ally);
        Check(ally.Status == 1 && caster.Status == 0 && enemy.Status == 8,
            "超脱 clears exactly the six ailments on friendly units across the area");
        Cast(28,enemy);
        Check(enemy.Buff(2) == 0 && enemy.Buff(0) == 3,"威慑 lowers spirit on a spellcaster");
    }

    private static void CheckSpiritBattleStatPercents(string directory)
    {
        var campaign = new CampaignSession(directory,31,[new(0,20)]);
        campaign.ApplyStep(new(SceneOp.Victory));
        campaign.Story.ScriptNumber = 32;
        campaign.Story.Scene = 2;
        campaign.Flags.UnionWith([1293,1301,1302]);
        var memory = campaign.World.Memory;
        memory.Set(3010,80);
        memory.Set(1027,3);
        memory.Set(1028,3);
        memory.Set(3219,3);
        memory.Set(3220,3);

        var field = new CampaignSession(directory);
        CheckRates(field,120,80);
        foreach (var (officer,unlock,percent,playerBoost,enemyPenalty) in new[] {(7,3000,130,130,80),(8,3002,60,130,60)})
        {
            memory.Set(4001,officer);
            var story = campaign.BeginStory(directory);
            var steps = story.Play(() => 1,clicked:644).ToArray();
            Check(steps.Any(op => op.Code == 0x69 && op.Text == "解锁「宿痕」能力！"),
                "the R_16 offering reaches the spirit unlock");
            campaign.FinishStory(story);
            Check(memory.Variable(unlock) == 1 && memory.Variable(unlock+1) == percent,
                "the R_16 spirit unlock writes its enable byte and battle percentage");
            campaign.World.CopyCampaignTo(field.World,[0]);
            CheckRates(field,playerBoost,enemyPenalty);
        }

        string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".wgb");
        try
        {
            field.Save(path);
            CheckRates(CampaignSession.FromSave(directory,path),130,60);
        }
        finally { File.Delete(path); }

        field.World.Memory.Set(3000,0x100);
        field.World.Memory.Set(3002,0x100);
        CheckRates(field,120,80);
    }

    private static void CheckRates(CampaignSession field,int playerBoost,int enemyPenalty)
    {
        var ally = field.Actors.First(u => u.Data.Slot is >= 15 and < 35);
        var enemy = field.Actors.First(u => u.Data.Slot >= 35);
        foreach (var (unit,boost,penalty) in new[] {(field.Actor(0),playerBoost,80),(ally,120,80),(enemy,120,enemyPenalty)})
            for (int stat=0; stat<5; stat++)
            {
                int id = unit.Data.BattleId;
                field.combat.SetBuff(id,stat,3);
                int baseValue = unit.Stat(stat);
                field.combat.SetBuff(id,stat,6);
                Check(unit.Stat(stat) == baseValue*boost/100,"buff percentage follows the deployment slot and spirit unlock");
                field.combat.SetBuff(id,stat,0);
                Check(unit.Stat(stat) == baseValue*penalty/100,"debuff percentage follows the deployment slot and spirit unlock");
            }
    }
}
