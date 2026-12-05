using Wagang.Rules;
using static BattleFixture;

internal static class PickupChecks
{
    private static CampaignSession Stage(string directory,int number)
    {
        var battle = new CampaignSession(directory,number,[new(0,15),new(8,15)]);
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        battle.Actor(0).Presence = UnitPresence.OnMap;
        return battle;
    }

    private static void MoveAndStrike(CampaignSession battle,(int X,int Y) tile,int person)
    {
        var hero = battle.Actor(0);
        var enemy = battle.Actor(person);
        hero.Position = (tile.X,tile.Y-1);
        enemy.Position = (tile.X+1,tile.Y);
        enemy.Presence = UnitPresence.OnMap;
        enemy.Status = 8;
        battle.combat.LoseHealth(person,enemy.HP-1);
        battle.World.Memory.Set(10,1);
        battle.Select(hero);
        Check(battle.PickDestination(tile) != null && battle.World.Memory.Variable(10) == 1,
            $"landing {tile} preserves the previous defeat signal");
        battle.PickAttack();
        Check(battle.World.Memory.Variable(10) == 0,"selecting attack clears the defeat signal");
        battle.combat.RandomState = 512;
        var hits = battle.Strike(hero,enemy);
        Check(hits.Count > 0 && enemy.HP == 0 && battle.World.Memory.Variable(10) == 1,
            "killing attack retains a zero-HP defender and sets the script defeat register");
        battle.FinishPlayerAction();
    }

    internal static void Run(string directory)
    {
        foreach (bool lastPickup in new[] { false,true })
        {
            var battle = Stage(directory,7);
            battle.Flags.Add(52); // The original ambush has lifted the two-bank casualty limit.
            if (lastPickup) battle.Flags.UnionWith([21,22,23,24,25]);
            MoveAndStrike(battle,(12,3),90);
            var order = new List<string>();
            foreach (var section in battle.CheckEvents())
            {
                order.Add(section.Title);
                int previous = battle.Rewards.GetValueOrDefault(90);
                var steps = Play(battle,section,1);
                if (section.Title == "挖宝01")
                    Check(steps.Count(s => s.Kind == SceneOp.Reward && s.Person == 0 && s.Value == 90) == 1 &&
                        battle.Rewards.GetValueOrDefault(90) == previous+1,"S_03 pickup awards the actor exactly one item before spoils");
                if (section.Title == "贾润甫登场") break;
            }
            Check(order.Count(s => s == "挖宝01") == 1 && battle.Flags.Contains(20) &&
                battle.Rewards.GetValueOrDefault(90) >= 1,"S_03 last enemy tile award and one-shot flag");
            Check(lastPickup ? battle.Flags.Contains(60) && battle.Actor(60).Active && !battle.Stopped :
                battle.Outcome == BattleOutcome.Victory && !battle.Flags.Contains(60),
                "S_03 requires the complete treasure set to unlock the reinforcement chain");
        }
        foreach (var (row,flag,item) in new[] { (10,29,65),(11,30,58) })
        {
            var battle = Stage(directory,89);
            battle.Actor(131).Presence = UnitPresence.OnMap;
            battle.Actor(131).Position = (15,8);
            battle.World.Memory.Set(4004,row == 10 ? 1 : 0);
            MoveAndStrike(battle,(29,row),129);
            var order = new List<string>();
            foreach (var section in battle.CheckEvents())
            {
                order.Add(section.Title);
                if (section.Title == "战斗胜利") break;
                Play(battle,section,1);
            }
            Check(order.SequenceEqual(["合并所有HP0撤退",row == 10 ? "挖宝02" : "挖宝03","战斗胜利"]) &&
                battle.Flags.IsSupersetOf([32,flag]) && battle.Actor(131).Active &&
                battle.Rewards.GetValueOrDefault(item) == (row == 10 ? 2 : 1),
                $"S_44 inner keep retreat, tile reward and regional victory at row {row}: {string.Join(',',order)}");
        }
        {
            var battle = Stage(directory,7);
            battle.Flags.UnionWith([20,52,53]);
            var soldier = battle.Actors.First(u => u.Data.Side >= 2 && u.Data.PersonId >= 200);
            MoveAndStrike(battle,(12,3),soldier.Data.PersonId);
            foreach (var section in battle.CheckEvents())
            {
                Check(section.Title != "挖宝01","a previously claimed tile does not pay twice");
                Play(battle,section,1);
            }
            Check(soldier.Presence == UnitPresence.Retired && battle.Outcome == BattleOutcome.Victory,
                "a defeated soldier without a named retreat leaves before the all-enemies victory");
        }
        {
            var battle = Stage(directory,89);
            battle.Actor(8).Presence = UnitPresence.OnMap;
            battle.Actor(8).Position = (29,11); // A different ally occupies the other cache.
            MoveAndStrike(battle,(29,10),129);
            using var events = battle.CheckEvents().GetEnumerator();
            Check(events.MoveNext() && events.Current.Title == "合并所有HP0撤退","retreat keeps priority over both caches");
            Play(battle,events.Current,1);
            Check(events.MoveNext() && events.Current.Title == "挖宝02","only the acting unit's landing defers victory");
            Play(battle,events.Current,1);
            Check(events.MoveNext() && events.Current.Title == "战斗胜利" && !battle.Flags.Contains(30),
                "an unrelated occupied cache does not delay victory");
        }
        {
            var battle = Stage(directory,89);
            battle.Actor(131).Presence = UnitPresence.OnMap;
            battle.Actor(131).Position = (2,16); // The loss of the friendly camp outranks the landing.
            MoveAndStrike(battle,(29,10),129);
            foreach (var section in battle.CheckEvents()) Play(battle,section,1);
            Check(battle.Outcome == BattleOutcome.Defeat && !battle.Flags.Contains(29) &&
                !battle.Rewards.ContainsKey(65),"a qualifying defeat keeps priority over the treasure");
        }
        CheckMaterialPickups(directory);
        CheckBranchedVictories(directory);
        Console.WriteLine("Passed last-enemy tile pickups, retreat flags and conditional reinforcements.");
    }

