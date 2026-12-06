using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class RecoveryChecks
{
    internal static void Run(string directory)
    {
        var game = new CampaignSession(directory,7,[new(24,10)]);
        var archer = game.Actor(24);
        var foes = game.Actors.Where(u => u.Data.Side >= 2).Take(2).ToArray();
        var enemy = foes[0];
        var extra = foes[1];
        foreach (var unit in game.Actors) unit.Presence = UnitPresence.Hidden;
        foreach (var unit in new[] { archer,enemy,extra })
        {
            unit.Presence = UnitPresence.OnMap;
            game.World.SetField(unit.Data.PersonId,7,3000);
            game.combat.RestoreHealth(unit.Data.PersonId);
        }
        archer.Position = (4,5);
        enemy.Position = (5,5);
        extra.Position = (6,5);
        game.World.SetField(24,17,6);
        game.World.SetField(24,20,48); // 转物魔锋, on a piercing class
        game.World.SetField(24,26,255);
        game.World.SetField(enemy.Data.PersonId,26,81); // 笼屉
        game.combat.AddStat(24,3,1000);
        game.combat.LoseHealth(24,1500);
        game.combat.LoseHealth(enemy.Data.PersonId,100);
        enemy.Status = extra.Status = 8;
        var hits = game.Strike(archer,enemy);
        int drain = hits.Where(h => !h.Secondary).Sum(h => h.Damage)/2;
        Check(hits.Count == 4 && hits[0].BunHealing == 70 && hits[0].RemainingHP+70 == hits[2].Before.HP &&
            hits[3].LifeDrain is {} healed && healed.After.HP-healed.Before.HP == drain && drain > 0,
            "free bun restores before follow-up; life drain counts only primary damage from both swings");

        game.World.SetField(24,26,81);
        game.World.Memory.Set(3223,3);
        game.World.Inventory.Stacks[87] = 1;
        game.combat.ChangeMagic(24,255);
        enemy.Status = 0;
        int mp = archer.MP;
        var hit = game.combat.SpecialBlow(enemy.Data.PersonId,24,0,0)[0];
        Check(hit.Damage > 0 && archer.MP == Math.Max(0,mp-hit.Damage) && hit.BunHealing == 70 &&
            !game.Rewards.ContainsKey(87),"贯石 spends MP on surviving a physical hit and player 笼屉 consumes one bun");
        Check(game.combat.SpecialBlow(enemy.Data.PersonId,24,0,0)[0].BunHealing == 0,"empty player bag");

        var story = game.World.Fork(new() { [3223]=0x100, [3257]=200, [3451]=20 });
        story.SetField(24,8,100);
        story.SetField(24,20,255);
        story.SetField(24,26,67);
        int attack = story.Field(24,2)!.Value;
        Check(new OfficerReading(story,24).Stat(0) == attack+210,
            "贯石 town attack reads the full stage and uses base MP plus the accessory");

        game.combat.RestoreHealth(enemy.Data.PersonId);
        game.World.SetField(24,8,200);
        game.combat.ChangeMagic(24,200);
        game.strategies[17].LearningLevels[archer.Data.ClassId] = 1; // 旋风
        enemy.Status = 8;
        game.Select(archer);
        game.PickDestination(archer.Position);
        game.SelectCommand(new(BattleCommandKind.Strategy,17));
        var cast = game.UseCommand(enemy.Position).Cast!;
        var impact = cast.Impacts.Single(i => i.Unit == enemy);
        int hp = enemy.HP;
        game.FinishCast(cast);
        Check(impact.HealthChange < 0 && impact.BunHealing == Math.Min(-impact.HealthChange,70) &&
            enemy.HP == hp+impact.HealthChange+impact.BunHealing,"enemy strategy bun heals even below the physical threshold");

        game.World.Memory.Set(10,0);
        game.combat.LoseHealth(enemy.Data.PersonId,enemy.HP-51);
        var stage = new EexSection("伤害退场",[],[new(0,0x4d,
            [0,enemy.Data.PersonId,0,0,0,0,0,65535,65535,0,65535,50,0])]);
        var steps = Play(game,stage,0);
        Check(steps.Select(s => s.Kind).SequenceEqual(new[] { SceneOp.StageDamage, SceneOp.Retire }) &&
            enemy.Presence == UnitPresence.Retired && game.World.Memory.Variable(10) == 1,
            "scripted loss down to one HP retreats immediately and signals EV[10]");
    }
}
