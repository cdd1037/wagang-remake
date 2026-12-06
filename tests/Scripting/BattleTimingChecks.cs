using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class BattleTimingChecks
{
    internal static void Run(string directory)
    {
        MirrorAttacks(directory);
        StationaryCast(directory);
        PhaseEntry(directory);
        ScriptMovement(directory);
        Radiation(directory);
        TownEvents(directory);
    }

    private static void MirrorAttacks(string directory)
    {
        foreach (bool cancelSecond in new[] {false,true})
        {
            var b = new CampaignSession(directory,71,[new(0,15)]);
            var hero = b.Actor(0);
            var enemy = b.Actor(222);
            foreach (var u in b.Actors.Where(u => u.Data.Side >= 2 && u != enemy &&
                u.Position.X is >= 26 and <= 30 && u.Position.Y is >= 6 and <= 19))
                u.Presence = UnitPresence.Hidden;
            enemy.Position = (26,11);
            hero.Position = (25,11);
            hero.AiMode = 7;
            enemy.Status = 8;
            b.World.SetField(0,26,83);
            b.combat.LoseHealth(222,enemy.HP-1);
            b.World.Memory.Set(10,1);
            b.Select(hero);
            b.PickDestination(hero.Position);
            b.Cancel();
            Check(b.World.Memory.Variable(10) == 1,"closing the command window preserves the pending defeat signal");
            b.Select(hero);
            b.PickDestination(hero.Position);
            b.PickAttack();
            b.combat.RandomState = 512;
            b.ResolveAttack(hero,enemy);
            Check(b.Input == PlayerInput.RepeatAttack && enemy.HP == 0,"S_35 mirror first strike");
            foreach (var section in b.CheckEvents()) Play(b,section,1);
            Check(enemy.Presence == UnitPresence.Retired && !b.Flags.Contains(23),"S_35 retarget before revealing the ambush");
            if (cancelSecond) b.Cancel();
            else
            {
                var next = b.Actors.First(u => u.Data.Side >= 2 && u.Active && u.Position.X < 26);
                next.Position = (24,11);
                b.ResolveAttack(hero,next);
                Check(b.Input == PlayerInput.Command,"second attack accepted");
                b.FinishPlayerAction();
            }
            foreach (var section in b.CheckEvents()) Play(b,section,1);
            Check(b.Flags.Contains(23),"S_35 final command poll reveals the ambush");
        }
    }

    private static void StationaryCast(string directory)
    {
        var b = new CampaignSession(directory,73,[new(0,15),new(5,15),new(1,15),new(7,15),new(8,15)]);
        var caster = b.Actor(181);
        var target = b.Actor(32);
        caster.Presence = target.Presence = UnitPresence.OnMap;
        var spell = b.strategies[10];
        b.strategies[10].LearningLevels[caster.Data.ClassId] = 1;
        b.World.SetField(181,26,84);
        Check(!b.CanCastAt(caster,caster.Position,spell,target),"S_36 smoke cannot target Yang Lin's initial terrain");
        target.Position = (6,19);
        target.Status = 8;
        b.Flags.Add(54);
        b.AdvancePhase();
        b.combat.LoseHealth(32,target.HP-1);
        b.CommitAiMovement(caster,new([],[],new(caster.Position,32,spell.Id),false));
        b.combat.RandomState = 512;
        b.FinishCast(b.ExecutePlannedStrategy(caster,target)!);
        Check(caster.Acted && target.HP == 0 && b.World.Tables.SecondCast,"stationary first cast qualifies for kill events");
        void Settle()
        {
            foreach (var (section,dead) in b.CheckEventsWithRetirements(automaticActor:caster))
                if (section != null) Play(b,section,1);
                else b.ApplyStep(new(SceneOp.Retire,dead!.Data.BattleId));
        }
        Settle();
        b.World.Memory.Set(10,1);
        Settle();
        Check(b.Flags.Contains(63) && b.Rewards.GetValueOrDefault(97) == 1 && b.Rewards.GetValueOrDefault(32) == 1,
            "Yang Lin's seal and staff are awarded once");
        caster.Acted = false;
        b.combat.LoseHealth(181,caster.HP);
        foreach (var (section,dead) in b.CheckEventsWithRetirements(automaticActor:caster))
        {
            Check(section == null,"an idle AI performs only casualty cleanup");
            b.ApplyStep(new(SceneOp.Retire,dead!.Data.BattleId));
        }
        Check(caster.Presence == UnitPresence.Retired,"idle AI cleanup removes zero-HP occupants");
    }

    private static void PhaseEntry(string directory)
    {
        var battle = new CampaignSession(directory,97,[new(0,15)]);
        var casualty = battle.Actors.First(a => a.Data.Side == 2 && a.Data.PersonId >= 210 && battle.Map.Contains(a.Position));
        foreach (var unit in battle.Actors.Where(a => a.Data.Slot >= 15)) unit.Presence = UnitPresence.Hidden;
        battle.Actor(0).Presence = UnitPresence.OnMap;
        casualty.Presence = UnitPresence.OnMap;
        battle.combat.LoseHealth(casualty.Data.BattleId,casualty.HP);

        void Settle(bool enteringPhase)
        {
            foreach (var (section,retiring) in battle.CheckEventsWithRetirements(phaseEntry:enteringPhase))
                if (section != null) Play(battle,section,1);
                else battle.ApplyStep(new(SceneOp.Retire,retiring!.Data.BattleId));
        }

        battle.AdvancePhase();
        Settle(true);
        Check(!battle.AutomaticOrder().Any() && casualty.Presence == UnitPresence.OnMap,
            "S_48 leaves zero-HP occupants until a dispatch or the next phase entry");
        battle.AdvancePhase();
        Settle(true);
        Check(casualty.Presence == UnitPresence.Retired && !battle.Flags.Contains(26),
            "S_48 enemy entry polls before retiring the last unit and does not immediately poll again");
        Check(!battle.StartPhaseEffects().Any(c => c.Actor.Data.Side == 2) && !battle.Flags.Contains(26),
            "S_48 phase effects precede the second wave");
        Settle(false);
        Check(battle.Flags.Contains(26) && battle.Actors.Any(a => a.Data.Side == 2 && a.Active),
            "S_48 next poll writes the flag and reveals the second wave");
    }

    private static void ScriptMovement(string directory)
    {
        var b = new CampaignSession(directory,55,[new(0,15)]);
        foreach (var u in b.Actors) u.Presence = UnitPresence.Hidden;
        var mover = b.Actor(0);
        var blockers = b.Actors.Where(u => u != mover).Take(6).ToArray();
        (int,int)[] cells = [(7,12),(7,11),(8,12),(7,13),(6,12),(7,10)];
        for (int i=0; i<cells.Length; i++)
        {
            blockers[i].Position = cells[i];
            blockers[i].Presence = UnitPresence.OnMap;
        }
        var reentry = EexScenario.Load(directory,55).Scenes[1].SelectMany(s => s.Body).Single(o => o.Offset == 0x15d82);
        b.World.Memory.Set(reentry.VariableIndexAt(1),0);
        mover.Presence = UnitPresence.Retired;
        Play(b,new("reentry",[],[reentry]),1);
        Check(mover.Active && mover.Position == (8,11),"S_27 reentry uses the north center before the full-map scan");
        var move = new EexSection("move",[],[new(0,0x32,[0,0,0,8,10,3])]);
        foreach (int status in new[] {8,64,0})
        {
            mover.Status = status;
            if (status == 0) b.Map.ScriptTerrain = (_,_) => 255;
            mover.Facing = 0;
            b.World.Memory.Set(10,1);
            Play(b,move,1);
            Check(mover.Position == (8,11) && mover.Facing == 3 && b.World.Memory.Variable(10) == 0,
                "disabled or unreachable scripted move holds position, turns and clears the signal");
        }
        mover.Presence = UnitPresence.Retired;
        b.World.Memory.Set(10,1);
        Play(b,move,1);
        Check(mover.Position == (8,10) && b.World.OccupantAt((8,10)) == null && b.World.Memory.Variable(10) == 1,
            "retired slot records coordinates without acting");

        var field = new CampaignSession(directory,73,[new(0,15),new(1,15),new(7,15),new(8,15)]);
        var sections = EexScenario.Load(directory,73).Scenes[1];
        var wu = field.Actor(5);
        wu.Presence = UnitPresence.OnMap;
        wu.Position = (2,5);
        wu.Status = 0x4a;
        field.Actor(33).Position = (2,10);
        field.Flags.Add(36);
        var duel = sections.Single(s => s.Title == "宇文成都力斩伍云召1");
        Check(duel.Conditions.All(field.Checkpoint().Matches),"S_36 duel qualifies");
        foreach (var step in field.Scene(duel,()=>1))
        {
            if (step.Kind == SceneOp.DuelSetup) Check(wu.Position == (2,5),"lost Wu remains in place at duel entry");
            field.ApplyStep(step);
        }
        Check(field.Flags.Contains(112) && field.Flags.Contains(872),"blocked walk continues through duel flags");
        var fire = sections.SelectMany(s => s.Body).Single(o => o.Offset == 0x38cd8);
        foreach (var u in field.Actors) u.Presence = UnitPresence.Hidden;
        var first = field.Actor(0);
        var second = field.Actor(1);
        first.Presence = second.Presence = UnitPresence.OnMap;
        first.Position = (13,0);
        second.Position = (14,0);
        first.Status = second.Status = 0;
        field.WriteLiveField(first,33,1);
        int before = second.HP;
        foreach (var step in field.Scene(new("fire",[],[fire]),()=>1))
        {
            if (step.Kind == SceneOp.Retire && step.Person == 0)
                Check(second.Status == 8 && second.HP == before,"all targets confused before the first fire casualty");
            field.ApplyStep(step);
        }
        Check(first.Presence == UnitPresence.Retired && second.HP == before-120,"S_36 fire damage follows map order");
    }

    private static void Radiation(string directory)
    {
        var sections = EexScenario.Load(directory,31).Scenes[1];
        foreach (var (water,deficit,accessory) in new[] {
            (false,0,255),(true,0,255),(false,50,255),(true,10,255),(false,0,67),(true,0,67) })
        {
            var b = new CampaignSession(directory,31,[new(0,15),new(1,15)]);
            var unit = b.Actor(1);
            unit.Position = water ? (26,19) : (29,20);
            unit.Presence = UnitPresence.OnMap;
            b.World.SetField(1,26,accessory);
            b.World.SetField(1,7,200);
            b.World.SetField(1,8,50);
            int maxHP = unit.MaxHP, maxMP = unit.MaxMP;
            if (accessory == 67) Check(maxMP > 50,"accessory raises the effective MP cap");
            int hp = maxHP-deficit, mp = maxMP-Math.Min(deficit,20);
            b.World.SetField(1,33,hp);
            b.World.SetField(1,34,mp);
            b.World.Memory.Set(110,200);
            b.World.Memory.Set(111,50);
            b.Flags.Add(44);
            b.AdvancePhase();
            b.AdvancePhase();
            var hit = sections.First(s => s.Title == (water ? "水辐射" : "核辐射") && s.Conditions.All(b.Checkpoint().Matches));
            Play(b,hit,1);
            Check(unit.MaxHP == maxHP-(water ? 0 : 2) && unit.MaxMP == maxMP-(water ? 1 : 0),
                "radiation lowers only the affected maximum and keeps equipment bonuses");
            hp = Math.Min(hp,unit.MaxHP);
            mp = Math.Min(mp,unit.MaxMP);
            Check(unit.HP == hp && unit.MP == mp && b.Flags.Contains(24) && !b.Flags.Contains(25),
                "radiation immediately caps the affected current value without further loss");
            if (!water)
            {
                b.combat.ChangeHealth(1,-1);
                hp--;
                Check(unit.HP == hp && unit.Active,"same-phase damage uses corrected HP");
            }
            b.AdvancePhase();
            string save = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
            try
            {
                b.Save(save);
                var restored = CampaignSession.FromSave(directory,save);
                if (accessory == 255 && deficit == 0)
                {
                    // A pending refresh from an earlier build could have saved current HP/MP over its cap.
                    b.combat.TransferVital(1,water ? 34 : 33,water ? maxMP : maxHP);
                    b.Save(save);
                    var legacy = CampaignSession.FromSave(directory,save).Actor(1);
                    Check(legacy.HP == (water ? hp : unit.MaxHP) && legacy.MP == (water ? unit.MaxMP : mp),
                        "legacy radiation save recovers the effective maximum on load");
                }
                b = restored;
                unit = b.Actor(1);
                Check(unit.HP == hp && unit.MP == mp && b.Flags.Contains(24),
                    "load preserves current stats before radiation refresh");
            }
            finally { File.Delete(save); }
            var refresh = sections.Single(s => s.Title == "核水辐射刷新");
            Check(refresh.Conditions.All(b.Checkpoint().Matches),"refresh qualifies on the next player phase");
            Play(b,refresh,1);
            Check(unit.Active && unit.HP == hp && unit.MP == mp && !b.Flags.Contains(24) && b.Flags.Contains(25),
                "the next phase consumes flag 24 without a second HP or MP loss");
        }
    }

    private static void TownEvents(string directory)
    {
        var b = new CampaignSession(directory,89,[new(0,15)]);
        var intro = b.Events.Introduction.Body;
        Play(b,new("S_44 interaction",[],intro.Where(o => o.Offset is 0x5311 or 0x5317).ToArray()),1);
        Check(!b.World.TownInteractionEnabled,"S_44 scene advance clears the interaction word");
        var campaign = new CampaignSession(directory,33,[new(0,15)]);
        campaign.ApplyStep(new(SceneOp.Victory));
        var scene = campaign.BeginStory(directory);
        var waits = new List<int>();
        foreach (var op in scene.Play(()=>1))
        {
            if (op.Offset == 0x1ba3) scene.Flags.Add(89); // Enter the release script's draw branch.
            if (op.Offset is 0x1eaf or 0x1eb3 or 0x1ec9)
            {
                Check(scene.Flags.Contains(180) == (op.Offset == 0x1ec9),"R_17 waits before committing the draw");
                waits.Add(op.Offset);
            }
        }
        campaign.FinishStory(scene);
        Check(waits.SequenceEqual([0x1eaf,0x1eb3,0x1ec9]) && campaign.Story.Scene == 0 && campaign.Flags.Contains(180),
            "R_17 draw commits in the same room");
        var next = scene.AutomaticContinuation(directory)!;
        Check(next.Play(()=>1).All(op => op.Offset != 0x1ec9),"room resumes without playing the draw twice");
        campaign.FinishStory(next);
        Check(campaign.Story.Scene == 1 && next.AutomaticContinuation(directory) == null,"R_17 reaches the next scene");
    }
}
