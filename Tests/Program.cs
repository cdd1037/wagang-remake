using Wagang.Original;
using Wagang.Rules;

string directory = Path.GetFullPath(args.Length == 0 ? "../game" : args[0]);

if (args.Contains("--scripts"))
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
    var session = new BattleSession(directory);
    var world = session.World;
    var memory = world.Memory;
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

    string snapshot = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
    try
    {
        session.Save(snapshot);
        var loaded = BattleSession.FromSave(directory,snapshot);
        Check(loaded.World.Tables.TerrainName(13,"大河") == "海洋" &&
            loaded.World.Memory.Read(EexMemory.PT+36) == memory.Read(EexMemory.PT+36),"restored script table and PT[9]");
    }
    finally { File.Delete(snapshot); }

    var prologue = new AftermathScene(directory,new(),[],[],session,0);
    var opening = prologue.Play(() => 1).ToList();
    Check(prologue.Finished && prologue.Progress.Scene == 1 && prologue.Progress.Recruits.Contains(0)
        && opening.Any(i => i.Code == 0x14),"R_00 prologue");
    var clicked = new AftermathScene(directory,new() { Scene = 1 },[26],[],session,0);
    var reply = clicked.Play(() => 1,616).ToList();
    Check(clicked.Finished && clicked.Title == "攻击" && clicked.Progress.Scene == 1
        && reply.Any(i => i.Code == 0x33 && i.Args[0] == 616),"R_00 interactive section returns to the same scene");
    var idle = new AftermathScene(directory,new() { Scene = 1 },[],[],session,0);
    Check(!idle.Play(() => 1).Any() && !idle.Finished,"town waits when no section qualifies");

    CheckScriptCommands(directory);
    Console.WriteLine($"Decoded {files} scenario files, {sections} sections, {jumps} jumps ({cross} across sections).");
}

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

async Task<BattleSession> EnterBattle(BattleSession battle) =>
    await battle.EnterBattle(directory,_ => throw new InvalidOperationException("Unexpected second sortie selection.")) ??
        throw new InvalidOperationException("Expected a campaign battle.");

static List<SceneStep> Play(BattleSession game, EexSection e, int answer)
{
    int choice = 0;
    var steps = new List<SceneStep>();
    foreach (var step in game.Scene(e,() => choice))
    {
        steps.Add(step);
        switch (step.Kind)
        {
            case SceneOp.Move:
                var actor = game.Actor(step.Person);
                game.MoveForScene(actor,(step.X,step.Y));
                if (step.Value is >= 0 and < 4) actor.Facing = step.Value;
                break;
            case SceneOp.Choice:
                Check(choice == 0 && answer > 0,"unexpected or repeated choice");
                choice = answer;
                break;
            case SceneOp.ResultBonus: game.ResultBonus(); break;
            case SceneOp.Spoils: game.AwardSpoils(game.PrepareSpoils(step.Value,step.Items!)); break;
            default: game.ApplyStep(step); break;
        }
    }
    return steps;
}

static void CheckScriptCommands(string directory)
{
    var battle = new BattleSession(directory);
    Play(battle,battle.Events.Introduction,0);
    var world = battle.World;
    var hero = battle.Actor(0);
    EexInstruction Op(int code,params int[] args) => new(0,code,args);
    List<SceneStep> Execute(params EexInstruction[] ops) => Play(battle,new EexSection("script checks",[],ops),1);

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
    int expected = OpeningCombat.ScriptRoll(ref saved,73);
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
    string save = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
    try
    {
        battle.Save(save);
        battle = BattleSession.FromSave(directory,save);
        Check(!battle.RepeatGoalFlash && battle.ExitCells.SetEquals([(edge,5),(edge,6)]),"saved latest goal rectangle");
        Execute(Op(0x21,cellX,cellY,1,0,1));
        Check(battle.Terrain((cellX,cellY)) == 17,"saved fire restores gate terrain");
        Execute(Op(0x58,14,1,10,cellX,cellY,1,1));
        Check(battle.Terrain((cellX,cellY)) == old && battle.TerrainChanges.Count == 0,"gate undo restores original tile");
        Execute(Op(0x58,14,1,10,cellX,cellY,1,0));
        Check(battle.Terrain((cellX,cellY)) == 10,"terrain override without a matching patch");
    }
    finally { File.Delete(save); }
    Check(battle.Map.RenderPatch(directory,14).Length == 144*144*3,"Nima gate patch");
    Check(new StoryGraphics(directory).Portrait(0).Length == 64*80*3,"Nao story portrait");

    var movieEnding = new AftermathScene(directory,new() { Scene = 15 },[161],[],battle,16);
    var ending = movieEnding.Play(() => 1).ToArray();
    Check(movieEnding.Progress.Ended && ending.All(i => i.Code != 0x22) && ending.Last().Code == 0x0f,
        "R_08 skips both videos and executes the ending");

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
    Console.WriteLine("Passed movement, re-entry, terrain undo across saves, S_12 person copies and the R_08 movie skip.");
}

