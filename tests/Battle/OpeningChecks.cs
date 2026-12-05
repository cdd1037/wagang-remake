using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class OpeningChecks
{
    internal static BattleSession StartBattle(string directory)
    {
        var game = new BattleSession(directory);
        var hero = game.Actor(0);
        int exp = hero.Level*100 + hero.Experience;
        var steps = Play(game,game.Events.Introduction,0);
        Check(steps.Count(s => s.Kind == SceneOp.DuelSetup) == 1 && !game.Actor(133).Active
            && game.Actor(0).Position == (6,13) && game.Actor(35).Position == (5,18)
            && game.Actors.Count(u => u.Active) == 10 && game.Flags.Contains(500),"opening battle handoff");
        var award = steps.Single(s => s.Kind == SceneOp.DuelClose);
        Check(award.Person == 0 && award.Value > 0 && hero.Level*100 + hero.Experience == exp+award.Value,"opening duel winner experience");
        var damage = steps.Where(s => s.Kind == SceneOp.StageDamage).ToArray();
        Check(damage.Length == 6 && damage.All(s => game.Actor(s.Person).Status == 24 &&
            game.Actor(s.Person).MaxHP-game.Actor(s.Person).HP == s.Value),"opening status and damage");
        return game;
    }

    internal static (BattleSession Field, BattleSession Victory) Run(string directory)
    {
        BattleSession? clearedBattle = null;
        foreach (bool escape in new[] {false,true})
        foreach (bool lostAlly in new[] {false,true})
        foreach (int choice in new[] {1,2})
        {
            var game = StartBattle(directory);
            if (lostAlly)
            {
                game.DefeatForCheck(35);
                var retreat = game.PendingEvent()!;
                Check(retreat.Title == "苏烈撤退确认","Su Lie retreat");
                Play(game,retreat,0);
            }
            if (escape)
            {
                game.Flags.Add(6);
                game.Actor(59).Position = (19,0);
                var leaving = game.PendingEvent()!;
                Check(leaving.Title == "麻叔谋逃离战场","Ma Shumou escape trigger");
                Play(game,leaving,0);
            }
            else
            {
                game.DefeatForCheck(59);
                var defeat = game.PendingEvent()!;
                Check(defeat.Title == "麻叔谋撤退确认","Ma Shumou defeat trigger");
                Play(game,defeat,0);
            }
            var e = game.PendingEvent()!;
            Check(e.Title == "尚师徒援军出现","reinforcement trigger");
            var enemies = game.Actors.Where(u => u.Active && u.Data.Side >= 2)
                .OrderBy(u => u.Position.Y).ThenBy(u => u.Position.X).Select(u => u.Data.PersonId).ToArray();
            var steps = Play(game,e,choice);
            Check(steps.Take(enemies.Length).Select(s => (s.Kind,s.Person))
                .SequenceEqual(enemies.Select(pid => (SceneOp.Retire,pid))),"withdrawal order");
            Check(steps.Where(s => s.Kind == SceneOp.Reveal).Select(s => s.Person)
                .SequenceEqual(new[] {167,42,359,360,240,241,212,213}),"reinforcement roster");
            Check(steps.Count(s => s.Kind == SceneOp.Revive) == (lostAlly ? 1 : 0),"revival");
            Check(steps.First(s => s.Kind == SceneOp.Say).Text.Contains("定方，你没事吧") == lostAlly,"dialogue branch");
            var prompt = steps.Single(s => s.Kind == SceneOp.Choice);
            Check(prompt.Text == "先行撤退\n自己断后" && prompt.Person == e.Body.Single(op => op.Code == 0x12).Args[1],
                "choice prompt and portrait subject");
            Check(game.Stopped == (choice == 1),"victory branch");
            if (choice == 1)
            {
                Check(game.Gold > 0 && game.Flags.IsSupersetOf([0,100,600]) && !game.Flags.Contains(53),"retreat spoils and exit");
                Check(!game.Actor(0).Active && game.Actor(35).Active,"retreat roster");
                Check(steps.TakeLast(3).Select(step => step.Kind).SequenceEqual([SceneOp.Music,SceneOp.FadeToBlack,SceneOp.Victory])
                    && game.Music == 255 && game.CanSave,"original victory scene and save checkpoint");
                clearedBattle = game;
            }
            else
            {
                Check(game.TurnLimit == 25 && game.Rewards.GetValueOrDefault(88) == 1,"rearguard reward");
                Check(game.Flags.Contains(53) && game.Actor(0).Active && !game.Actor(35).Active,"rearguard roster");
                Check(game.ExitCells.SetEquals(Enumerable.Range(6,5).Select(y => (19,y))),"escape area");
                Check(game.PendingEvent()?.Title != e.Title,"repeated reinforcements");
                foreach (var enemy in game.Actors.Where(u => u.Active && u.Data.Side >= 2 && u.Data.PersonId != 42).Take(3))
                    enemy.Presence = UnitPresence.Retired;
                var breakthrough = game.PendingEvent()!;
                Check(breakthrough.Title == "杀掉三个尚兵之后","breakthrough trigger");
                Play(game,breakthrough,escape ? 2 : 1);
                Check(game.TurnLimit == (escape ? 30 : 25) && game.Flags.Contains(58),"second choice");
                if (lostAlly)
                {
                    if (escape)
                        while (game.Turn < 21) game.AdvancePhase();
                    game.Actor(0).Position = (19,8);
                    var exit = game.PendingEvent()!;
                    Check(exit.Title == "管毅逃离战场","hero escape trigger");
                    Play(game,exit,0);
                    Check(game.Rewards.GetValueOrDefault(escape ? 92 : 101) == 1,"early/late escape spoils");
                    Check(game.Chronicle.Any(line => line.Text.Contains("快速逃离")) == !escape,"escape chronicle");
                }
                else
                {
                    game.DefeatForCheck(42);
                    var commander = game.PendingEvent()!;
                    Check(commander.Title == "尚师徒撤退确认","commander defeat trigger");
                    Play(game,commander,0);
                    var victory = game.PendingEvent()!;
                    Check(victory.Title == "战斗胜利","victory after commander withdrew");
                    Play(game,victory,0);
                    Check(game.Gold >= 1700 && game.Rewards.ContainsKey(103) && game.Rewards.ContainsKey(101)
                        && game.Rewards.ContainsKey(92),"commander victory spoils");
                }
                Check(game.Stopped && game.Flags.IsSupersetOf([0,600,702]),"final victory state");
            }
        }
        Console.WriteLine("Passed 8 reinforcement routes including both breakthrough choices, commander victory, early and late escape.");

        var field = StartBattle(directory);
        field.Actor(0).Position = (7,11);
        var ambush = field.PendingEvent()!;
        Check(ambush.Title == "高谈圣伏兵出现","ambush trigger");
        Play(field,ambush,0);
        Check(field.Flags.Contains(30) && field.Actor(238).Active && field.Actor(239).Active,"ambush deployment");
        field.Actor(0).Position = (0,19);
        foreach (var enemy in field.Actors.Where(u => u.Data.Side >= 2 && u.Data.PersonId != 59)) enemy.Presence = UnitPresence.Retired;
        field.AdvancePhase();
        field.AdvancePhase();
        var order = field.PendingEvent()!;
        Check(order.Title == "麻叔谋计划逃亡","enemy phase escape order");
        Play(field,order,0);
        Check(field.Actor(59).AiMode == 4 && field.Actor(59).Destination == (19,0) && field.Flags.Contains(6),"escape AI");
        Console.WriteLine("Passed ambush deployment and escape orders.");

        foreach (bool allOccupied in new[] {false,true})
        {
            var lesson = StartBattle(directory);
            lesson.AdvancePhase();
            lesson.AdvancePhase();
            lesson.AdvancePhase();
            (int,int)[] candidates = [(6,16),(7,15),(6,15),(8,15),(6,17),(5,17)];
            var soldiers = lesson.Actors.Where(a => a.Active && a.Data.Side >= 2).Take(6).ToArray();
            for (int i = 0; i < soldiers.Length; i++)
                soldiers[i].Position = allOccupied || i == 0 ? candidates[i] : (i,0);
            var script = lesson.PendingEvent()!;
            Check(script.Title == "秘藏教学","turn two discovery trigger");
            int treasure = lesson.World.Memory.Variable(3009);
            var steps = Play(lesson,script,0);
            var moves = steps.Where(s => s.Kind == SceneOp.Move).ToArray();
            Check(allOccupied ? moves.Length == 0 : moves.Length == 1 && lesson.Actor(0).Position == candidates[1],
                "discovery did not select first empty cell");
            Check(lesson.World.Memory.Variable(3009) == treasure+1 &&
                lesson.TerrainChanges.Where(t => t.Patch == 2).Select(t => t.Cell).ToHashSet().SetEquals([(11,13),(16,9),(14,4),(15,4)]) && lesson.Flags.Contains(10),"treasure markers");
            lesson.Actor(0).Position = (11,13);
            Check(lesson.PendingEvent()?.Title == "秘宝01","pickup trigger");
            Play(lesson,lesson.PendingEvent()!,0);
            Check(!lesson.TerrainChanges.Any(t => t.Patch == 2 && t.Cell == (11,13)) && lesson.Flags.Contains(21) &&
                lesson.PendingEvent()?.Title != "秘宝01","repeated pickup");
        }
        var defeatGame = StartBattle(directory);
        defeatGame.DefeatForCheck(0);
        Check(!defeatGame.ScriptDefeat(0),"zero HP actor is still on the battlefield before retreat");
        defeatGame.ApplyStep(new(SceneOp.Retire,0));
        var loss = defeatGame.PendingEvent()!;
        Check(loss.Title == "战斗失败","defeat condition");
        var lossSteps = Play(defeatGame,loss,0);
        Check(defeatGame.Stopped && lossSteps.Any(s => s.Kind == SceneOp.Say && s.Text == defeatGame.VictoryText) &&
            !defeatGame.Chronicle.Any(e => e.Text == defeatGame.VictoryText),"defeat message");
        Console.WriteLine("Passed tutorial branches, single-use treasure pickups and defeat.");

        {
            var rewardBattle = StartBattle(directory);
            int leader = rewardBattle.Opening.LeaderId;
            int TotalStats() => Enumerable.Range(2,5).Sum(field => rewardBattle.World.Field(leader,field)!.Value);
            int before = TotalStats();
            rewardBattle.ApplyStep(new(SceneOp.ResultBonus));
            Check(TotalStats() == before+3,"the default bonus step grants exactly one stat increase");
            var hero = rewardBattle.Actor(0);
            rewardBattle.Select(hero);
            rewardBattle.PickDestination(hero.Position);
            rewardBattle.FinishPlayerAction();
            SceneStep Reward(int show,int person)
            {
                var section = new EexSection("",[],[new(0,0x3d,[87,0,show,person])]);
                return rewardBattle.Scene(section,() => 0).Single(s => s.Kind == SceneOp.Reward);
            }
            Check(Reward(1,0x401).Person == hero.Data.PersonId && Reward(1,35).Person == 35,
                "reward presentation resolves the acting unit after its command or a named unit");
            Check(Reward(0,35).Person == -1 && Reward(0xffff,35).Person == -1 && Reward(1,133).Person == -1,
                "quiet rewards and absent recipients omit the presentation");
        }

        HandoverChecks.Run(directory);
        StartBattle(directory).CheckMovementGear();
        StartBattle(directory).CheckPhysicalPlayback();
        StartBattle(directory).CheckCounterEquipment();
        StartBattle(directory).CheckStrikeAilments();
        StartBattle(directory).CheckAttackAreas();
        AttackCommandChecks.Run(directory);
        SpecialMoveChecks.Run(directory);
        AttackTechniqueChecks.Run(directory);
        OfficerTalentChecks.Run(directory);
        StartBattle(directory).CheckGrudge(directory);
        StartBattle(directory).CheckFormationStats();
        RecoveryChecks.Run(directory);
        CommandPathChecks.Run(directory);
        Console.WriteLine("Passed grouped attacks, piercing, follow-up, counter and growth playback records.");
        var magic = StartBattle(directory);
        magic.CheckStrategies();
        ElementStrategyChecks.Run(directory);
        RepeatedStrategyChecks.Run(directory);
        TownShopChecks.Run(directory);
        SystemRecordChecks.Run(directory);
        AutosaveChecks.Run(directory);
        WarehouseChecks.Run(directory);
        EightFormationsChecks.Run(directory);
        AilmentStrategyChecks.Run(directory);
        MagicStrategyChecks.Run(directory);
        StatStrategyChecks.Run(directory);
        ReactivationChecks.Run(directory);
        AiRetreatChecks.Run(directory);
        AiObjectiveChecks.Run(directory);
        WeatherStrategyChecks.Run(directory);
        AssassinationChecks.Run(directory);
        magic.CheckDamageModifiers(directory);
        Console.WriteLine("Passed terrain rejection and deferred strategy settlement.");
        return (field, clearedBattle ?? throw new InvalidOperationException("Missing victory checkpoint."));
    }
}
