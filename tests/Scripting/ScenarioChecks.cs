using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class ScenarioChecks
{
    internal static void Run(string directory)
    {
        int files = 0, sections = 0, jumps = 0, cross = 0;
        foreach (string path in Directory.EnumerateFiles(directory,"?_*.wagan").Order())
        {
            if (Path.GetFileName(path)[0] is not ('R' or 'S')) continue;
            using var reader = new BinaryReader(File.OpenRead(path));
            foreach (var scene in EexSection.ReadFile(reader))
            foreach (var section in scene)
            {
                sections++;
                foreach (var op in section.Body.Where(op => op.Code == 0x76))
                {
                    Check(op.JumpSection!.Body[op.JumpTo].Offset == op.Offset+8L+op.Args[0],"relative jump target");
                    if (!ReferenceEquals(op.JumpSection,section)) cross++;
                    jumps++;
                }
            }
            files++;
        }
        var session = new CampaignSession(directory);
        var world = session.World;
        var memory = world.Memory;
        CheckOfficerSkills(session);
        memory.Set(800,unchecked((int)0xcafebabe));
        memory.Set(801,0);
        memory.Calculate([1,0,2,5,800]);
        memory.Calculate([1,0,0,0,2]);
        memory.Calculate([0,0,2,0,unchecked((int)0x89abcdef)]);
        Check((uint)memory.Variable(800) == 0xcdefbabe && memory.Variable(801) == 0x89ab,"unaligned EV alias");
        memory.Calculate([2,801,1,0,65535]);
        Check(memory.Variable(801) == 0,"saturating unsigned subtraction");

        var second = EexScenario.Load(directory,3);
        var retreat = second.Scenes[1].Single(s => s.Title == "张大宾撤退确认");
        Play(session,retreat,1);
        Check(memory.Variable(0) == 115 && memory.Variable(2001) == session.Actor(0).HP &&
            memory.Variable(2001+35) == session.Actor(59).HP && session.Flags.Contains(50) &&
            session.Rewards.GetValueOrDefault(87) == 1,"S_01 retreat scans 115 slots and awards item");

        IEnumerable<EexSection> Blocks(int number,string title)
        {
            foreach (var scene in EexScenario.Load(directory,number).Scenes)
            foreach (var section in scene)
            {
                for (int i = 0; i < section.Body.Length; i++)
                {
                    var op = section.Body[i];
                    if (op.Code == 2 && op.Text == title && op.SkipTo > i)
                        yield return new EexSection(title,[],section.Body[(i+1)..op.SkipTo]);
                }
            }
        }
        var mounts = Blocks(23,"行动声音变化").ToArray();
        Play(session,mounts[0],1);
        Check(world.Tables.MovementClass(26) == 0,"S_11 mounted combat and footstep classification");
        Play(session,mounts[1],1);
        Check(world.Tables.MovementClass(26) == 2,"S_11 dismount restores the infantry classification");
        Play(session,Blocks(25,"强制更改大河显字").Single(),1);
        Check(world.Tables.TerrainName(13,"大河") == "海洋","S_12 terrain name word copies");

        using var saves = new TestFiles();
        string snapshot = saves.PathFor();
        session.Save(snapshot);
        var loaded = CampaignSession.FromSave(directory,snapshot);
        Check(loaded.World.Tables.TerrainName(13,"大河") == "海洋" &&
            loaded.World.Memory.Read(EexMemory.PT+36) == memory.Read(EexMemory.PT+36),"restored script table and PT[9]");

        var prologue = new StoryScene(directory,new(),[],[],session,0);
        var opening = prologue.Play(() => 1).ToList();
        Check(prologue.Finished && prologue.Progress.Scene == 1 && prologue.Progress.Recruits.Contains(0)
            && opening.Any(i => i.Code == 0x14),"R_00 prologue");
        var clicked = new StoryScene(directory,new() { Scene = 1 },[26],[],session,0);
        var reply = clicked.Play(() => 1,616).ToList();
        Check(clicked.Finished && clicked.Title == "攻击" && clicked.Progress.Scene == 1
            && reply.Any(i => i.Code == 0x33 && i.Args[0] == 616),"R_00 interactive section returns to the same scene");
        var idle = new StoryScene(directory,new() { Scene = 1 },[],[],session,0);
        Check(!idle.Play(() => 1).Any() && !idle.Finished,"town waits when no section qualifies");

        CheckScriptCommands(directory);
        CheckFirePatches(directory);
        CheckTerrainPatchPictures(directory);
        CheckGatePresentation(directory);
        CheckCombatMemory(directory);
        CheckLateStory(directory,session);
        CheckPalaceChoices(directory,session);
        CheckStoryDuelEndurance(directory);
        CheckFruitOffering(directory,session);
        CheckShortSortie(directory,session);
        CheckBattleResults(directory);
        Console.WriteLine($"Decoded {files} scenario files, {sections} sections, {jumps} jumps ({cross} across sections).");
    }

    private static void CheckStoryDuelEndurance(string directory)
    {
        EexInstruction[] PlayBlock(EexSection section,int index,int wins)
        {
            int first = index+1;
            var body = section.Body[first..section.Body[index].SkipTo];
            for (int branch = 0; branch < body.Length; branch++)
                if (body[branch].SkipTo >= 0) body[branch] = body[branch] with { SkipTo = body[branch].SkipTo-first };
            return EexMachine.Run(new(section.Title,[],body),new(),op =>
                op.Args.All(flag => flag >= 1210 && flag <= 1200+wins) &&
                !op.FlagsOff!.Any(flag => flag >= 1210 && flag <= 1200+wins)).ToArray();
        }

        int[] thresholds = [10,25,40,60,80];
        int blocks = 0;
        foreach (int number in new[] {0,8,12,14,16,18})
        foreach (var section in EexScenario.Load(directory,number).Scenes.SelectMany(scene => scene))
        for (int index = 0; index < section.Body.Length; index++)
        {
            if (section.Body[index] is not { Code: 2, Text: "我方双层血格", SkipTo: >= 0 }) continue;
            blocks++;
            foreach (int wins in new[] {0,9,10,19,20,24,25,29,30,39,40,49,50,59,60,79,80})
            {
                int expected = thresholds.Count(threshold => wins >= threshold);
                var steps = PlayBlock(section,index,wins);
                Check(steps.Where(op => op is { Code: 0x0b, Args: [>= 111 and <= 115,1] })
                    .Select(op => op.Args[0]).Distinct().Count() == expected &&
                    steps.Where(op => op.Code == 0x30).Select(op => op.Args[1]).Distinct().Count() == expected,
                    $"{EexScenario.FileName(number)} {section.Title} endurance at {wins} wins");
            }
        }
        Check(blocks == 26,"legacy player endurance openings");

        var chase = EexScenario.Load(directory,18).Scenes[0].Single(section => section.Title == "宇文成都追命");
        int chaseHealth = Array.FindIndex(chase.Body,op => op.Offset == 0x18fe);
        Check(PlayBlock(chase,chaseHealth,20).Any(op => op is { Code: 0x0b, Args: [116,1] }) &&
            !PlayBlock(chase,chaseHealth,19).Any(op => op is { Code: 0x0b, Args: [116,1] }),
            "R_09 Yuwen Chengdu keeps the separate 20-win health gate");

        var farewell = EexScenario.Load(directory,28).Scenes.SelectMany(scene => scene)
            .Single(section => section.Body.Any(op => op.Offset == 0x4173f));
        int farewellHealth = Array.FindIndex(farewell.Body,op => op.Offset == 0x4173f);
        Check(PlayBlock(farewell,farewellHealth,80).Single() is { Code: 0x0b, Args: [95,1] },
            "R_14 fixed player health opening");
    }

    private static void CheckFirePatches(string directory)
    {
        var ladders = new CampaignSession(directory,109,[new(0,15)]);
        var burningLadders = EexScenario.Load(directory,109).Scenes[1].Single(s => s.Body.Any(o => o.Offset == 0x12510));
        Play(ladders,burningLadders,1);
        (int X,int Y)[] cells = [(7,3),(6,3)];
        var movement = new MovementRange(ladders.Data.Families);
        var mover = new MovementProfile(ladders.Actor(0).Data.Family,false,false,false,false);
        void CheckLadders(CampaignSession battle) =>
            Check(battle.Flags.Contains(11) && cells.All(c => battle.Terrain(c) == 26 &&
                movement.TerrainCost(battle.Map,c,mover) == 255), "S_54 burned ladders block movement");
        CheckLadders(ladders);

        using var files = new TestFiles();
        string path = files.PathFor();
        ladders.Save(path);
        CheckLadders(CampaignSession.FromSave(directory,path));
        for (int i = 0; i < ladders.TerrainChanges.Count; i++)
        {
            var fire = ladders.TerrainChanges[i];
            if (fire.Patch != 0 || !cells.Contains(fire.Cell)) continue;
            ladders.TerrainChanges[i] = fire with { After = 0 };
            ladders.World.SetTerrain(fire.Cell.X,fire.Cell.Y,0);
        }
        ladders.Save(path);
        CheckLadders(CampaignSession.FromSave(directory,path));

        var opening = new CampaignSession(directory,115,[new(0,15)]);
        var fires = EexScenario.Load(directory,115).Scenes[0].SelectMany(s => s.Body)
            .Where(o => o is { Code: 0x58, Args: [0,0,23,..] }).ToArray();
        Play(opening,new("opening fires",[],fires),1);
        Check(fires.Length == 5 && fires.All(o => opening.Terrain((o.Args[3],o.Args[4])) == 26),
            "S_57 opening patches use the same fire terrain as ordinary ignition");

        var repeated = new CampaignSession(directory,73,[new(0,15)]);
        var repeatedFires = EexScenario.Load(directory,73).Scenes[1].SelectMany(s => s.Body)
            .Where(o => o.Offset is 0x5363b or 0x5366f).ToArray();
        Play(repeated,new("repeated fire",[],repeatedFires),1);
        Check(repeatedFires.Length == 2 && repeated.TerrainChanges.Single() == new TerrainChange((35,12),0,26,26),
            "S_36 repeated ignition replaces the fire record and remembers the most recent prior terrain");
        Play(repeated,new("undo repeated fire",[],[new(0,0x21,[35,12,1,0,1])]),1);
        Check(repeated.TerrainChanges.Count == 0 && repeated.Terrain((35,12)) == 26,
            "undo restores the terrain immediately before the last ignition");

        var steps = Play(repeated,new("fire timing",[],[new(0,0x21,[0,0,0,0,0]),new(0,0x21,[1,0,0,0,1])]),1);
        Check(steps.Select(step => (step.Kind,step.Value)).SequenceEqual([
                (SceneOp.ChangeTerrain,0),(SceneOp.TerrainSound,0),(SceneOp.TerrainDelay,1),(SceneOp.ChangeTerrain,0)]),
            "visible ignition holds one tick after its sound and quiet ignition does not wait");
    }

    private static void CheckTerrainPatchPictures(string directory)
    {
        var bridges = new CampaignSession(directory,73,[new(0,15)]);
        var script = EexScenario.Load(directory,73).Scenes.SelectMany(s => s).SelectMany(s => s.Body);
        List<SceneStep> Drawbridge(int offset) =>
            Play(bridges,new("S_36 drawbridge",[],[script.Single(op => op.Offset == offset)]),1);
        (int X,int Y) center = (35,3), north = (35,2);
        bridges.World.Memory.Set(0,0);
        var raised = Drawbridge(0xd55c);
        Check(raised.Select(step => step.Kind).SequenceEqual([
                SceneOp.Focus,SceneOp.ChangeTerrain,SceneOp.TerrainSound,SceneOp.DrawTerrainPatch]) &&
            raised[2].Person == 16,"S_36 drawbridge sounds before redrawing without a pause");
        Check(bridges.TerrainPictures.Count == 9 && bridges.TerrainPictures[north] == new TerrainPicture(67,false,1),
            "S_36 drawbridge paints the nine tiles around the recorded center");

        using var saves = new TestFiles();
        var path = saves.PathFor();
        bridges.Save(path);
        var applied = bridges.TerrainPictures;
        bridges = CampaignSession.FromSave(directory,path);
        Check(bridges.TerrainPictures.SequenceEqual(applied),"active patch redraws after battle reload");
        Drawbridge(0x28131);
        Check(bridges.TerrainPictures.Count == 9 && bridges.TerrainPictures[center] == new TerrainPicture(67,true,4) &&
            !bridges.TerrainChanges.Any(change => change.Cell == center),"drawbridge undo paints the reverse image and frees its record");
        var forwardPicture = bridges.Map.RenderPatch(directory,67);
        var undoPicture = bridges.Map.RenderPatch(directory,67,undo:true);
        Check(undoPicture.Length == forwardPicture.Length && !undoPicture.SequenceEqual(forwardPicture),
            "Nima drawbridge has distinct forward and reverse images");
        bridges.Save(path);
        Check(CampaignSession.FromSave(directory,path).TerrainPictures.Count == 0,"load only replays active terrain patches");

        var fence = new CampaignSession(directory,17,[new(0,15)]);
        var atEdge = EexScenario.Load(directory,17).Scenes.SelectMany(s => s).SelectMany(s => s.Body)
            .Single(op => op.Offset == 0xa1d1);
        Play(fence,new("S_08 map-edge patch",[],[atEdge]),1);
        Check(fence.TerrainPictures.Count == 6 && fence.TerrainPictures[(0,8)] == new TerrainPicture(45,false,1),
            "map-edge patch clips the destination and preserves the original source columns");
    }

    private static void CheckGatePresentation(string directory)
    {
        var battle = new CampaignSession(directory,13,[new(0,15)]);
        var placements = EexScenario.Load(directory,13).Scenes.SelectMany(scene => scene)
            .SelectMany(section => section.Body).Where(op => op.Offset is 0x4b49 or 0x4b6b).ToArray();
        void CheckGate(EexInstruction placement,bool undo,bool playsSound)
        {
            var args = (int[])placement.Args.Clone();
            args[1] = undo ? 1 : 0;
            var cell = (args[3],args[4]);
            var steps = Play(battle,new("S_06 gate presentation",[],[placement with { Args = args }]),1);
            var order = steps.Where(step => step.Kind != SceneOp.Focus)
                .Select(step => (step.Kind,step.Kind == SceneOp.TerrainSound ? step.Person : step.Value));
            Check(order.SequenceEqual(playsSound
                ? [(SceneOp.ChangeTerrain,0),(SceneOp.TerrainSound,18),(SceneOp.SoundDelay,15),(SceneOp.DrawTerrainPatch,0)]
                : [(SceneOp.ChangeTerrain,0),(SceneOp.DrawTerrainPatch,0),(SceneOp.SoundDelay,25)]),
                "gate draws after the audible wait or before the silent wait");
            Check(battle.TerrainPictures[cell] == new TerrainPicture((byte)args[0],undo,4),
                "gate redraw uses the correct patch and direction");
        }

        CheckGate(placements[0],undo:false,playsSound:true);
        CheckGate(placements[1],undo:false,playsSound:false);
        CheckGate(placements[0],undo:true,playsSound:true);
        CheckGate(placements[1],undo:true,playsSound:false);

        var finalBattle = new CampaignSession(directory,109,[new(0,15)]);
        var finalScript = EexScenario.Load(directory,109).Scenes.SelectMany(scene => scene)
            .SelectMany(section => section.Body);
        var finalGate = finalScript.Where(op => op.Offset is 0x12988 or 0x129a2 or 0x129c4).ToArray();
        var steps = Play(finalBattle,new("S_54 hides the closing patch",[],finalGate),1);
        Check(steps.Count(step => step.Kind == SceneOp.SoundDelay) == 2 &&
            steps.All(step => step.Kind != SceneOp.DrawTerrainPatch) &&
            finalBattle.Terrain((5,9)) == 17 && finalBattle.Terrain((5,10)) == 17,
            "S_54 closes the logical gates and keeps the holds with the pictures suppressed");
    }

    private static void CheckFruitOffering(string directory,CampaignSession session)
    {
        foreach (var (stock,offer,confirm,retreats) in new[]
        {
            (9,true,false,0),(9,true,true,0),(0,false,false,0),(10,true,true,0),(10,true,true,1)
        })
        {
            var story = new StoryScene(directory,new(),[],[],session,80);
            for (int id = 98; id <= 103; id++) story.Items[id] = id == 98 ? stock : 12;
            story.World.SetField(1,15,retreats);
            int answer = 0, choices = 0, warnings = 0;
            foreach (var op in story.Play(() => answer))
            {
                if (op.Code != 0x12) continue;
                if (op.Text != "提供仙果\n无能为力") { answer = 1; continue; }
                answer = story.ChooseOption(op,() => Task.FromResult(++choices == 1 && offer ? 1 : 2),message =>
                {
                    warnings++;
                    Check(message.Contains($"精强果×{stock}") && Enumerable.Range(99,5).All(id =>
                        message.Contains($"{session.ItemName(id)}×10")) && story.Items[98] == stock && !story.Flags.Contains(884),
                        "the shortage notice lists the actual quantities before spending fruit or setting the reward flag");
                    return Task.FromResult(confirm);
                }).GetAwaiter().GetResult();
            }
            bool delivered = offer && confirm;
            Check(story.Finished && choices == (offer && !confirm ? 2 : 1) && warnings == (offer && stock < 10 ? 1 : 0) &&
                story.Items.GetValueOrDefault(98) == (delivered ? Math.Max(0,stock-10) : stock) &&
                Enumerable.Range(99,5).All(id => story.Items[id] == (delivered ? 2 : 12)) &&
                story.Flags.Contains(884) == (delivered && stock >= 10 && retreats == 0),
                "R_40 honors the final choice, fruit threshold and retreat history");
        }
    }

    private static void CheckShortSortie(string directory,CampaignSession session)
    {
        var town = new StoryScene(directory,new() { Scene = 2 },[21],[],session,30);
        _ = town.Play(() => 1,23).ToArray();
        Check((byte)town.World.Memory.Read(0x4b09ec) == 15,"R_15 asks for up to fifteen officers");
        int[] available = [0,1,2,3,4,5,8,15];
        for (int id = 0; id < 32; id++) town.World.SetField(id,16,available.Contains(id) ? 0 : 255);
        var plan = town.World.SortiePlan();
        Check(plan.Maximum == 8 && plan.Forced.SequenceEqual([0,8,1,15]) && plan.Optional.Length == 4,
            "R_15 caps its roster at the eight eligible candidates");
        Check(plan.Select([]) == null && plan.Select([plan.Optional[0]])!.Length == 5 &&
            plan.Select(plan.Optional)!.Length == 8,"four cannot confirm, five and eight can");
        foreach (int id in plan.Optional) town.World.SetField(id,16,255);
        var forced = town.World.SortiePlan();
        Check(forced.Maximum == 4 && forced.Select([])!.SequenceEqual(plan.Forced),"forced-only sortie is valid");
    }

    private static void CheckPalaceChoices(string directory,CampaignSession session)
    {
        foreach (var (menu,confirm) in new[] { (1,2),(1,1),(2,0) })
        {
            var campaign = new CampaignSession(directory);
            campaign.ApplyStep(new(SceneOp.Victory));
            campaign.Story.ScriptNumber = 12;
            campaign.Story.Scene = 3;
            var palace = campaign.BeginStory(directory);
            int answer = 0, prompts = 0;
            foreach (var op in palace.Play(() => answer,595))
                if (op.Code == 0x12)
                {
                    answer = prompts++ == 0 ? menu : confirm;
                    Check(answer != 0,"searching the palace bypasses the inn confirmation");
                }
            Check(prompts == (menu == 1 ? 2 : 1) && palace.World.Memory.MenuSelection == menu,
                "R_06 remembers the palace menu after the inn confirmation");
            Check(palace.Finished && palace.Progress.Scene == (confirm == 1 ? 4 : 3) &&
                palace.Flags.Contains(190) == (menu == 2) && palace.Flags.Contains(10) == (menu == 2),
                "only the search choice starts the palace duel");
            if (confirm == 2)
            {
                campaign.FinishStory(palace);
                using var files = new TestFiles();
                string path = files.PathFor();
                Check(!campaign.CanSaveAt(SavePoint.Town) && campaign.BeginStory(directory).WaitsForInput,
                    "the R_06 palace returns to town with script saving disabled");
                campaign.SetScriptSaving(1); // Isolate serialization from the palace's save prohibition.
                campaign.Save(path,SavePoint.Town);
                var restored = CampaignSession.FromSave(directory,path).BeginStory(directory);
                Check(restored.WaitsForInput && restored.World.Memory.MenuSelection == 1 &&
                    !restored.Flags.Contains(190),"the R_06 town checkpoint preserves the menu and branch");
            }
        }
        foreach (int confirm in new[] { 1,2 })
        {
            var gate = new StoryScene(directory,new() { Scene = 1 },[974],[],session,108);
            int answer = 0;
            foreach (var op in gate.Play(() => answer,983))
                if (op.Code == 0x12) answer = answer == 0 ? 2 : confirm;
            Check(gate.Finished && gate.World.Memory.MenuSelection == 2 &&
                (confirm == 1 ? gate.Progress.NextFile == 116 : gate.Progress.NextFile == null && gate.Progress.Scene == 1),
                "R_54 support confirmation either transfers or ends the section at the gate");
        }
    }

    private static void CheckBattleResults(string directory)
    {
        var beacon = new CampaignSession(directory,57,[new(0,30)]);
        var beaconSections = EexScenario.Load(directory,57).Scenes[1];
        var light = beaconSections.Single(s => s.Title == "枪兵逃到指定区域");
        var extinguish = beaconSections.Single(s => s.Title == "我军灭南烽烟");
        var defeat = beaconSections.Single(s => s.Title == "战斗失败");
        Play(beacon,light,1);
        Check(beacon.World.Memory.Variable(6) == 1 && beacon.Flags.Contains(17) &&
            !defeat.Conditions.All(beacon.Checkpoint().Matches),"S_28 lighting the beacon is not defeat");
        foreach (var enemy in beacon.Actors.Where(u => u.Data.Side >= 2)) enemy.Presence = UnitPresence.Hidden;
        beacon.Actor(0).Position = (37,29);
        Check(extinguish.Conditions.All(beacon.Checkpoint().Matches),"S_28 the firefighting event can still run");
        Play(beacon,extinguish,1);
        Check(beacon.World.Memory.Variable(6) == 0 && !beacon.Flags.Contains(1),"extinguishing clears the script integer");

        var archers = new CampaignSession(directory,37,[new(0,30)]);
        archers.World.Memory.Set(5,4);
        var victory = EexScenario.Load(directory,37).Scenes[1].Single(s => s.Title == "战斗胜利");
        Check(!victory.Conditions.All(archers.Checkpoint().Matches) && archers.World.Memory.Variable(5) == 4,
            "S_18 skill scratch does not activate the victory section that grants 618");
        foreach (var enemy in archers.Actors.Where(u => u.Data.Side >= 2)) enemy.Presence = UnitPresence.Hidden;
        Check(victory.Conditions.All(archers.Checkpoint().Matches),"a real clear latches the ordinary S_18 victory");
        archers.Actors.First(u => u.Data.Side == 2).Presence = UnitPresence.OnMap;
        Check(victory.Conditions.All(archers.Checkpoint().Matches) && archers.World.Memory.Variable(5) == 4,
            "ordinary victory stays latched independently of EV[5]");

        var relief = new CampaignSession(directory,33,[new(0,30)]);
        var sections = EexScenario.Load(directory,33).Scenes[1];
        var perfect = sections.Single(s => s.Title == "战斗胜利（完胜）");
        var repel = sections.Single(s => s.Title == "战斗胜利（退四路）");
        relief.Flags.UnionWith([10,11]);
        foreach (var enemy in relief.Actors.Where(u => u.Data.Side >= 2)) enemy.Presence = UnitPresence.Hidden;
        Check(!perfect.Conditions.All(relief.Checkpoint().Matches),"S_16 an earlier clear still needs the relief flag");
        Check(relief.World.Memory.Variable(5) == 0,"meeting the victory condition leaves the script integer alone");
        var reinforcements = sections.Single(s => s.Title == "唐璧来援2");
        Check(reinforcements.Conditions.All(relief.Checkpoint().Matches),"clearing a wave brings Tang Bi onto the field");
        Play(relief,reinforcements,1);
        Check(relief.Actor(80).Active && relief.Flags.Contains(13),"Tang Bi arrives before the victory check");
        // Old version 14 saves may contain either script data or the former latch at these indices.
        relief.World.Memory.Set(5,1);
        relief.World.Memory.Set(6,1);
        using var files = new TestFiles();
        string path = files.PathFor();
        relief.Save(path);
        var loaded = CampaignSession.FromSave(directory,path);
        Check(!loaded.ScriptDefeat(0) && loaded.World.Memory.Variable(5) == 1 && loaded.World.Memory.Variable(6) == 1,
            "loading retains both script integers and recomputes victory and defeat");
        foreach (var battle in new[] { relief,loaded })
        {
            Check(!perfect.Conditions.All(battle.Checkpoint().Matches) &&
                !repel.Conditions.All(battle.Checkpoint().Matches) && !battle.Flags.Contains(616),
                "S_16 cannot end when Tang Bi arrives, including after loading the same position");
            foreach (var enemy in battle.Actors.Where(u => u.Data.Side >= 2))
                enemy.Presence = UnitPresence.Retired;
            Check(battle.PendingEvent()?.Title == perfect.Title,"clearing the last wave selects perfect victory");
            Play(battle,perfect,1);
            Check(battle.Outcome == BattleOutcome.Victory && battle.Flags.Contains(616),"perfect victory commits the reward and flag");
        }
        Check(relief.Gold == loaded.Gold && relief.Rewards.OrderBy(p => p.Key).SequenceEqual(loaded.Rewards.OrderBy(p => p.Key)),
            "the uninterrupted and restored victories pay identical spoils");
        var routed = CampaignSession.FromSave(directory,path);
        foreach (int commander in new[] {32,42,44,80}) routed.Actor(commander).Presence = UnitPresence.Retired;
        routed.Flags.UnionWith([31,32,33,34]);
        Check(routed.Actors.Any(u => u.Data.Side >= 2 && u.Active) && routed.PendingEvent()?.Title == repel.Title,
            "four repelled armies can win with troops still on the field");
        Play(routed,repel,1);
        Check(routed.Outcome == BattleOutcome.Victory && routed.Flags.Contains(616),"repelling the four armies still finishes the battle");
    }

    private static void CheckLateStory(string directory,CampaignSession battle)
    {
        var sortie = new StoryScene(directory,new() { Scene = 1 },[827,828,829,876,866],[],battle,80);
        sortie.World.SetField(0xc02,27,1);
        _ = sortie.Play(() => 1,sortie:true).ToArray();
        Check(sortie.Progress.NextFile == 81 && sortie.World.ReadSortie().SequenceEqual(
            [0,13,23,11,2,9,24,8,1,15,12,29,26,7,5,14,17]),"R_40 finishes writing the extended forced sortie");

        var support = new StoryScene(directory,new() { Scene = 1 },[],[],battle,110);
        support.World.Gold = 800;
        _ = support.Play(() => 1,20).ToArray();
        Check(support.Flags.Contains(1294) && support.World.Memory.Variable(3908) == 800,"R_55 opens the support ledger");
        var confirm = new StoryScene(directory,support.Progress,support.Flags,support.Variables,battle,110);
        confirm.World.Gold = 800;
        confirm.World.Memory.Set(3909,120);
        _ = confirm.Play(() => 1,662).ToArray();
        Check(confirm.Finished && confirm.Title == "确定支援" && confirm.Gold == 680 && !confirm.Flags.Contains(1294),
            "R_55 confirms the commission through the gold pointer from the previous section");
    }

    private static void CheckCombatMemory(string directory)
    {
        var cavalry = new CampaignSession(directory,41,[new(0,15)],BattleScenario.LoadCampaign(directory,41));
        var rider = cavalry.Actors.Single(a => a.Data.Slot == 67);
        cavalry.World.SetField(rider.Data.PersonId,41,1);
        Play(cavalry,cavalry.Events.Introduction,1);
        Check(rider.Buff(5) == 6 && rider.Status == 0 && cavalry.World.Memory.Read(0x4b2c50+67*36+29) == 6 &&
            cavalry.Flags.Contains(520),"S_20 applies the four-byte cavalry boost and finishes its opening");

        var battle = new CampaignSession(directory,59,[new(0,15)],BattleScenario.LoadCampaign(directory,59));
        var memory = battle.World.Memory;
        memory.Write(ScriptWorld.AttackSlots,0x56341221);
        Play(battle,battle.Events.Introduction,1);
        Check(memory.Read(ScriptWorld.AttackSlots) == 0x563412ff && battle.Flags.Contains(529),
            "S_29 resets the attack slot without changing adjacent bytes and finishes its opening");

        var wind = EexScenario.Load(directory,91).Scenes[1].Single(s => s.Title == "妖风1");
        var field = new CampaignSession(directory,91,[new(0,15)],BattleScenario.LoadCampaign(directory,91));
        var ally = field.Actors.First(a => a.Data.Side == 1);
        ally.Presence = UnitPresence.OnMap;
        ally.Position = (10,25);
        field.Actor(0).Position = (0,0);
        Check(!Play(field,wind,1).Any(s => s.Kind == SceneOp.StageDamage) && field.Flags.Contains(40),
            "S_45 an ally alone in the wind area cannot trap the event in its random-slot retry");
        field.Actor(0).Presence = UnitPresence.OnMap;
        field.Actor(0).Position = ally.Position;
        Check(Play(field,wind,1).Any(s => s.Kind == SceneOp.StageDamage && s.Person == 0),
            "S_45 still draws and hits a player unit in the wind area");

        int lastX = battle.Map.Columns-1, lastY = battle.Map.Rows-1;
        int lastTile = (int)memory.Read(0x4aeb44)+1600+lastY*battle.Map.Columns+lastX;
        Check(memory.Read(lastTile) == battle.Map.TerrainAt(lastX,lastY),"read final terrain byte through a dword");
        memory.Write(lastTile,0x03020105);
        Check(battle.Map.TerrainAt(lastX,lastY) == 5 && memory.Read(lastTile) == 0x03020105,
            "unaligned terrain write at the last map cell");
    }

    private static void CheckOfficerSkills(CampaignSession session)
    {
        var world = session.World;
        var records = new OfficerRecords(session.Data,new(Path.Combine(session.Data.Directory,"wagan.wa")));
        var hero = world.OfficerSkill(0,records);
        Check(hero.Name.Contains("苍龙过阵枪") && hero.Text == records.Text(453),"fixed skill in the opening officer report");
        Check(world.OfficerSkill(1,records) == ("无","") && world.Memory.Read(0x55ac04) == 0x4000,
            "direct skill holder starts unassigned");
        var town = world.Fork([]);
        town.Tables.FillUnassignedSkillHolders();
        town.Memory.Write(0x55ac04,1);
        town.Memory.Set(3980,1);
        Check(town.OfficerSkill(1,records).Name.Contains("三板斧") && town.OfficerSkill(1,records).Text == records.Text(450) &&
            world.OfficerSkill(1,records) == ("无",""),"direct skill takes priority in the current town world");
        town.SetField(25,17,41);
        Check(town.OfficerSkill(25,records).Text == records.Text(486),"class unlocks 飞将军");
        town.SetField(25,17,40);
        Check(town.OfficerSkill(25,records) == ("无",""),"class change removes 飞将军");
        town.Memory.Set(3223,0x103);
        Check(town.OfficerSkill(24,records).Text == records.Text(465),"low byte of EV[3223] unlocks 贯石");
        town.Memory.Set(3223,0x102);
        Check(town.OfficerSkill(24,records) == ("无",""),"locked 贯石 has no description");
        town.Memory.Set(3980,210);
        var soldier = town.OfficerSkill(210,records);
        Check(soldier.Name.Contains("舍命") && soldier.Text == "","generic officer can display the caption only");
    }

    private static void CheckScriptCommands(string directory)
    {
        var battle = new CampaignSession(directory);
        Play(battle,battle.Events.Introduction,0);
        var world = battle.World;
        var hero = battle.Actor(0);
        EexInstruction Op(int code,params int[] args) => new(0,code,args);
        List<SceneStep> Execute(params EexInstruction[] ops) => Play(battle,new EexSection("script checks",[],ops),1);
        var inactive = Execute(Op(0x68,0,1023,5),Op(0x60,1,0,0),Op(0x62,1),Op(0x5f),Op(0x0b,123,1));
        Check(inactive.Count == 1 && battle.Flags.Contains(123),"an absent duelist leaves later event flags executable");
        var formation = battle.Events.Deployment!.Select()!;
        var layout = formation.Layout.Body.Select(op =>
        {
            if (op.Code != 0x45) return op;
            var args = (int[])op.Args.Clone();
            args[5] = 133;
            return op with { Args = args };
        }).ToArray();
        var duel = new CampaignSession(directory,1,[],battle.Events,formation:formation with { Layout = formation.Layout with { Body = layout } });
        int commanderExperience = 2*CombatEngine.DuelExperience(duel.Actor(133).Level-duel.Actor(0).Level);
        var result = Play(duel,duel.Events.Introduction,0).Single(s => s.Kind == SceneOp.DuelClose);
        Check(result.Person == 0 && result.Value == commanderExperience,"duelling the designated commander doubles the winner's experience");

        var intellect = EexScenario.Load(directory,0).Scenes.SelectMany(s => s).SelectMany(s => s.Body)
            .First(i => i.Code == 0x38 && i.Args.SequenceEqual([0,12,1,2]));
        var storyWorld = world.Fork([]);
        storyWorld.ChangeAttribute(intellect.Args,false);
        Check(storyWorld.Field(0,11) == 120,"R_00 intellect reward reads adjacent ability bytes");
        for (int f = 9; f <= 12; f++) world.SetField(0,f,f == 9 ? 40 : 0);
        Execute(Op(0x38,0,10,1,2));
        Check(world.Field(0,9) == 42,"ability reward with zero adjacent bytes");
        world.SetField(0,12,255);
        Execute(Op(0x38,0,10,1,2));
        Check(world.Field(0,9) == 44 && world.Field(0,12) == 255,"signed ability sum writes only its low byte");

        Execute(Op(0x5b,1,2,2,3,0));
        Check(battle.RepeatGoalFlash && battle.ExitCells.Count == 4,"repeatable goal rectangle");
        int edge = battle.Map.Columns-1;
        Execute(Op(0x5b,edge,5,65535,6,1));
        Check(!battle.RepeatGoalFlash && battle.ExitCells.SetEquals([(edge,5),(edge,6)]),"latest goal replaces and clips the previous rectangle");

        var movement = Execute(Op(0x32,1,65535,hero.Data.Slot,6,13,1),Op(0x32,1,65535,15,7,13,0));
        Check(movement.Count == 1 && hero.Position == (6,13) && hero.Facing == 1,$"move only an occupied player slot ({movement.Count}, {hero.Position}, {hero.Facing}, {hero.Presence})");
        var anchor = battle.Actor(35);
        Execute(Op(0x6d,0,0,0,35,41,0,3,0));
        Check(hero.Position == (anchor.Position.X-1,anchor.Position.Y) && hero.Facing == 3,"relative move to the west");
        var stay = hero.Position;
        Execute(Op(0x55,1,65535,hero.Data.Slot,1,1,0));
        Check(hero.Position == stay,"re-entry requires a retired unit");
        Execute(Op(0x1b,0,0),Op(0x31,1,65535,stay.X,stay.Y,stay.X,stay.Y,0));
        Check(!battle.HasRetreatLine(hero) && hero.Presence == UnitPresence.Retired,"area withdrawal and retreat line flag");
        Execute(Op(0x6d,1,65535,hero.Data.Slot,35,41,0,65535,1));
        Check(hero.Active && hero.HP == hero.MaxHP && hero.Position == stay && hero.Facing == 2,"relative slot re-entry");

        var saved = battle.ScriptRandomState;
        int expected = CombatEngine.ScriptRoll(ref saved,73);
        world.Memory.Set(4088,73);
        Execute(Op(0x71,0));
        Check(world.Memory.Variable(4088) == expected && battle.ScriptRandomState == saved,"battle script random stream");
        world.SetField(1,1,12);
        Execute(Op(0x20,128));
        Check(world.Portrait(1) == 19,"battle portrait selector");
        var copies = EexScenario.Load(directory,25).Scenes[1][54].Body.Where(i => i.Code == 0x6c).ToArray();
        world.SetField(15,2,2345);
        world.SetField(15,16,0);
        world.SetField(1022,16,255);
        Execute(copies[0]);
        Check(world.Field(1022,2) == 2345 && world.Field(1022,16) == 255,"S_12 copy excludes party membership");
        world.SetField(1022,2,1234);
        Execute(copies[1]);
        Check(world.Field(15,2) == 1234 && world.Field(15,16) == 0,"S_12 copy back");

        int cellX = 2, cellY = 3;
        byte old = battle.Terrain((cellX,cellY));
        world.Memory.Set(0,0);
        Execute(Op(0x58,14,0,17,cellX,cellY,0,1),Op(0x21,cellX,cellY,0,0,1));
        Check(battle.Terrain((cellX,cellY)) == 26 && battle.TerrainChanges.Count == 2,"stacked terrain changes");
        using var files = new TestFiles();
        string save = files.PathFor();
        battle.Save(save);
        battle = CampaignSession.FromSave(directory,save);
        Check(!battle.RepeatGoalFlash && battle.ExitCells.SetEquals([(edge,5),(edge,6)]),"saved latest goal rectangle");
        Execute(Op(0x21,cellX,cellY,1,0,1));
        Check(battle.Terrain((cellX,cellY)) == 17,"saved fire restores gate terrain");
        Execute(Op(0x58,14,1,10,cellX,cellY,1,1));
        Check(battle.Terrain((cellX,cellY)) == old && battle.TerrainChanges.Count == 0,"gate undo restores original tile");
        Execute(Op(0x58,14,1,10,cellX,cellY,1,0));
        Check(battle.Terrain((cellX,cellY)) == 10,"terrain override without a matching patch");
        Check(battle.Map.RenderPatch(directory,14).Length == 144*144*3,"Nima gate patch");
        Check(new StoryGraphics(directory).Portrait(0).Length == 64*80*3,"Nao story portrait");

        var movieEnding = new StoryScene(directory,new() { Scene = 15 },[161],[],battle,16);
        var ending = movieEnding.Play(() => 1).ToArray();
        Check(movieEnding.Progress.Ended && ending.Where(i => i.Code == 0x22).Select(i => i.Args[0]).SequenceEqual([9,2]) &&
            ending.Last().Code == 0x0f,"R_08 presents both videos before recording the ending");
        foreach (int id in new[]{4,6,7})
            Check(new StoryGraphics(directory).Screen(id).Length == 640*400*3,"GHAI script screen and palette");

        var unit = battle.Actor(0);
        Execute(Op(0x78,899,1,0,33));
        Check(unit.Presence == UnitPresence.Retired && battle.World.Memory.Variable(10) == 1,"field 33 write retires on-map unit");
        var hidden = battle.Actors.First(u => u.Presence == UnitPresence.Hidden);
        Execute(Op(0x38,hidden.Data.PersonId,7,0,0));
        Check(hidden.Presence == UnitPresence.Hidden && hidden.HP == 0,"hidden unit keeps its deployment state");

        var block = new EexSection("pending end",[],[Op(0x0d),new(0,2,[],SkipTo:4),Op(0x09,1),Op(0),Op(0x09,2),Op(0)]);
        Check(EexMachine.Run(block,battle.World.Memory,_ => true).Where(op => op.Code == 9)
            .Select(op => op.Args[0]).SequenceEqual([1,2]),"scene advance waits for the requesting block to end");

        var guards = new EexSection("guards",[Op(5),Op(0x77)],[]);
        int checkedConditions = 0;
        var chosen = EexMachine.Select([guards],op => { checkedConditions++; return op.Code != 5; });
        Check(chosen == null && checkedConditions == 2,"failed header still visits later commands");
        Console.WriteLine("Passed movement, re-entry, terrain undo across saves, S_12 person copies and the R_08 movie ending.");
    }
}