BattleSession StartBattle()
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

BattleSession? clearedBattle = null;
foreach (bool escape in new[] {false,true})
foreach (bool lostAlly in new[] {false,true})
foreach (int choice in new[] {1,2})
{
    var game = StartBattle();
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

var field = StartBattle();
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
    var lesson = StartBattle();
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
var defeatGame = StartBattle();
defeatGame.DefeatForCheck(0);
var loss = defeatGame.PendingEvent()!;
Check(loss.Title == "战斗失败","defeat condition");
var lossSteps = Play(defeatGame,loss,0);
Check(defeatGame.Stopped && lossSteps.Any(s => s.Kind == SceneOp.Say && s.Text == defeatGame.VictoryText) &&
    !defeatGame.Chronicle.Any(e => e.Text == defeatGame.VictoryText),"defeat message");
Console.WriteLine("Passed tutorial branches, single-use treasure pickups and defeat.");

{
    var rewardBattle = StartBattle();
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

StartBattle().CheckPhysicalPlayback(Check);
Console.WriteLine("Passed grouped attacks, piercing, follow-up, counter and growth playback records.");
var magic = StartBattle();
magic.CheckStrategies(Check);
Console.WriteLine("Passed terrain rejection and deferred strategy settlement.");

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
    clearedBattle!.Save(savePath);
    var cleared = BattleSession.FromSave(directory,savePath);
    Check(cleared.Outcome == BattleOutcome.Victory && cleared.PendingEvent() == null &&
        cleared.VictoryText == clearedBattle.VictoryText && cleared.Phase == clearedBattle.Phase,"victory resume");
    cleared.Save(copyPath);
    Check(File.ReadAllBytes(savePath).SequenceEqual(File.ReadAllBytes(copyPath)),"repeated victory rewards");
    var artwork = new StoryGraphics(directory);
    var backgrounds = new HashSet<int>();
    var figures = new HashSet<int>();
    var engine = new NativeResources(Path.Combine(directory,"wagan.wa"));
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
                while (!secondBattle.Stopped && secondBattle.AutomaticOrder().FirstOrDefault() is {} actor)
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
                    foreach (var e in secondBattle.CheckEvents()) Play(secondBattle,e,1);
                }
            }
            Check(secondBattle.Flags.Contains(41) && new[] {0,11,21}.All(p => secondBattle.Actor(p).Active),
                "second battle protagonist arrival");
            foreach (var foe in secondBattle.Actors.Where(a => a.Data.Side >= 2)) foe.Presence = UnitPresence.Retired;
            foreach (var e in secondBattle.CheckEvents()) Play(secondBattle,e,1);
            Check(secondBattle.Outcome == BattleOutcome.Victory && secondBattle.CanContinueStory,"second victory handoff");
            var nextStory = secondBattle.BeginStory(directory);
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
            Visit(sortie:true);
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

namespace Wagang.Rules
{
    // These setups are compiled only by the standalone rules checks.
    internal sealed partial class BattleSession
    {
        internal void DefeatForCheck(int person) => combat.LoseHealth(person,Actor(person).HP);

