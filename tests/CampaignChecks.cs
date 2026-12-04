using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class CampaignChecks
{
    internal static async Task Run(string directory, BattleSession field, BattleSession clearedBattle)
    {
        async Task<BattleSession> EnterBattle(BattleSession battle) =>
            await battle.EnterBattle(directory,_ => throw new InvalidOperationException("Unexpected second sortie selection.")) ??
                throw new InvalidOperationException("Expected a campaign battle.");

        field.AdvancePhase();
        string savePath = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
        string copyPath = savePath+".copy";
        try
        {
            field.Save(savePath);
            var resumed = BattleSession.FromSave(directory,savePath);
            resumed.Save(copyPath);
            Check(File.ReadAllBytes(savePath).SequenceEqual(File.ReadAllBytes(copyPath)),"saved state did not round-trip");
            Check(resumed.Turn == field.Turn && resumed.Actor(59).Destination == (19,0) &&
                resumed.Flags.Contains(30) && resumed.Flags.Contains(6),"restored checkpoint");
            for (int i = 0; i < 3; i++)
            {
                field.AdvancePhase();
                resumed.AdvancePhase();
                var effects = field.StartPhaseEffects().Select(c => (c.Actor.Data.PersonId,c.Effect,c.Value)).ToArray();
                Check(resumed.StartPhaseEffects().Select(c => (c.Actor.Data.PersonId,c.Effect,c.Value)).SequenceEqual(effects),
                    "checkpoint phase effects diverged");
            }
            field.Save(savePath);
            resumed.Save(copyPath);
            Check(File.ReadAllBytes(savePath).SequenceEqual(File.ReadAllBytes(copyPath)),"checkpoint RNG diverged");
            byte[] damaged = File.ReadAllBytes(copyPath);
            damaged[^1] ^= 32;
            File.WriteAllBytes(copyPath,damaged);
            try { BattleSession.FromSave(directory,copyPath); throw new Exception("damaged save accepted"); }
            catch (InvalidDataException) { }
            clearedBattle.Save(savePath);
            var cleared = BattleSession.FromSave(directory,savePath);
            Check(cleared.Outcome == BattleOutcome.Victory && cleared.PendingEvent() == null &&
                cleared.VictoryText == clearedBattle.VictoryText && cleared.Phase == clearedBattle.Phase,"victory resume");
            cleared.Save(copyPath);
            Check(File.ReadAllBytes(savePath).SequenceEqual(File.ReadAllBytes(copyPath)),"repeated victory rewards");
            var artwork = new StoryGraphics(directory);
            var backgrounds = new HashSet<int>();
            var figures = new HashSet<int>();
            var engine = new NativeResources(Path.Combine(directory,"wagan.wa"));
            var officerRecords = new OfficerRecords(directory,engine);
            foreach (int first in new[] {1,2})
            foreach (int last in new[] {1,2})
            {
                var storyGame = BattleSession.FromSave(directory,savePath);
                int decisions = 0;
                for (int index = 0; index < 5; index++)
                {
                    var scene = storyGame.BeginStory(directory);
                    int answer = 0;
                    bool metChai = false;
                    foreach (var op in scene.Play(() => answer))
                    {
                        if (op.Code == 0x27)
                        {
                            int kind = op.Args[0], img = op.Args[1+kind];
                            int entry = img + (kind == 0 ? 0 : kind == 1 ? 114 : 40);
                            if (backgrounds.Add(entry))
                            {
                                Check(artwork.Background(entry).Length == 640*400*3,"story backdrop");
                                if (kind == 2 && img == 70)
                                    Check(artwork.Grid(img).Route(46,94,46,50) is { Count: > 0 },"valley route");
                            }
                        }
                        if (op.Code == 0x30 && figures.Add(op.Args[0]))
                        {
                            int sprite = engine.WordAt(0x565000+op.Args[0]*2);
                            Check(artwork.Figure(sprite,false).Length >= 61440 && artwork.Figure(sprite,true).Length >= 61440,
                                "native story figure");
                        }
                        if (op.Code == 0x12) { answer = index == 0 ? first : last; decisions++; }
                        if (op.Code == 0x14 && op.Text.Contains("&柴绍")) metChai = true;
                    }
                    if (index == 0) Check(metChai,"first encounter with Chai Shao");
                    storyGame.FinishStory(scene);
                    storyGame.FinishStory(scene);
                    storyGame.Save(copyPath);
                    storyGame = BattleSession.FromSave(directory,copyPath);
                    Check(storyGame.Aftermath.Scene == index+1,"story scene checkpoint");
                }
                Check(decisions == 2 && storyGame.Aftermath.NextFile == 3 && !storyGame.CanContinueStory && storyGame.Aftermath.Recruits.SetEquals([11,21]),
                    "after-battle decisions and recruits");
                Check(storyGame.Aftermath.Alignment == 50+(first == 1 ? 1 : -1)+(last == 1 ? -2 : 3),
                    "route choice resources");
                if (first == 1 && last == 1)
                {
                    Check(storyGame.CanEnterBattle,"pending second sortie");
                    var secondBattle = await EnterBattle(storyGame);
                    var players = secondBattle.Actors.Where(a => a.Data.PlayerControlled).ToArray();
                    Check(players.Select(a => a.Data.PersonId).SequenceEqual(new[] {0,11,21}) &&
                        players.All(a => a.Presence == UnitPresence.Hidden && !a.Active) && secondBattle.Actor(0).Level == storyGame.Actor(0).Level &&
                        secondBattle.Gold == storyGame.Gold && secondBattle.Aftermath.Alignment == storyGame.Aftermath.Alignment &&
                        secondBattle.World.Field(0,19) == storyGame.World.Field(0,19),"second sortie campaign state");
                    foreach (int id in new[] {0,11,21})
                        for (int fieldId = 17; fieldId <= 26; fieldId++)
                            Check(secondBattle.World.Field(id,fieldId) == storyGame.World.Field(id,fieldId),
                                $"cross-battle class, level and equipment of {id} (field {fieldId})");
                    Play(secondBattle,secondBattle.Events.Introduction,1);
                    Check(secondBattle.Goal.Contains("家眷") && !secondBattle.ScriptDefeat(0) && secondBattle.Actor(49).Active,
                        "second battle escort opening");
                    secondBattle.Save(copyPath);
                    var checkpoint = File.ReadAllBytes(copyPath);
                    secondBattle = BattleSession.FromSave(directory,copyPath);
                    secondBattle.Save(copyPath);
                    Check(checkpoint.SequenceEqual(File.ReadAllBytes(copyPath)) && secondBattle.BattleNumber == 3,
                        "second battle checkpoint");
                    // Let the escort move from its original deployment and trigger the ambush through the phase loop.
                    while (!secondBattle.Stopped && !secondBattle.Flags.Contains(41) && secondBattle.Turn < 8)
                    {
                        secondBattle.AdvancePhase();
                        foreach (var e in secondBattle.CheckEvents()) Play(secondBattle,e,1);
                        foreach (var effect in secondBattle.StartPhaseEffects()) { }
                        if (secondBattle.Phase == OpeningPhase.Player) continue;
                        foreach (var actor in secondBattle.AutomaticOrder())
                        {
                            var (_,target) = secondBattle.PlanAndMove(actor);
                            if (target != null)
                            {
                                if (secondBattle.PlannedStrategy != null)
                                {
                                    if (secondBattle.ExecutePlannedStrategy(actor,target) is {} cast) secondBattle.FinishCast(cast);
                                }
                                else if (secondBattle.CanAiSiege(actor,target)) secondBattle.Siege(actor,target);
                                else secondBattle.Strike(actor,target);
                            }
                            if (actor.Acted)
                                foreach (var e in secondBattle.CheckEvents()) Play(secondBattle,e,1);
                        }
                    }
                    Check(secondBattle.Flags.Contains(41) && new[] {0,11,21}.All(p => secondBattle.Actor(p).Active),
                        "second battle protagonist arrival");
                    foreach (var foe in secondBattle.Actors.Where(a => a.Data.Side >= 2)) foe.Presence = UnitPresence.Retired;
                    foreach (var e in secondBattle.CheckEvents()) Play(secondBattle,e,1);
                    Check(secondBattle.Outcome == BattleOutcome.Victory && secondBattle.CanContinueStory,"second victory handoff");
                    var nextStory = secondBattle.BeginStory(directory);
                    Check(nextStory.World.OfficerSkill(13,officerRecords) == ("无",""),"Wang has no skill before the R_02 grant");
                    foreach (var op in nextStory.Play(() => 1)) { }
                    secondBattle.FinishStory(nextStory);
                    Check(nextStory.Title == "张大宾栽赃嫁祸" && secondBattle.Aftermath.Scene == 1 &&
                        secondBattle.Chronicle.Any(e => e.Category == 1 && e.Text.Contains("救得李渊")),"R_02 opening");
                    var townSprites = new HashSet<int>();
                    AftermathScene Visit(int person = -1,bool sortie = false)
                    {
                        var segment = secondBattle.BeginStory(directory);
                        Check(segment.WaitsForInput == (person >= 0 || sortie),"R_02 section input mode");
                        Check(!sortie || segment.HasSortie,"town sortie signal");
                        Check(person < 0 || segment.ClickablePeople().Contains(person),"town click target");
                        foreach (var op in segment.Play(() => 1,person,sortie))
                        {
                            if (op.Code == 0x30 && townSprites.Add(segment.Graphic(op.Args[0])))
                            {
                                int graphic = segment.Graphic(op.Args[0]);
                                Check(artwork.Figure(graphic,false).Length >= 61440 && artwork.Figure(graphic,true).Length >= 61440,
                                    $"town figure {op.Args[0]}, sprite {graphic}");
                            }
                        }
                        Check(segment.Finished,"R_02 section finished");
                        secondBattle.FinishStory(segment);
                        return segment;
                    }

                    while (secondBattle.Aftermath.Scene < 7) Visit();
                    Check(Visit(556).Title == "厢房" && secondBattle.Flags.Contains(14),"guest room");
                    var room = secondBattle.Aftermath;
                    room.View = new TownView(2,3,"","兴科寨  厢房","",43,false,
                        [new(612,271,63,89,2,15),new(11,0,58,64,2,1)],[]);
                    secondBattle.Save(copyPath);
                    secondBattle = BattleSession.FromSave(directory,copyPath);
                    Check(secondBattle.Aftermath.View?.Figures.SequenceEqual(room.View.Figures) == true &&
                        secondBattle.Aftermath.View.Place == room.View.Place && secondBattle.Aftermath.Scene == 7,
                        "interactive room checkpoint");
                    int offerings = secondBattle.World.Memory.Variable(3010);
                    Visit(612);
                    Check(secondBattle.World.Memory.Variable(3010) == offerings+4 && secondBattle.Flags.Contains(25),
                        "guest room offerings");
                    Visit(11);
                    Visit(559);
                    Visit(525);
                    Check(secondBattle.Aftermath.Scene == 8,"prison opens following the guest room visit");
                    Visit();
                    Visit();
                    Check(!secondBattle.BeginStory(directory).HasSortie,"sortie waits for the deployment conversation");
                    Visit(28);
                    Visit(28);
                    var town = Visit(sortie:true);
                    var sacrifice = town.World.OfficerSkill(13,officerRecords);
                    Check(sacrifice.Name.Contains("舍命") && sacrifice.Text == officerRecords.Text(499) &&
                        sacrifice.Text.Contains("30%"),"R_02 town officer report reads the granted skill and its description");
                    Check(Enumerable.Range(0,5).Select(i => secondBattle.World.Memory.Read(0x48b350+4*i))
                        .SequenceEqual(new uint[] {0,24,21,11,65535}),"R_02 forced sortie order");
                    Check(secondBattle.Aftermath.NextFile == 5 && secondBattle.Aftermath.Recruits.Contains(13),"R_02 sortie");
                    var third = await EnterBattle(secondBattle);
                    Play(third,third.Events.Introduction,1);
                    Check(third.BattleNumber == 5 && third.Goal.Contains("歼灭") && third.Actor(24).Active &&
                        third.Actors.Where(u => u.Data.PlayerControlled).Select(u => u.Data.PersonId)
                            .SequenceEqual(new[] {0,24,21,11,13}),"S_02 sortie includes the late recruit");
                    third.Save(copyPath);
                    var defend = BattleSession.FromSave(directory,copyPath);
                    Check(defend.World.OfficerSkill(13,officerRecords) == sacrifice,"S_02 officer report retains the town skill after reload");
                    foreach (var ev in defend.CheckEvents()) Play(defend,ev,2);
                    Check(defend.Flags.Contains(10) && !defend.Flags.Contains(11),"defend the pass route");
                    var invader = defend.Actors.First(a => a.Active && a.Data.Side >= 2);
                    invader.Position = (9,2);
                    foreach (var ev in defend.CheckEvents()) Play(defend,ev,1);
                    Check(defend.Outcome == BattleOutcome.Defeat && defend.VictoryText!.Contains("山寨"),"fort occupied");
                    foreach (var ev in third.CheckEvents()) Play(third,ev,1);
                    Check(third.Flags.Contains(11) && third.TerrainChanges.Count(t => t.Patch == 0) == 6 && third.Terrain((5,12)) == 26,
                        "eastern breakout and terrain fire");
                    third.Save(copyPath);
                    third = BattleSession.FromSave(directory,copyPath);
                    Check(third.BattleNumber == 5 && third.Aftermath.ScriptNumber == 6 && third.TerrainChanges.Count(t => t.Patch == 0) == 6 &&
                        third.Terrain((5,12)) == 26,"third battle checkpoint");
                    Check(third.World.Tables.SelfSacrificeHolder == 13,"R_02 grants 舍命 through deployment and reload");
                    var thirdFile = EexScenario.Load(directory,5);
                    foreach (string title in new[] {"谢映登VS殷岳","管毅VS石子海","王伯当VS石子天"})
                    {
                        var duel = Play(third,thirdFile.Scenes[1].Single(e => e.Title == title),1);
                        Check(duel.Any(s => s.Kind == SceneOp.DuelBlow) && duel.Any(s => s.Kind == SceneOp.DuelSpecial) &&
                            duel.Count(s => s.Kind == SceneOp.DuelClose) == 1,title);
                    }
                    foreach (string title in new[] {"石子天阵亡确认","李密撤退确认"})
                    {
                        var section = thirdFile.Scenes[1].Single(e => e.Title == title);
                        int person = section.Conditions.First(i => i.Code == 0x36).Args[0];
                        third.DefeatForCheck(person);
                        Play(third,section,1);
                    }
                    foreach (var enemy in third.Actors.Where(a => a.Data.Side >= 2)) enemy.Presence = UnitPresence.Retired;
                    foreach (var ev in third.CheckEvents()) Play(third,ev,1);
                    Check(third.Outcome == BattleOutcome.Victory && third.BeginStory(directory).Progress.ScriptNumber == 6,
                        "S_02 commander events and victory handoff");
                    void VisitFourth(int clicked = -1,int[]? selected = null)
                    {
                        var scene = third.BeginStory(directory);
                        foreach (var op in scene.Play(() => 1,clicked,selected != null,selected)) { }
                        Check(scene.Finished,$"R_03 scene {scene.Progress.Scene} interaction {clicked}");
                        third.FinishStory(scene);
                    }
                    VisitFourth();
                    VisitFourth();
                    VisitFourth();
                    VisitFourth(527);
                    VisitFourth();
                    VisitFourth(4);
                    if (!third.BeginStory(directory).HasSortie) VisitFourth(4);
                    var fourthPlan = third.BeginStory(directory).World.SortiePlan();
                    Check(fourthPlan.Forced.SequenceEqual([0,4,8,23]) && fourthPlan.Optional.Contains(24) &&
                        fourthPlan.Optional.Contains(11),"R_03 optional and forced party members");
                    VisitFourth(selected:[24,11]);
                    Check(third.CanEnterBattle && third.Aftermath.NextFile == 7,"R_03 handoff");
                    third.Save(copyPath);
                    var handoff = BattleSession.FromSave(directory,copyPath);
                    var fourth = await EnterBattle(handoff);
                    int[] selectedParty = [0,4,8,23,24,11];
                    Check(fourth.World.ReadSortie().SequenceEqual(selectedParty) && fourth.Actor(11).Position == (22,14) &&
                        fourth.Actor(24).Data.Slot == 4 && fourth.ScriptActor(13) == null,"S_03 deploys the saved town selection in slot order");
                    Play(fourth,fourth.Events.Introduction,1);
                    Check(fourth.Goal == "击退盛彦师！" && fourth.Conditions.Contains("击退盛彦师") && fourth.Actor(24).Position == (14,10),
                        "S_03 northern bank route");
                    var south = await EnterBattle(handoff);
                    Play(south,south.Events.Introduction,2);
                    Check(south.Goal == "击退丁天庆！" && south.Conditions.Contains("击退丁天庆") && south.Actor(24).Position == (14,16),
                        "S_03 southern bank route");
                    foreach (var ev in fourth.CheckEvents()) Play(fourth,ev,1);
                    fourth.Save(copyPath);
                    var restoredFourth = BattleSession.FromSave(directory,copyPath);
                    Check(restoredFourth.BattleNumber == 7 && restoredFourth.Goal == fourth.Goal &&
                        restoredFourth.World.ReadSortie().SequenceEqual(selectedParty),"S_03 checkpoint");
                    fourth.CheckMingjing();
                    foreach (var (route,commander) in new[] { (restoredFourth,10),(south,6) })
                    {
                        route.DefeatForCheck(commander);
                        foreach (var ev in route.CheckEvents()) Play(route,ev,1);
                        Check(route.Flags.Contains(52) && route.Flags.Contains(53) && route.Actor(90).Active,
                            $"S_03 commander {commander} retreat and ambush");
                        foreach (var enemy in route.Actors.Where(a => a.Active && a.Data.Side >= 2)) route.DefeatForCheck(enemy.Data.PersonId);
                        foreach (var ev in route.CheckEvents()) Play(route,ev,1);
                        Check(route.Outcome == BattleOutcome.Victory && route.BeginStory(directory).Progress.ScriptNumber == 8,
                            $"S_03 commander {commander} victory and R_04 handoff");
                    }
                    await CheckFifthBattle(directory,restoredFourth,copyPath);
                    Console.WriteLine("Passed R_03 town selection, both S_03 openings, save, ambush and R_04 handoff.");
                    Console.WriteLine("Passed S_02 deployment, both opening routes, fire persistence, fort loss, three duels and victory.");
                    Console.WriteLine("Passed R_02 guest room, offerings, prison, room checkpoint and sortie.");
                    Console.WriteLine("Passed S_01 deployment, save, ambush, reinforcements, victory and R_02 entry.");
                }
            }
            Console.WriteLine("Passed five R_01 story checkpoints and all four choice combinations.");
        }
        finally { File.Delete(savePath); File.Delete(copyPath); }
        Console.WriteLine("Passed player and victory save round-trips, deterministic phase recovery and corrupt save rejection.");
    }

    private static async Task CheckFifthBattle(string directory,BattleSession fourth,string savePath)
    {
        void Visit(BattleSession campaign,int answer = 1,int clicked = -1,int[]? optional = null)
        {
            var scene = campaign.BeginStory(directory);
            Check(scene.WaitsForInput == (clicked >= 0 || optional != null),$"R_04 scene {scene.Progress.Scene} input mode");
            if (clicked >= 0) Check(scene.ClickablePeople().Contains(clicked),"R_04 click target");
            foreach (var _ in scene.Play(() => answer,clicked,optional != null,optional)) { }
            Check(scene.Finished,$"R_04 scene {scene.Progress.Scene} interaction {clicked}");
            campaign.FinishStory(scene);
        }

        Visit(fourth);
        Visit(fourth);
        fourth.Save(savePath);
        var market = BattleSession.FromSave(directory,savePath);
        market.Flags.Add(180);
        Visit(market);
        Check(market.Flags.Contains(182) && market.BeginStory(directory).WaitsForInput,
            "R_04 flagged market event runs before waiting for another click");
        Visit(fourth,clicked:523);
        Check(fourth.Aftermath.Scene == 3,"R_04 leaving Niutougou");
        fourth.Save(savePath);
        foreach (int choice in new[] {1,2})
        {
            var route = BattleSession.FromSave(directory,savePath);
            Visit(route,choice);
            int partner = choice == 1 ? 13 : 21;
            Check(route.Flags.Contains(710) == (choice == 1),"R_04 appeal for help");
            Visit(route,clicked:24);
            Visit(route,clicked:24);
            var camp = route.BeginStory(directory);
            int[] forced = [0,partner,4,10,6,16];
            Check(camp.HasSortie && camp.World.SortiePlan().Maximum == 10 &&
                camp.World.SortiePlan().Forced.SequenceEqual(forced),"R_04 forced sortie roster");
            int[] optional = choice == 1 ? [24,11,12] : [24,11];
            Visit(route,choice,optional:optional);
            int[] party = [..forced,..optional];
            Check(route.CanEnterBattle && route.World.ReadSortie().SequenceEqual(party),"R_04 chosen sortie order");
            var fifth = await route.EnterBattle(directory,_ => throw new InvalidOperationException("Unexpected S_04 sortie selection.")) ??
                throw new InvalidOperationException("Expected S_04.");
            Play(fifth,fifth.Events.Introduction,choice);
            foreach (var ev in fifth.CheckEvents()) Play(fifth,ev,1);
            string goal = choice == 1 ? "抵达城内！" : "占领关隘！";
            Check(fifth.Goal == goal && fifth.Actor(partner).Active && fifth.Flags.Contains(10) == (choice == 1),
                "S_04 opening route and Zhu Neng's aid");
            string checkpoint = savePath+".fifth";
            try
            {
                fifth.Save(checkpoint);
                var resumed = BattleSession.FromSave(directory,checkpoint);
                Check(resumed.BattleNumber == 9 && resumed.Aftermath.ScriptNumber == 10 && resumed.Goal == goal &&
                    resumed.World.ReadSortie().SequenceEqual(party) && resumed.Flags.SetEquals(fifth.Flags),
                    "S_04 battle checkpoint");
                void Poll()
                {
                    foreach (var ev in resumed.CheckEvents()) Play(resumed,ev,choice);
                }
                if (choice == 2)
                {
                    resumed.Actor(0).Position = (19,4);
                    Poll();
                    Check(resumed.Flags.Contains(12) && resumed.Flags.Contains(23),"S_04 ambush at the pass");
                }
                resumed.Actor(0).Position = (12,12);
                Poll();
                Check(resumed.Flags.Contains(choice == 1 ? 16 : 15),"S_04 escape or defeat the Sun brothers");
                if (choice == 1)
                {
                    resumed.Actor(0).Position = (17,0);
                    resumed.Actor(16).Position = (18,0);
                    Poll();
                    Check(resumed.Flags.Contains(17) && resumed.Flags.Contains(18),"S_04 both leaders escape");
                }
                else
                {
                    int seals = resumed.Rewards.GetValueOrDefault(97);
                    resumed.DefeatForCheck(58);
                    Poll();
                    Check(resumed.Rewards.GetValueOrDefault(97) == seals+1,"S_04 Sun Dehu drops a promotion seal");
                    resumed.DefeatForCheck(57);
                    Poll();
                }
                Check(resumed.Outcome == BattleOutcome.Victory && resumed.Flags.Contains(604) &&
                    resumed.BeginStory(directory).Progress.ScriptNumber == 10,"S_04 victory and R_05 handoff");
            }
            finally { File.Delete(checkpoint); }
        }
        Console.WriteLine("Passed R_04 Niutougou departure, both sortie rosters, S_04 saves, retreat, commander rewards and R_05 handoff.");
        await CheckCampaignEntry(directory,savePath);
    }

    private static async Task CheckCampaignEntry(string directory,string savePath)
    {
        var pending = BattleSession.FromSave(directory,savePath);
        foreach (int unusable in new[] {-1,10,199,200})
        {
            pending.Aftermath.NextFile = unusable;
            Check(!pending.CanEnterBattle,$"unavailable campaign entry {unusable}");
        }
        pending.Aftermath.NextFile = 11;
        pending.Aftermath.Ended = true;
        Check(!pending.CanEnterBattle,"an ending closes the campaign entry");
        pending.Aftermath.Ended = false;
        Check(pending.CanEnterBattle,"later static deployment is available from the scenario data");
        var sixth = await pending.EnterBattle(directory,_ => Task.FromResult<int[]?>([])) ??
            throw new InvalidOperationException("Expected the data-driven S_05 deployment.");
        sixth.Save(savePath);
        Check(sixth.BattleNumber == 11 && sixth.World.ReadSortie().SequenceEqual([0]) &&
            BattleSession.FromSave(directory,savePath).BattleNumber == 11,"later static deployment can be saved and loaded");
        Console.WriteLine("Passed data-driven campaign entry and save restoration for S_05.");
        await CheckDeploymentFlags(directory);
        await CheckOpeningBranches(directory);
        await CheckVariableDeployment(directory);
        await CheckRandomDeployment(directory);
    }

    internal static async Task CheckDeploymentFlags(string directory)
    {
        var pending = new BattleSession(directory);
        pending.ApplyStep(new(SceneOp.Victory));
        pending.World.SetSortie([0]);
        pending.Aftermath.NextFile = 89;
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
                var restored = BattleSession.FromSave(directory,path);
                Check(restored.Flags.Contains(803) != enabled && restored.ScriptActor(present) != null &&
                    restored.ScriptActor(absent) == null,"loading uses entry flags for the roster and live flags for gameplay");
                restored.AdvancePhase();
                restored.AdvancePhase();
                _ = restored.StartPhaseEffects().ToArray();
                Check(restored.Actor(224).Position == (14,29) && !restored.AutomaticOrder().Contains(restored.Actor(224)),
                    "S_44 preserves its off-map deployment without scheduling that unit for an action");
            }
            pending.Aftermath.NextFile = 77;
            foreach (bool enabled in new[] { false,true })
            {
                if (enabled) pending.Flags.Add(272);
                var next = await pending.EnterBattle(directory,_ => throw new InvalidOperationException("Unexpected sortie choice."));
                Check(next!.Actor(46).Equipment(0) == (enabled ? 11 : 33),"S_38 issues the weapon from the selected branch");
            }
            // Distinct routes have different sortie menus. Conflicting route flags cannot supply a single menu.
            pending.Aftermath.NextFile = 59;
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

    internal static async Task CheckOpeningBranches(string directory)
    {
        var slots = OpeningEvents.LoadCampaign(directory,81).Deployment!;
        Check(slots.Select()!.Layout.Body.Count(i => i.Code == 0x4b) == 12 &&
            slots.Select(new HashSet<int> {827,866,876})!.Layout.Body.Count(i => i.Code == 0x4b) == 15,
            "S_40 nested jumps complete the selected slots and reach map creation");

        var pending = new BattleSession(directory);
        pending.ApplyStep(new(SceneOp.Victory));
        async Task<BattleSession> Enter(int number)
        {
            pending.Aftermath.NextFile = number;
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
            var restored = BattleSession.FromSave(directory,path);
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

    internal static async Task CheckVariableDeployment(string directory)
    {
        var pending = new BattleSession(directory);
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
                pending.Aftermath.NextFile = number;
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
                var restored = BattleSession.FromSave(directory,path);
                Check(restored.World.Memory.Variable(3943) == 499 && restored.Actor(500).Position == cell &&
                    restored.ScriptActor(499) == null,"save restores the entry roster independently of live EVs");
            }
            pending.Aftermath.NextFile = 111;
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

    internal static async Task CheckRandomDeployment(string directory)
    {
        var pending = new BattleSession(directory);
        pending.ApplyStep(new(SceneOp.Victory));
        pending.World.SetSortie([0]);
        async Task<BattleSession> Enter(int number,uint seed)
        {
            pending.Aftermath.NextFile = number;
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
                for (int i = 0; i < 3; i++) OpeningCombat.ScriptRoll(ref after,100);
                Check(battle.combat.RandomState == after,"the opening consumes exactly three rolls");
                battle.Save(path);
                var loaded = BattleSession.FromSave(directory,path);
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
            var restoredGuest = BattleSession.FromSave(directory,path).Actor(14);
            Check(restoredGuest.Level == 47 && restoredGuest.Data.ClassId == 8 && restoredGuest.Equipment(1) == 40 &&
                restoredGuest.AiMode == 0,"the allied party member's class, gear and orders survive loading");
        }
        finally { File.Delete(path); }
        Console.WriteLine("Passed random deployment, pre-map transfers and post-map setup.");
    }
}
