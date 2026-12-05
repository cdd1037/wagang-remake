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
        foreach (var (chapter,tile,route,claim,material,amount) in new[]
        {
            (11,(21,9),22,30,3008,5), (11,(21,9),24,30,3008,5),
            (40,(24,8),17,38,3007,7), (41,(27,27),0,24,0,1)
        })
        {
            var battle = Stage(directory,chapter*2+1);
            var hero = battle.Actor(0);
            hero.Position = tile;
            if (route != 0) battle.Flags.Add(route);
            battle.Select(hero);
            Check(battle.PickDestination(tile) != null,"the actor can stay on the treasure");
            battle.FinishPlayerAction();
            int before = chapter == 41 ? battle.Rewards.GetValueOrDefault(97) : battle.World.Memory.Variable(material);
            using var events = battle.CheckEvents().GetEnumerator();
            Check(events.MoveNext() && battle.Events.PickupFlag(events.Current,tile) == claim,
                $"S_{chapter} selects the landing before victory on route {route}");
            Play(battle,events.Current,1);
            int after = chapter == 41 ? battle.Rewards.GetValueOrDefault(97) : battle.World.Memory.Variable(material);
            Check(battle.Flags.Contains(claim) && after-before == amount,"the cache pays exactly once");
            Check(events.MoveNext(),"victory follows the cache");
            Check(events.Current.Title == "战斗胜利",$"S_{chapter} next event after the cache: {events.Current.Title}");
            Play(battle,events.Current,1);
            Check(!events.MoveNext() && battle.Outcome == BattleOutcome.Victory && battle.Flags.Contains(600+chapter) &&
                (chapter != 11 || battle.Flags.Contains(764) == (route == 22)),"victory commits the route's own flags");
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
