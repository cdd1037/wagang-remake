using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class PhysicalAttackChecks
{
    internal static void CheckPhysicalPlayback(CampaignSession battle)
    {
        var hero = battle.Actor(0);
        var enemy = battle.Actor(210);
        var helper = battle.Actor(35);
        hero.Position = (6,6);
        enemy.Position = (7,6);
        helper.Position = (7,7);
        enemy.Status = helper.Status = 0;
        battle.World.SetField(35,17,0); // A 玄术骑 helper could confuse the defender and prevent the counter.
        battle.combat.AddStat(0,3,1000);
        battle.combat.AddStat(210,1,1000);
        battle.combat.RestoreHealth(210);
        battle.combat.RandomState = 512;
        var states = battle.Actors.ToDictionary(u => u.Data.PersonId,u => u.Reading);
        var hits = battle.Siege(hero,enemy).ToList();
        Check(hits.Count(h => h.Attacker == 0 && !h.Secondary) == 2 && hits.Any(h => h.Attacker == 210) &&
            hits.Any(h => h.Attacker == 35) && helper.Acted,"siege swing order");
        helper.Position = (5,6);
        var piercing = battle.Strike(enemy,hero);
        Check(piercing.Any(h => h.Attacker == 210 && h.Defender == 35 && h.Secondary),"piercing target");
        hits.AddRange(piercing);
        var settledSeed = battle.combat.RandomState;
        foreach (var hit in hits)
        {
            Check(states[hit.Defender] == hit.Before,"hit playback started from a later state");
            Check(hit.Damage >= 0 && hit.RemainingHP >= 0,"out of bounds damage");
            states[hit.Defender] = hit.Before with { HP = hit.RemainingHP };
            if (hit.Growth is not {} growth) continue;
            foreach (var change in growth)
            {
                Check(states[change.Person] == change.Before,"growth playback order");
                states[change.Person] = change.After;
            }
        }
        Check(states.All(pair => battle.Actor(pair.Key).Reading == pair.Value) && settledSeed == battle.combat.RandomState,
            "playback diverged from the settled battle");
        Check(hits.Any(h => h.Growth is { Count: > 0 }),
            "missing growth");
    }

    internal static void CheckSiegeStopsOnDefeat(string directory)
    {
        foreach (bool leaderKills in new[] { true, false })
        {
            var battle = new CampaignSession(directory,7,[new(0,15),new(4,15),new(32,15)]);
            var leader = battle.Actor(0);
            var firstHelper = battle.Actor(4);
            var lastHelper = battle.Actor(32);
            var target = battle.Actors.First(a => a.Data.Side >= 2);
            foreach (var actor in battle.Actors) actor.Presence = UnitPresence.Hidden;
            foreach (var actor in new[] { leader, firstHelper, lastHelper, target })
            {
                actor.Presence = UnitPresence.OnMap;
                battle.World.SetField(actor.Data.PersonId,17,0);
                battle.World.SetField(actor.Data.PersonId,26,255);
                battle.WriteLiveField(actor,31,0);
            }
            battle.Map.ScriptTerrain = (_,_) => 0;
            leader.Position = (5,5);
            firstHelper.Position = (7,5);
            lastHelper.Position = (6,6);
            target.Position = (6,5);
            target.Status = 8;
            int targetId = target.Data.PersonId;
            battle.World.SetField(targetId,7,9999);
            battle.combat.RestoreHealth(targetId);
            battle.combat.LoseHealth(targetId,target.HP-(leaderKills ? 1 : 200));
            // 墨阳剑 gives the leader 60 damage per hit and the first helper 168 before criticals.
            battle.World.EquipSlot(0,0,21,1,0);
            battle.World.EquipSlot(4,0,21,10,0);
            battle.combat.RandomState = 1;
            var skipped = leaderKills ? firstHelper : lastHelper;
            var before = skipped.Reading;

            var hits = battle.Siege(leader,target);

            int killer = (leaderKills ? leader : firstHelper).Data.BattleId;
            Check(hits.Count > 0 && hits[0].Attacker == leader.Data.BattleId &&
                hits.Any(h => h.Attacker == killer && h.Damage > 0 && h.RemainingHP == 0) &&
                hits.All(h => h.Attacker == leader.Data.BattleId || h.Attacker == killer) &&
                battle.World.Memory.Variable(10) == 1,"a lethal siege ends the exchange and records the kill");
            Check((battle.LiveField(firstHelper,31) & 6) == (leaderKills ? 0 : 6) &&
                (battle.LiveField(lastHelper,31) & 6) == 0 && skipped.Reading == before,
                "only helpers who attack spend their action and gain experience");
        }
    }

    internal static void CheckCounterEquipment(CampaignSession battle)
    {
        var hero = battle.Actor(0);
        var enemy = battle.Actor(210);
        hero.Position = (6,6);
        enemy.Position = (7,6);
        hero.Status = enemy.Status = 0;
        foreach (int person in new[] { 0,210 })
        {
            battle.World.SetField(person,7,9999);
            battle.combat.RestoreHealth(person);
        }
        battle.World.SetField(0,20,32); // 水火虬龙棒
        battle.World.SetField(0,26,59); // 小乖
        battle.World.SetField(210,20,30); // 擂鼓瓮金槌
        battle.combat.AddStat(210,4,1000);
        var helper = battle.Actor(35);
        helper.Position = (7,7);
        helper.Status = 0;
        battle.World.SetField(35,17,0); // Keep this equipment check independent of 玄术骑 confusion.
        enemy.Facing = 2;
        battle.combat.RandomState = 1; // The opening siege strike needs to hit for the facing check.
        var hits = battle.Siege(hero,enemy).Where(h => !h.Secondary).ToArray();
        var counters = hits.Where(h => h.Attacker == 210).ToArray();
        Check(counters.Length == 2 && counters.All(h => h.Defender == 0 && h.Critical && h.Damage == 0) &&
            hits[^1].Attacker == 0 && hits[^2].Attacker == 210 && hits.Any(h => h.Attacker == 35),
            "the siege leader answers once after both protected counter swings");
        Check(hits[0].Damage > 0 && hits[0].Facing is { DefenderBefore:2, ReactionDirection:3 } &&
            counters[0].Facing is { AttackerBefore:2, AttackDirection:3 } && enemy.Facing == 3,
            "a defender that took damage faces its attacker when its counter begins");

        battle.World.SetField(0,20,30);
        battle.World.SetField(210,26,59);
        battle.combat.AddStat(210,3,1000); // Without the hammer the hero has only a 1% follow-up chance.
        enemy.Status = 8; // Both swings land.
        enemy.Facing = 2;
        battle.combat.RandomState = 42;
        var swings = battle.Strike(hero,enemy).Where(h => h.Attacker == 0 && !h.Secondary).ToArray();
        Check(swings.Length == 2 && !swings[0].Critical && swings[0].Damage > 0 && swings[1].Damage == 0,
            "小乖 lets an ordinary first hit through and cancels the follow-up");
        Check(!swings[0].TurnsDefender && swings[1].TurnsDefender &&
            swings.All(h => h.Facing is { DefenderBefore:2, ReactionDirection:3 }) && enemy.Facing == 3,
            "the damaging swing preserves facing and the completely guarded follow-up turns the defender");
        Check(battle.combat.SpecialBlow(0,210,0,0)[0].Damage > 0,"小乖 lets 苍龙过阵枪's forced critical through");
    }

    internal static void CheckStrikeAilments(CampaignSession battle)
    {
        var hero = battle.Actor(0);
        var enemy = battle.Actor(210);
        hero.Position = (6,6);
        enemy.Position = (7,6);
        hero.Status = enemy.Status = 0;
        battle.World.SetField(210,7,9999);
        battle.combat.RestoreHealth(210);
        battle.combat.AddStat(0,3,1000);
        battle.World.SetField(0,20,33); // 折铁挝金刀
        battle.combat.RandomState = 1;
        var hits = battle.Strike(hero,enemy);
        Check(hits.Count == 2 && hits[0].StatusBefore == 0 && hits[0].StatusAfter == 8 &&
            hits[1].StatusBefore == 8 && enemy.Status == 8 && hits.All(h => h.Attacker == 0),
            "first swing confuses the defender before the follow-up and prevents a counter");

        var extra = battle.Actor(35);
        extra.Position = (5,6);
        extra.Status = 0;
        enemy.Status = 0;
        battle.World.SetField(210,20,29); // 北极箭
        battle.World.SetField(0,26,59); // 小乖
        battle.combat.AddStat(210,3,3000);
        var volley = battle.Strike(enemy,hero);
        Check(hero.Status == 0 && volley.Any(h => h.Secondary && h.Defender == 35 && h.StatusAfter == 4)
            && extra.Status == 4,"piercing seals the secondary target independently of the protected primary");
    }

    internal static void CheckAttackAreas(CampaignSession battle)
    {
        var hero = battle.Actor(0);
        var primary = battle.Actor(210);
        var north = battle.Actor(234);
        var east = battle.Actor(235);
        var diagonal = battle.Actor(236);
        hero.Position = (4,5);
        primary.Position = (7,5);
        north.Position = (7,4);
        east.Position = (8,5);
        diagonal.Position = (8,4);
        battle.Actor(35).Position = (7,6);
        battle.World.SetField(0,17,17); // 无影剑 with 强化间谍 gains range 3–5 and area 2.
        battle.World.SetField(0,26,77);
        battle.World.SetField(0,20,31); // 强化间谍 takes priority over the weapon's area 1.
        battle.combat.AddStat(0,0,300);
        foreach (var enemy in new[] {primary,north,east,diagonal})
        {
            battle.World.SetField(enemy.Data.PersonId,7,9999);
            battle.combat.RestoreHealth(enemy.Data.PersonId);
            enemy.Status = 8;
        }
        north.Facing = 2;
        Check(!battle.combat.CanReach(0,2,0) && battle.combat.CanReach(0,5,0),"upgraded spy range");
        var seed = battle.combat.RandomState;
        var splash = battle.PreviewPhysicalArea(hero,primary.Position);
        Check(splash.SequenceEqual([(7,4),(8,5),(7,6),(6,5),(8,4),(8,6),(6,6),(6,4)]),
            "spy preview includes all eight neighbors regardless of occupancy");
        var ally = battle.Actor(35);
        Check(battle.PreviewPhysicalArea(hero,hero.Position).Count == 0 && battle.PreviewPhysicalArea(hero,(6,5)).Count == 0,
            "no overlay at the origin or inside minimum range");
        Check(battle.PreviewPhysicalArea(hero,ally.Position).Contains(primary.Position) && !battle.CanAttack(hero,ally),
            "an allied center previews the surrounding cells without becoming attackable");
        var empty = battle.PreviewPhysicalArea(hero,(6,6));
        Check(battle.At((6,6)) == null && empty.Count == 8 && empty.Contains(primary.Position) && !empty.Contains((6,6)),
            "empty centers preview the surrounding cells only");
        Check(battle.combat.RandomState == seed,"area previews consume no combat rolls");
        byte terrain = battle.Terrain(hero.Position);
        int preview = battle.combat.PreviewDamage(0,north.Data.PersonId,terrain,battle.Terrain(north.Position));
        var first = battle.Strike(hero,primary).Take(4).ToArray();
        Check(first.Select(h => h.Defender).SequenceEqual(new[] {210,234,235,236}) &&
            first.Skip(1).All(h => h.Secondary && h.Critical == first[0].Critical),
            "spy splash uses native target order, skips the ally and includes the diagonal");
        int expected = preview/2;
        if (first[1].Critical) expected = expected*3/2;
        Check(expected > 20 && Math.Abs(first[1].Damage-expected) <= 6,"area 2 secondary damage is halved before variation");
        Check(first[1].Facing == null && north.Facing == 2,"a secondary target keeps its own facing");

        battle.World.SetField(0,26,255);
        battle.World.SetField(0,17,49); // 箭车 normally extends five cells beyond the target.
        Check(battle.combat.AttackArea(0) == 1,"凤翅镏金镗 overrides the class pattern");
        Check(battle.PreviewPhysicalArea(hero,primary.Position).SequenceEqual([(7,4),(8,5),(7,6),(6,5)]),
            "weapon overrides the cart preview with four neighbors");
        battle.World.SetField(0,20,255);
        north.Position = (12,5);
        battle.combat.LoseHealth(north.Data.PersonId,north.HP-1);
        battle.World.Memory.Set(10,0);
        Check(battle.PreviewPhysicalArea(hero,primary.Position).SequenceEqual([(8,5),(9,5),(10,5),(11,5),(12,5)]),
            "arrow cart preview includes intervening empty cells and the distant target");
        Check(battle.PreviewPhysicalArea(hero,(1,5)).SequenceEqual([(0,5)]),
            "piercing preview reverses direction and clips at the edge");
        Check(battle.PreviewPhysicalArea(hero,(14,5)).Count == 0,"out-of-range cells have no area overlay");
        int[] line = battle.Strike(hero,primary).Take(3).Select(h => h.Defender).ToArray();
        Check(line.SequenceEqual(new[] {210,235,234}),"arrow cart reaches the fifth cell beyond intervening empty cells");
        Check(primary.Active && north.HP == 0 && battle.World.Memory.Variable(10) == 1,
            "a secondary kill sets the retreat event flag even when the primary survives");
    }
}
