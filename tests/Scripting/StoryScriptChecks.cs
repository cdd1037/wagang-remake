using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class StoryScriptChecks
{
    internal static void Run(string directory,CampaignSession session)
    {
        CheckLateStory(directory,session);
        CheckPalaceChoices(directory,session);
        CheckZhangQian(directory);
        CheckStoryDuelEndurance(directory);
        CheckFruitOffering(directory,session);
        CheckShortSortie(directory,session);
    }

    private static void CheckZhangQian(string directory)
    {
        // After each injury the script re-enters the disappearance section at EV[9]=0.
        // The first round has eight appearances, the next two have seven each.
        const int appearances = 8+7+7;
        const int maxSections = 1+appearances+3; // Intro, appearances and up to three injuries.
        foreach (var (hit,reward) in new[] { (1,99),(8,99),(9,91),(15,91),(16,-1),(22,-1),(0,-1) })
        {
            var campaign = new CampaignSession(directory);
            campaign.ApplyStep(new(SceneOp.Victory));
            campaign.Story.ScriptNumber = 32;
            campaign.Story.Scene = 1;
            campaign.Flags.Clear();
            campaign.Flags.Add(20);
            var scene = campaign.BeginStory(directory);
            int shown = 0;
            int fruit = scene.Items.GetValueOrDefault(99), wine = scene.Items.GetValueOrDefault(91);
            bool reachedDongPing = false;
            for (int step = 0; step < maxSections; step++)
            {
                Check(!scene.WaitsForInput,"R_16 timed encounter runs without a town menu");
                foreach (var op in scene.Play(() => 1))
                {
                    if (op.Code == 0x09 && scene.TimedActorDelay)
                    {
                        if (op.Args[0] == 3)
                        {
                            scene.ClickDuringDelay(156);
                            Check(scene.PendingClick == -1,"R_16 ignores clicks between appearances");
                            continue;
                        }
                        Check(op.Args[0] == 4 && scene.Flags.Count(f => f is >= 31 and <= 38) == 1,
                            "R_16 allows four tenths at the chosen position");
                        scene.ClickDuringDelay(0);
                        Check(scene.PendingClick == -1,"R_16 ignores a click on Guan Yi");
                        if (++shown == hit) scene.ClickDuringDelay(156);
                    }
                    if (op.Code == 0x17 && op.Text == "瓦岗山  地穴深处")
                    {
                        reachedDongPing = true;
                        break;
                    }
                }
                if (reachedDongPing) break;
                campaign.FinishStory(scene);
                if (campaign.Story.Ended) break;
                scene = campaign.BeginStory(directory,scene.PendingClick);
            }
            Check(shown == (hit == 0 ? appearances : hit) && campaign.Story.Ended == (hit == 0) &&
                reachedDongPing == (hit != 0),$"R_16 encounter outcome for hit {hit}");
            Check(scene.Items.GetValueOrDefault(99) == fruit+(reward == 99 ? 1 : 0) &&
                scene.Items.GetValueOrDefault(91) == wine+(reward == 91 ? 1 : 0),"R_16 round-specific reward");
            if (reachedDongPing)
                Check(scene.Flags.Contains(25) && !scene.Flags.Any(f => f is >= 31 and <= 38) &&
                    scene.PendingClick == -1,"R_16 hit clears the position and consumes the click");
        }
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
                campaign.World.SavingPermission = 1; // Isolate serialization from the palace's save prohibition.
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
}