    private static void CheckBranchedVictories(string directory)
    {
        // Low-difficulty rewards from the released tile events. Keep both S_11 victory branches.
        foreach (var (chapter,tile,claim,reward,amount,foe,enemyCell) in new[]
        {
            (11,(9,16),29,3010,3,260,(10,16)), (11,(21,9),30,3008,5,259,(20,9)),
            (40,(5,32),36,3010,10,275,(6,32)), (40,(24,8),38,3007,7,274,(25,8)),
            (40,(7,15),37,3009,7,275,(6,15)), (40,(31,6),20,94,1,390,(31,7)),
            (40,(5,15),21,93,1,275,(5,14)),
            (41,(21,13),47,3010,8,234,(22,13)), (41,(16,7),48,3010,9,223,(15,7)),
            (41,(3,4),49,3009,8,492,(4,4)), (41,(23,32),50,3008,9,248,(24,32)),
            (41,(3,13),20,94,1,258,(4,13)), (41,(13,3),21,93,1,492,(14,3)),
            (41,(24,4),22,92,1,314,(23,4)), (41,(25,27),23,95,1,248,(25,28)),
            (41,(27,27),24,97,1,859,(27,26))
        })
        foreach (int route in chapter == 11 ? new[] { 22,24 } : new[] { chapter == 40 ? 17 : 14 })
        {
            var battle = new CampaignSession(directory,chapter*2+1,[new(0,30),new(8,30)]);
            Play(battle,battle.Events.Introduction,1);
            var hero = battle.Actor(chapter == 11 ? 8 : 0);
            var enemy = battle.Actor(foe);
            var movement = new MovementRange(battle.Data.Families);
            var empty = new HashSet<(int,int)>();
            List<(int X,int Y)> Approach(BattleActor actor,(int,int) end,HashSet<(int,int)> obstacles) =>
                movement.Find(battle.Map,actor.Position,new(actor.Data.Family,false,false,false,false),255,empty,obstacles)[end];
            Check(hero.Active && enemy.Active && (Approach(enemy,enemyCell,empty).Count == 0 || enemy.AiMode != 2),
                $"S_{chapter} enemy {foe} can reach its test position");
            var path = Approach(hero,tile,[enemyCell]);
            // Reconstruct the last action on the release map after the other enemies have retired.
            foreach (var unit in battle.Actors.Where(u => u != hero && u != enemy)) unit.Presence = UnitPresence.Retired;
            hero.Position = path[^2];
            enemy.Position = enemyCell;
            enemy.Status = 8;
            battle.WriteLiveField(enemy,33,1);
            battle.Flags.Add(route);
            battle.World.Memory.Set(4004,0);
            battle.Select(hero);
            Check(battle.PickDestination(tile) is { Count: 1 } && battle.CanAttack(hero,enemy),
                $"S_{chapter} can step onto {tile} and attack");
            battle.PickAttack();
            battle.combat.RandomState = 512;
            Check(battle.Strike(hero,enemy).Count > 0 && enemy.HP == 0,"the landing attack defeats the last enemy");
            battle.FinishPlayerAction();
            int Stock() => reward >= 3000 ? battle.World.Memory.Variable(reward) : battle.Rewards.GetValueOrDefault(reward);
            int claims = 0;
            foreach (var section in battle.CheckEvents())
            {
                int before = Stock();
                bool pickup = battle.Events.PickupFlag(section,tile) == claim;
                if (section.Title == "战斗胜利")
                    Check(claims == 1 && battle.Flags.Contains(claim),$"S_{chapter} {tile} pays before victory");
                Play(battle,section,1);
                if (pickup)
                {
                    claims++;
                    Check(Stock()-before == amount && battle.Flags.Contains(claim),$"S_{chapter} {tile} reward and claim flag");
                }
            }
            Check(claims == 1 && battle.Outcome == BattleOutcome.Victory && battle.Flags.IsSupersetOf([claim,600+chapter]) &&
                (chapter != 11 || battle.Flags.Contains(764) == (route == 22)),$"S_{chapter} {tile} route {route} victory");
        }
        var ongoing = Stage(directory,23);
        ongoing.Actor(0).Position = (21,9);
        var update = ongoing.Events.Check(ongoing.Checkpoint(),(21,9),[])!;
        Check(update.Title == "战斗胜利","S_11 with neither escape flag keeps its original event priority");
        Play(ongoing,update,1);
        Check(!ongoing.Stopped && ongoing.Flags.Contains(23) && !ongoing.Flags.Contains(30),
            "the objective changes without claiming the tile or ending the battle");

        var field = Stage(directory,83);
        var attacker = field.Actor(0);
        attacker.Position = (27,27);
        var lastEnemy = field.Actor(859);
        lastEnemy.Presence = UnitPresence.OnMap;
        lastEnemy.Status = 8;
        field.WriteLiveField(lastEnemy,33,1);
        field.Flags.Add(14); // The southern army has already mobilized.
        field.Select(attacker);
        field.PickDestination(attacker.Position);
        field.PickAttack();
        field.combat.RandomState = 512;
        Check(lastEnemy.Position == (27,26) && field.Strike(attacker,lastEnemy).Count > 0 && lastEnemy.HP == 0,
            "S_41 defeats the last enemy from the adjacent treasure tile");
        field.FinishPlayerAction();
        foreach (var section in field.CheckEvents())
        {
            if (section.Title == "战斗胜利") Check(field.Flags.Contains(24),"the seal is claimed before victory");
            Play(field,section,1);
        }
        Check(field.Outcome == BattleOutcome.Victory && field.Flags.IsSupersetOf([24,641]) &&
            field.Rewards.GetValueOrDefault(97) == 1,"the S_41 attack earns one seal and the victory flag");
    }

