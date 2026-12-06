using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class DeploymentChecks
{
    internal static async Task Run(string directory,string savePath)
    {
        var pending = CampaignSession.FromSave(directory,savePath);
        foreach (int unusable in new[] {-1,10,199,200})
        {
            pending.Story.NextFile = unusable;
            Check(!pending.CanEnterBattle,$"unavailable campaign entry {unusable}");
        }
        pending.Story.NextFile = 11;
        pending.Story.Ended = true;
        Check(!pending.CanEnterBattle,"an ending closes the campaign entry");
        pending.Story.Ended = false;
        Check(pending.CanEnterBattle,"later static deployment is available from the scenario data");
        var sixth = await pending.EnterBattle(directory,_ => Task.FromResult<int[]?>([])) ??
            throw new InvalidOperationException("Expected the data-driven S_05 deployment.");
        sixth.Save(savePath);
        Check(sixth.BattleNumber == 11 && sixth.World.ReadSortie().SequenceEqual([0]) &&
            CampaignSession.FromSave(directory,savePath).BattleNumber == 11,"later static deployment can be saved and loaded");
        Console.WriteLine("Passed data-driven campaign entry and save restoration for S_05.");
        await CheckDeploymentFlags(directory);
        await CheckOpeningBranches(directory);
        await CheckVariableDeployment(directory);
        await CheckRandomDeployment(directory);
        CheckIssuedEquipment(directory);
    }

    private static void CheckIssuedEquipment(string directory)
    {
        string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
        try
        {
            foreach (var (number,helmet,bonus) in new[] { (13,64,40),(101,65,80) })
            {
                var battle = new CampaignSession(directory,number,[new(0,15)]);
                var enemy = battle.Actors.Single(a => a.Data.Slot == 35);
                int person = enemy.Data.PersonId;
                Check(enemy.Equipment(2) == helmet && enemy.MaxHP == battle.World.Field(person,7)+bonus &&
                    enemy.HP == enemy.MaxHP && enemy.MP == enemy.MaxMP,
                    $"helmet {helmet} is applied before filling the deployment's current HP and MP");
                battle.combat.LoseHealth(enemy.Data.BattleId,7);
                battle.combat.ChangeMagic(enemy.Data.BattleId,-1);
                battle.Save(path);
                var restored = CampaignSession.FromSave(directory,path).Actor(enemy.Data.BattleId);
                Check(restored.HP == enemy.MaxHP-7 && restored.MP == enemy.MP,
                    "reading a battle save preserves actual damage and spent MP");
            }

            var atYan = new CampaignSession(directory,97,[new(0,50)]);
            var rider = atYan.Actor(414);
            Check(rider.Level == 48 && rider.EquipmentLevel(0) == 3 && rider.EquipmentLevel(1) == 3 &&
                rider.EquipmentExperience(0) == 255 && rider.EquipmentExperience(1) == 255,
                "S_48 Yan cavalry starts with capped default weapon and armor experience");
            atYan.combat.RandomState = 42;
            Check(atYan.combat.ApplyForging(rider) == null && atYan.combat.RandomState != 42,
                "capped default gear consumes the forging roll without gaining experience or producing a report");

            int equipCode = rider.Equipment(0)+2;
            atYan.World.Equip([414,equipCode,2,0,0,0,0],true);
            atYan.combat.RandomState = 42;
            Check(atYan.combat.ApplyForging(rider) is { Slot: 0, Leveled: false } && rider.EquipmentExperience(0) == 1,
                "a script-issued level-two weapon still gains forging experience");
            atYan.World.Equip([414,equipCode,3,0,0,0,0],true);
            Check(rider.EquipmentExperience(0) == 255,"a script-issued level-three weapon is capped");
            atYan.World.SetField(414,22,99);
            atYan.Save(path);
            atYan = CampaignSession.FromSave(directory,path);
            rider = atYan.Actor(414);
            atYan.combat.RandomState = 42;
            Check(rider.EquipmentLevel(0) == 3 && rider.EquipmentExperience(0) == 255 &&
                atYan.combat.ApplyForging(rider) == null,"legacy level-three experience cannot forge a level-four weapon");
        }
        finally { File.Delete(path); }
    }

    private static async Task CheckDeploymentFlags(string directory)
    {
        var pending = new CampaignSession(directory);
        pending.ApplyStep(new(SceneOp.Victory));
        pending.World.SetSortie([0]);
        pending.Story.NextFile = 89;
        string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
        try
        {
            foreach (bool enabled in new[] { false,true })
            {
                if (enabled) pending.Flags.Add(803);
                Check(pending.CanEnterBattle,"flag-dependent deployment is available");
                var next = await pending.EnterBattle(directory,_ => throw new InvalidOperationException("Unexpected sortie choice.")) ??
                    throw new InvalidOperationException("Expected S_44.");
                int present = enabled ? 21 : 20, absent = enabled ? 20 : 21;
                Check(next.ScriptActor(present) != null && next.ScriptActor(absent) == null,"S_44 selects one allied roster");
                if (enabled) next.Flags.Remove(803);
                else next.Flags.Add(803);
                next.Save(path);
                var restored = CampaignSession.FromSave(directory,path);
                Check(restored.Flags.Contains(803) != enabled && restored.ScriptActor(present) != null &&
                    restored.ScriptActor(absent) == null,"loading uses entry flags for the roster and live flags for gameplay");
                restored.AdvancePhase();
                restored.AdvancePhase();
                _ = restored.StartPhaseEffects().ToArray();
                Check(restored.Actor(224).Position == (14,29) && !restored.AutomaticOrder().Contains(restored.Actor(224)),
                    "S_44 preserves its off-map deployment without scheduling that unit for an action");
            }
            pending.Story.NextFile = 77;
            foreach (bool enabled in new[] { false,true })
            {
                if (enabled) pending.Flags.Add(272);
                var next = await pending.EnterBattle(directory,_ => throw new InvalidOperationException("Unexpected sortie choice."));
                Check(next!.Actor(46).Equipment(0) == (enabled ? 11 : 33),"S_38 issues the weapon from the selected branch");
            }
            // Distinct routes have different sortie menus. Conflicting route flags cannot supply a single menu.
            pending.Story.NextFile = 59;
            pending.Flags.Add(855);
            Check(pending.CanEnterBattle,"one S_29 route supplies a sortie menu");
            pending.World.SetField(15,16,0);
            pending.World.SetField(18,16,0);
            var sortie = await pending.EnterBattle(directory,_ => Task.FromResult<int[]?>([]));
            Check(sortie!.World.ReadSortie().Contains(15) && !sortie.World.ReadSortie().Contains(18),
                "S_29 uses the route's forced member when preparing the sortie");
            pending.Flags.Add(854);
            Check(!pending.CanEnterBattle,"conflicting S_29 routes do not reuse a cached formation");
        }
        finally { File.Delete(path); }
        Console.WriteLine("Passed flag-dependent campaign deployment and save restoration.");
    }

    private static async Task CheckOpeningBranches(string directory)
    {
        var slots = BattleScenario.LoadCampaign(directory,81).Deployment!;
        Check(slots.Select()!.Layout.Body.Count(i => i.Code == 0x4b) == 12 &&
            slots.Select(new HashSet<int> {827,866,876})!.Layout.Body.Count(i => i.Code == 0x4b) == 15,
            "S_40 nested jumps complete the selected slots and reach map creation");

        var pending = new CampaignSession(directory);
        pending.ApplyStep(new(SceneOp.Victory));
        async Task<CampaignSession> Enter(int number)
        {
            pending.Story.NextFile = number;
            Check(pending.CanEnterBattle,"expected an available campaign deployment");
            return await pending.EnterBattle(directory,_ => Task.FromResult<int[]?>([])) ??
                throw new InvalidOperationException("Unexpected sortie cancellation.");
        }
        string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
        try
        {
            pending.Flags.Add(710);
            var first = await Enter(95);
            Check(first.ScriptActor(95) != null && first.ScriptActor(121) == null,"S_47 skips the alternative roster");
            first.Flags.Add(737);
            first.Save(path);
            var restored = CampaignSession.FromSave(directory,path);
            Check(restored.ScriptActor(95) != null && restored.Flags.Contains(737),"S_47 restores its original jump path");
            pending.Flags.Add(737);
            var second = await Enter(95);
            Check(second.ScriptActor(121) != null && second.ScriptActor(95) == null,"S_47 falls through to the other roster");

            pending.World.SetField(1,16,0);
            pending.World.SetField(9,16,0);
            var delayed = await Enter(23);
            Play(delayed,delayed.Events.Introduction,1);
            Check(delayed.Conditions.Length == 0 && delayed.Goal.Length == 0,"S_11 keeps its later objective undisclosed");
            for (int i = 0; i < 6; i++) delayed.AdvancePhase();
            foreach (var section in delayed.CheckEvents())
            {
                Play(delayed,section,2);
                if (delayed.Goal.Length > 0) break;
            }
            Check(delayed.Goal == "歼灭所有敌军！" && delayed.Conditions.Contains("我军任何部队败退") && delayed.Flags.Contains(11),
                "S_11 announces the third-turn objective and writes its one-shot flag");
        }
        finally { File.Delete(path); }
        Console.WriteLine("Passed forward deployment jumps and delayed battle objectives.");
    }

    private static async Task CheckVariableDeployment(string directory)
    {
        var pending = new CampaignSession(directory);
        pending.ApplyStep(new(SceneOp.Victory));
        pending.World.SetSortie([0]);
        pending.World.Memory.Set(3941,498);
        pending.World.Memory.Set(3943,500);
        pending.World.Memory.Set(3945,502);
        string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
        try
        {
            foreach (var (number,cell) in new[] { (109,(4,2)),(111,(28,6)),(113,(8,3)),(115,(12,27)) })
            {
                pending.Story.NextFile = number;
                Check(pending.CanEnterBattle,"variable-backed reinforcement roster is available");
                var battle = await pending.EnterBattle(directory,_ => throw new InvalidOperationException("Unexpected sortie menu."));
                Check(battle!.Actor(498).Data.Slot == 15 && battle.Actor(500).Data.Slot == 16 &&
                    battle.Actor(500).Position == cell && battle.Actor(502).Data.Slot == 17,
                    "sparse rows use their scripted coordinates and consecutive runtime slots");
                if (number != 111) continue;
                Check(battle.Actor(28).Data.Slot == 18 && battle.Actor(406).Data.Slot == 19,
                    "later fixed allies coexist with all selected reinforcements");
                battle.World.Memory.Set(3943,499);
                battle.Save(path);
                var restored = CampaignSession.FromSave(directory,path);
                Check(restored.World.Memory.Variable(3943) == 499 && restored.Actor(500).Position == cell &&
                    restored.ScriptActor(499) == null,"save restores the entry roster independently of live EVs");
            }
            pending.Story.NextFile = 111;
            pending.World.Memory.Set(3941,500);
            Check(!pending.CanEnterBattle,"duplicate resolved person IDs invalidate the cached formation");
            pending.World.Memory.Set(3941,1024);
            Check(!pending.CanEnterBattle,"out-of-range reinforcement is rejected before entry");
            pending.World.Memory.Set(3941,0);
            var reduced = await pending.EnterBattle(directory,_ => throw new InvalidOperationException("Unexpected sortie menu."));
            Check(reduced!.ScriptActor(498) == null && reduced.Actor(500).Data.Slot == 15 &&
                reduced.Actor(28).Data.Slot == 17,"zero skips the reinforcement and changing EVs rebuilds the formation");
        }
        finally { File.Delete(path); }
        Console.WriteLine("Passed variable-backed reinforcement deployments and save restoration.");
    }

    private static async Task CheckRandomDeployment(string directory)
    {
        var pending = new CampaignSession(directory);
        pending.ApplyStep(new(SceneOp.Victory));
        pending.World.SetSortie([0]);
        async Task<CampaignSession> Enter(int number,uint seed)
        {
            pending.Story.NextFile = number;
            pending.combat.RandomState = seed;
            Check(pending.CanEnterBattle && pending.CanEnterBattle && pending.combat.RandomState == seed,
                "checking deployment does not advance campaign RNG");
            var next = await pending.EnterBattle(directory,_ => throw new InvalidOperationException("Unexpected sortie menu."));
            Check(next != null && next.combat.RandomState == seed && pending.combat.RandomState == seed,
                "opening playback starts from the same random state as the formation");
            return next!;
        }
        string path = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
        try
        {
            foreach (var (seed,ally) in new[] { (2u,183),(5u,165) })
            {
                var battle = await Enter(49,seed);
                Check(battle.Actor(ally).Position == (14,6),"S_24 selects its guest from the nested random branches");
                Check(battle.Scene(battle.Events.Introduction,() => 0).Take(2).Select(s => s.Kind)
                    .SequenceEqual([SceneOp.BattleMapCard,SceneOp.FadeFromBlack]),
                    "S_24 reaches the map after deployment");
                uint after = seed;
                for (int i = 0; i < 3; i++) CombatEngine.ScriptRoll(ref after,100);
                Check(battle.combat.RandomState == after,"the opening consumes exactly three rolls");
                battle.Save(path);
                var loaded = CampaignSession.FromSave(directory,path);
                Check(loaded.Actor(ally).Position == (14,6) && loaded.combat.RandomState == after,
                    "loading restores both the original random roster and the current RNG");
            }

            pending.World.SetField(19,1,200);
            foreach (bool route in new[] { false,true })
            {
                if (route) pending.Flags.Add(803);
                var battle = await Enter(61,2);
                Check((battle.ScriptActor(20) == null) == route && pending.World.Field(19,1) == 200,
                    "S_30 selects the route without writing portraits during preview");
                _ = battle.Scene(battle.Events.Introduction,() => 0).First();
                Check(battle.World.Field(19,1) == 159 && battle.World.Field(13,1) == 213 && battle.World.Memory.Variable(0) == 213,
                    "S_30 applies both portrait transfers during playback");
            }

            pending.Flags.Add(827);
            pending.World.SetField(14,16,0);
            pending.World.SetField(14,18,47);
            pending.World.SetField(14,23,40);
            pending.World.SetField(14,24,2);
            pending.World.SetField(14,25,0);
            var combined = await Enter(73,5);
            Check(combined.Actor(128).Position == (33,14) && combined.ScriptActor(26) == null,
                "S_36 combines the campaign route with the random ally roster");
            var guest = combined.Actor(14);
            int armour = guest.Equipment(1);
            Check(guest.Level == 47 && guest.AiMode == 0 && guest.Data.Side == 1 &&
                armour == pending.World.Field(14,23),"a party member in an allied slot retains campaign level and gear");
            using var steps = combined.Scene(combined.Events.Introduction,() => 0).GetEnumerator();
            Check(steps.MoveNext() && steps.Current.Kind == SceneOp.BattleMapCard &&
                steps.MoveNext() && steps.Current.Kind == SceneOp.FadeFromBlack &&
                steps.MoveNext() && steps.Current.Kind == SceneOp.Music,"S_36 runs its post-map setup");
            Check(guest.Data.ClassId == 8 && guest.Equipment(1) == armour &&
                combined.World.Field(0,1) == 70,"post-map class and portrait writes run without reissuing deployment gear");
            combined.Save(path);
            var restoredGuest = CampaignSession.FromSave(directory,path).Actor(14);
            Check(restoredGuest.Level == 47 && restoredGuest.Data.ClassId == 8 && restoredGuest.Equipment(1) == 40 &&
                restoredGuest.AiMode == 0,"the allied party member's class, gear and orders survive loading");

            foreach (var (level,job) in new[] { (19,6),(20,7),(39,7),(40,8) })
            {
                pending.World.SetField(14,18,level);
                var battle = await Enter(73,5);
                foreach (var step in battle.Scene(battle.Events.Introduction,() => 0).Take(3)) battle.ApplyStep(step);
                Check(battle.Actor(14).Data.ClassId == job,"S_36 assigns exactly one class at each tier boundary");
            }
            pending.World.SetField(14,16,255);
            var guestBattle = await Enter(73,5);
            guestBattle.World.SetField(14,23,255);
            foreach (var step in guestBattle.Scene(guestBattle.Events.Introduction,() => 0).Take(3)) guestBattle.ApplyStep(step);
            Check(guestBattle.Actor(14).Equipment(1) == 43,"S_36 equips the tournament guest after class assignment");
        }
        finally { File.Delete(path); }
        Console.WriteLine("Passed random deployment, pre-map transfers and post-map setup.");
    }
}