        internal void CheckPhysicalPlayback(Action<bool,string> check)
        {
            var hero = Actor(0);
            var enemy = Actor(210);
            var helper = Actor(35);
            hero.Position = (6,6);
            enemy.Position = (7,6);
            helper.Position = (7,7);
            enemy.Status = helper.Status = 0;
            combat.AddStat(0,3,1000);
            combat.AddStat(210,1,1000);
            combat.RestoreHealth(210);
            combat.RandomState = 512;
            var states = Actors.ToDictionary(u => u.Data.PersonId,u => u.Reading);
            var hits = Siege(hero,enemy).ToList();
            check(hits.Count(h => h.Attacker == 0 && !h.Secondary) == 2 && hits.Any(h => h.Attacker == 210) &&
                hits.Any(h => h.Attacker == 35) && helper.Acted,"siege swing order");
            helper.Position = (5,6);
            var piercing = Strike(enemy,hero);
            check(piercing.Any(h => h.Attacker == 210 && h.Defender == 35 && h.Secondary),"piercing target");
            hits.AddRange(piercing);
            var settledSeed = combat.RandomState;
            foreach (var hit in hits)
            {
                check(states[hit.Defender] == hit.Before,"hit playback started from a later state");
                check(hit.Damage >= 0 && hit.RemainingHP >= 0,"out of bounds damage");
                states[hit.Defender] = hit.Before with { HP = hit.RemainingHP };
                if (hit.Growth is not {} growth) continue;
                foreach (var change in growth)
                {
                    check(states[change.Person] == change.Before,"growth playback order");
                    states[change.Person] = change.After;
                }
            }
            check(states.All(pair => Actor(pair.Key).Reading == pair.Value) && settledSeed == combat.RandomState,
                "playback diverged from the settled battle");
            check(hits.Any(h => h.Growth is { Count: > 0 }),
                "missing growth");
        }

        internal void CheckStrategies(Action<bool,string> check)
        {
            var hero = Actor(0);
            var enemy = Actor(59);
            var extra = Actors.First(u => u.Active && u.Data.Side >= 2 && u != enemy);
            // Give the starting player access to a fire spell for the command-layer fixture.
            var fire = strategies[0];
            fire.LearningLevels[hero.Data.ClassId] = 1;
            var cells = from y in Enumerable.Range(0,Map.Rows) from x in Enumerable.Range(1,Map.Columns-1)
                        where !FitsTerrain(fire,Terrain((x,y))) && At((x,y)) == null && At((x-1,y)) == null
                        select (x,y);
            var invalid = cells.First();
            hero.Position = (invalid.x-1,invalid.y);
            enemy.Position = invalid;
            Select(hero);
            PickDestination(hero.Position);
            check(SelectCommand(new(BattleCommandKind.Strategy,fire.Id)) == null,"select fire");
            int mp = hero.MP;
            var rejected = UseCommand(invalid);
            check(!rejected.Completed && rejected.ReopenStrategies && Input == PlayerInput.Command
                && Selected == hero && hero.MP == mp && !hero.Acted,"terrain rejection consumed action");

            var spell = strategies[2];
            spell.LearningLevels[hero.Data.ClassId] = 1;
            var targets = from y in Enumerable.Range(1,Map.Rows-1) from x in Enumerable.Range(1,Map.Columns-1)
                          where FitsTerrain(spell,Terrain((x,y))) && FitsTerrain(spell,Terrain((x,y-1)))
                          && At((x,y)) == null && At((x,y-1)) == null && At((x-1,y)) == null
                          select (x,y);
            var centre = targets.First();
            hero.Position = (centre.x-1,centre.y);
            enemy.Position = centre;
            extra.Position = (centre.x,centre.y-1);
            enemy.Status |= 8;
            extra.Status |= 8;
            // Exercise the normal targeted command at the starting unit's MP budget.
            strategies[spell.Id] = spell with { Mp = fire.Mp };
            check(SelectCommand(new(BattleCommandKind.Strategy,spell.Id)) == null,"select area spell");
            int hp = enemy.HP, secondHp = extra.HP;
            var cast = UseCommand(centre).Cast!;
            check(RewardRecipient(0x403) == hero,"combat reward resolves the strategy caster");
            check(cast != null && cast.Impacts[0].Unit == enemy && cast.Impacts.Any(i => i.Unit == extra)
                && hero.MP == mp && enemy.HP == hp && extra.HP == secondHp,"pre-animation state");
            FinishCast(cast!);
            check(hero.MP == mp-fire.Mp && enemy.HP < hp && extra.HP < secondHp,"post-animation state");
            int remaining = enemy.HP;
            FinishCast(cast!);
            check(hero.MP == mp-fire.Mp && enemy.HP == remaining,"duplicate settlement");
        }
    }
}