    private static void CheckMaterialPickups(string directory)
    {
        foreach (var (chapter,tile,foeId,friendId,flag,variable,amount) in new[]
        {
            (47,(23,3),192,160,13,3009,10), (47,(1,11),192,160,14,3008,9),
            (48,(14,20),170,414,18,3008,8), (48,(4,16),170,414,19,3007,9)
        })
        foreach (bool automatic in new[] { false,true })
        {
            var battle = new CampaignSession(directory,chapter*2+1,[new(0,45),new(8,45)]);
            foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
            var hero = battle.Actor(0);
            var actor = automatic ? battle.Actor(friendId) : hero;
            var enemy = battle.Actor(foeId);
            hero.Presence = actor.Presence = enemy.Presence = UnitPresence.OnMap;
            hero.Position = (2,2);
            actor.Position = tile;
            enemy.Position = (tile.Item1+1,tile.Item2);
            enemy.Status = 8;
            battle.WriteLiveField(enemy,33,1);
            battle.Flags.UnionWith(chapter == 47 ? Enumerable.Range(16,15) : Enumerable.Range(21,11));
            battle.World.Memory.Set(4004,0);
            if (automatic)
            {
                actor.AiMode = 2;
                battle.World.SetField(friendId,17,0);
                battle.AdvancePhase();
                Check(battle.AutomaticOrder().Contains(actor) && battle.PlanAndMove(actor).Target == enemy &&
                    battle.PlannedStrategy == null,"the friend AI chooses to attack from the cache tile");
            }
            else
            {
                battle.Select(actor);
                Check(battle.PickDestination(tile) != null,"the player can attack from the cache tile");
                battle.PickAttack();
            }
            battle.combat.RandomState = 512;
            Check(battle.Strike(actor,enemy).Count > 0 && enemy.HP == 0,"the cache occupant defeats the last enemy");
            if (!automatic) battle.FinishPlayerAction();

            int before = battle.World.Memory.Variable(variable);
            using var events = battle.CheckEvents().GetEnumerator();
            Check(events.MoveNext() && events.Current.Title == "合并所有HP0撤退","the last enemy retreats before pickup");
            Play(battle,events.Current,1);
            Check(events.MoveNext() && events.Current.Title.StartsWith("秘藏"),
                $"S_{chapter} material cache at {tile} triggers before the victory section (AI: {automatic})");
            Play(battle,events.Current,1);
            Check(battle.Flags.Contains(flag) && battle.World.Memory.Variable(variable) - before == amount,
                $"S_{chapter} clears the cache at {tile} and grants exactly {amount} before victory");
            Check(events.MoveNext() && events.Current.Title == "战斗胜利","the victory section follows the completed cache");
            Play(battle,events.Current,1);
            Check(!events.MoveNext() && battle.Outcome == BattleOutcome.Victory && battle.Flags.Contains(600+chapter) &&
                battle.Flags.Contains(flag) && battle.World.Memory.Variable(variable) - before == amount + (chapter == 48 ? 2 : 0),
                "victory preserves the cache flag and grants its own materials once");
        }
    }
}
