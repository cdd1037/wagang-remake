using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class CombatChecks
{
    internal static void Run(string directory)
    {
        StartBattle(directory).CheckMovementGear();
        StartBattle(directory).CheckPhysicalPlayback();
        CheckSiegeStopsOnDefeat(directory);
        StartBattle(directory).CheckCounterEquipment();
        StartBattle(directory).CheckStrikeAilments();
        StartBattle(directory).CheckAttackAreas();
        StartBattle(directory).CheckGrudge(directory);
        StartBattle(directory).CheckFormationStats();
        AttackCommandChecks.Run(directory);
        SpecialMoveChecks.Run(directory);
        AttackTechniqueChecks.Run(directory);
        OfficerTalentChecks.Run(directory);
        RecoveryChecks.Run(directory);
        ReactivationChecks.Run(directory);
        AssassinationChecks.Run(directory);

        var magic = StartBattle(directory);
        magic.CheckStrategies();
        magic.CheckDamageModifiers(directory);
        ElementStrategyChecks.Run(directory);
        RepeatedStrategyChecks.Run(directory);
        EightFormationsChecks.Run(directory);
        AilmentStrategyChecks.Run(directory);
        MagicStrategyChecks.Run(directory);
        StatStrategyChecks.Run(directory);
        WeatherStrategyChecks.Run(directory);
    }

    internal static void DefeatForCheck(this CampaignSession battle, int person) => battle.combat.LoseHealth(person,battle.Actor(person).HP);

    internal static void CheckMovementGear(this CampaignSession battle)
    {
        var rider = battle.Actor(0);
        var enemy = battle.Actor(59);
        foreach (var unit in battle.Actors.Where(a => a != rider)) unit.Presence = UnitPresence.Hidden;
        rider.Position = (1,5);
        battle.World.SetField(0,17,21); // Cavalry family 7 spends three points in swamp.
        byte terrain = 10;
        battle.Map.ScriptTerrain = (x,y) => y == 5 ? terrain : (byte)5;
        int Reach(int accessory)
        {
            battle.World.SetField(0,26,accessory);
            battle.Select(rider);
            Check(battle.MovementCells.All(cell => cell.Y == 5),"equipment preserves impassable terrain");
            int last = battle.MovementCells.Max(cell => cell.X);
            battle.Cancel();
            return last;
        }
        Check(Reach(255) == 3 && Reach(61) == 4 && battle.TerrainPercent(rider) == 100 && Reach(62) == 7,
            "swamp costs three, two with 黄骠马, one with 虎类豹");
        terrain = 0;
        Check(Reach(63) == 9 && new OfficerReading(battle.World,0).BaseMovement == 8 && rider.Movement == 8,
            "movement accessory adds two to the report and the reachable budget");
        enemy.Presence = UnitPresence.OnMap;
        enemy.Position = (3,6);
        Check(Reach(255) == 3 && Reach(60) == 7,"突击移动 crosses an enemy zone of control");
        enemy.Position = (4,5);
        Check(Reach(60) == 3,"突击移动 cannot pass or stop on an enemy");
        rider.Position = (3,6);
        enemy.Position = (1,5);
        enemy.AiMode = 4;
        enemy.Destination = (6,5);
        battle.World.SetField(59,26,60);
        Check(battle.PlanAndMove(enemy).Path.Last() == (6,5),"AI uses the same mounted route through a zone of control");
    }

    internal static void CheckDamageModifiers(this CampaignSession battle,string directory)
    {
        const int wang = 13, luo = 19, target = 59;
        CombatEngine Deploy(int person)
        {
            var sortie = BattleSetup.Load(battle.Data,battle.Events.Introduction,[new(person,10)]);
            return CombatEngine.Load(battle.Data,sortie,battle.World.Tables,42);
        }
        var combat = Deploy(wang);
        Check(battle.World.Tables.SelfSacrificeHolder == 1024,"standalone entry has no 舍命 holder");
        battle.World.Memory.Set(3980,wang);
        combat.SetScriptField(target,7,9999);
        combat.RestoreHealth(target);
        int Preview(int person) => combat.PreviewDamage(person,target,0,0);
        int baseDamage = Preview(wang);
        int threshold = combat.MaxHealth(wang)*60/100;
        combat.LoseHealth(wang,combat.Health(wang)-threshold);
        Check(Preview(wang) == baseDamage,"舍命 excludes the exact threshold");
        combat.LoseHealth(wang,1);
        Check(baseDamage >= 4 && Preview(wang) == baseDamage*130/100,"舍命 increases the physical forecast below the threshold");
        combat.LoseHealth(target,combat.Health(target)-1);
        Check(Preview(wang) == 1,"舍命 damage capped at remaining HP");

        combat.RestoreHealth(target);
        combat.SetScriptField(wang,20,21); // 墨阳剑
        combat.SetScriptField(wang,21,1);
        Check(Preview(wang) == 60*130/100,"fixed damage still receives 舍命");
        battle.World.Memory.Set(3980,1024);
        combat.SetScriptField(wang,21,10);
        Check(combat.PreviewDamage(wang,target,1,9) == 168,"墨阳剑 level ten ignores terrain and base damage");
        combat.AddStat(wang,3,1000);
        int distance = Enumerable.Range(1,5).First(dx => combat.CanReach(wang,dx,0));
        var counter = combat.CounterOnly(wang,target,1,9,distance,0).Single();
        Check(counter.Damage == (counter.Critical ? 252 : 168),"fixed counter damage skips counter scaling and random variation");

        combat = Deploy(luo);
        combat.AddStat(luo,0,300);
        combat.SetScriptField(luo,26,55); // 阵谱 takes the higher battle attack and spirit.
        combat.AddStat(target,3,1000);
        int spirit = combat.Stat(luo,0);
        Check(spirit > combat.Stat(luo,2) && combat.Spirit(luo) == spirit,"阵谱 calibrates the spirit used for 智将");
        combat.SetScriptField(target,7,9999);
        combat.RestoreHealth(target);
        combat.RandomState = 42; // The first percent roll is 81.
        Check(combat.PhysicalHitChance(luo,target,false) < 81,"智将 miss fixture");
        var hit = combat.Strike(luo,target,0,0,1,0,allowCounter:false).First();
        int extra = spirit*15/100;
        Check(hit.Damage == (hit.Critical ? extra*3/2 : extra),"智将 adds calibrated spirit on a miss before critical damage");
    }

    internal static void CheckMingjing(this CampaignSession battle)
    {
        var wei = battle.Actor(23);
        var hero = battle.Actor(0);
        foreach (var actor in battle.Actors)
        {
            if (actor != wei && actor != hero) actor.Presence = UnitPresence.Hidden;
            actor.Status = 0;
            for (int stat = 0; stat < 6; stat++) battle.combat.SetBuff(actor.Data.PersonId,stat,3);
        }
        wei.Position = (5,5);
        hero.Position = (4,4);
        hero.Status = 0x7f;
        int hp = hero.HP;
        var seed = battle.combat.RandomState;
        using (var changes = battle.StartPhaseEffects().GetEnumerator())
        {
            Check(changes.MoveNext() && changes.Current == new PhaseChange(hero,PhaseEffect.Mingjing,0x7e)
                && hero.Status == 0x7f,"Mingjing shows the cure on the diagonal ally before clearing ailments");
            while (changes.MoveNext())
                Check(changes.Current.Effect != PhaseEffect.Poison,"Mingjing prevents the poison tick");
        }
        Check(hero.Status == 1 && hero.HP >= hp && battle.combat.RandomState == seed,
            "Mingjing preserves bit zero and bypasses natural recovery rolls");

        bool Cured(BattleActor target)
        {
            target.Status = 0x7e;
            return battle.StartPhaseEffects().ToArray().Any(c => c.Effect == PhaseEffect.Mingjing && c.Actor == target);
        }
        Check(!Cured(wei),"Wei Zheng cannot cure himself");
        hero.Position = (3,5);
        Check(!Cured(hero),"Mingjing excludes units two cells away");
        hero.Position = (5,4);
        hero.Data = hero.Data with { Side = 1, Slot = 34 };
        Check(Cured(hero),"Mingjing includes allied guests");
        hero.Data = hero.Data with { Slot = 35 };
        Check(!Cured(hero),"Mingjing excludes the opposite deployment group");
        hero.Data = hero.Data with { Slot = 34 };
        wei.Presence = UnitPresence.Hidden;
        Check(!Cured(hero),"hidden Wei Zheng cannot cure allies");
        wei.Presence = UnitPresence.OnMap;
        battle.DefeatForCheck(23);
        Check(!Cured(hero),"zero-HP Wei Zheng cannot cure allies before retirement");
    }

    internal static void CheckCounterEquipment(this CampaignSession battle)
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

    internal static void CheckStrikeAilments(this CampaignSession battle)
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

    internal static void CheckAttackAreas(this CampaignSession battle)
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
        battle.World.SetField(0,20,255);
        north.Position = (12,5);
        battle.combat.LoseHealth(north.Data.PersonId,north.HP-1);
        battle.World.Memory.Set(10,0);
        int[] line = battle.Strike(hero,primary).Take(3).Select(h => h.Defender).ToArray();
        Check(line.SequenceEqual(new[] {210,235,234}),"arrow cart reaches the fifth cell beyond intervening empty cells");
        Check(primary.Active && north.HP == 0 && battle.World.Memory.Variable(10) == 1,
            "a secondary kill sets the retreat event flag even when the primary survives");
    }

    internal static void CheckGrudge(this CampaignSession battle,string directory)
    {
        var combat = battle.combat;
        var hero = battle.Actor(0);
        var primary = battle.Actor(210);
        var extra = battle.Actor(234);
        hero.Position = (4,5);
        primary.Position = (5,5);
        extra.Position = (6,5);
        hero.Status = 0;
        primary.Status = extra.Status = 8;
        battle.World.SetField(0,20,31); // Four-neighbor splash.
        battle.World.SetField(0,23,46); // 天玉玲珑铠.
        foreach (var target in new[] {primary,extra})
        {
            battle.World.SetField(target.Data.PersonId,7,9999);
            combat.RestoreHealth(target.Data.PersonId);
        }
        int Preview() => combat.PreviewDamage(0,210,0,0);
        var tables = battle.World.Tables;
        int normal = Preview();
        battle.World.Memory.Write(ScriptTables.GrudgeCounters+hero.Data.Slot,5,1);
        Check(Preview() == normal*15/10 && tables.Grudge(primary.Data.Slot) == 0,"grudge forecast reads without counting a hit");
        var hits = combat.Strike(0,210,0,0,1,0,allowCounter:false);
        int swings = hits.Count(h => !h.Secondary);
        Check(swings > 0 && hits.Count == 2*swings && tables.Grudge(primary.Data.Slot) == swings+1 &&
            tables.Grudge(extra.Data.Slot) == swings-1,"splash credits the previous index, including across swings");
        using var files = new TestFiles();
        string save = files.PathFor();
        battle.Save(save);
        battle = CampaignSession.FromSave(directory,save);
        tables = battle.World.Tables;
        Check(tables.Grudge(hero.Data.Slot) == 5 && tables.PreviousStrikeTarget == 1,"grudge and strike cursor survive a save");
        battle.World.SetField(0,20,255); // Drop the splash weapon for a single-target blow.
        battle.combat.SpecialBlow(0,210,0,0);
        Check(tables.Grudge(255) == 1 && tables.PreviousStrikeTarget == 0,"single target after splash credits the empty slot");
        battle.AdvancePhase();
        battle.StartPhaseEffects().ToArray();
        Check(tables.Grudge(hero.Data.Slot) == 5,"friend phase keeps grudge");
        battle.AdvancePhase();
        battle.StartPhaseEffects().ToArray();
        Check(tables.Grudge(hero.Data.Slot) == 0 && tables.Grudge(primary.Data.Slot) > 0,"enemy phase clears player-side slots");
        battle.AdvancePhase();
        battle.StartPhaseEffects().ToArray();
        Check(tables.Grudge(primary.Data.Slot) == 0,"player phase clears enemy slots");
    }

    internal static void CheckFormationStats(this CampaignSession battle)
    {
        var hero = battle.Actor(0);
        var ally = battle.Actor(35);
        var enemy = battle.Actor(210);
        hero.Position = (4,5);
        enemy.Position = (5,5);
        ally.Position = (3,4);
        hero.Status = ally.Status = enemy.Status = 0;
        battle.World.SetField(0,17,46);
        battle.World.SetField(35,17,46);
        battle.World.SetField(210,17,46); // Same family, opposite slot group.
        battle.World.SetField(0,2,350);
        foreach (var unit in new[] {hero,enemy})
        {
            battle.World.SetField(unit.Data.PersonId,7,3000);
            battle.combat.RestoreHealth(unit.Data.PersonId);
        }
        int Attack() => battle.combat.PreviewDamage(0,210,0,0);
        int Defense() => battle.combat.PreviewDamage(210,0,0,0);
        ally.Status = 8;
        int alone = Attack(), exposed = Defense();
        ally.Status = 0;
        Check(Attack() > alone && Defense() < exposed,"狄骑 gains attack and defense from a diagonal friendly slot");
        ally.Status = 0x40;
        Check(Attack() == alone && Defense() == exposed,"lost and confused neighbors are excluded");

        battle.World.SetField(0,17,18);
        battle.World.SetField(35,17,20);
        battle.World.SetField(0,20,25);
        battle.World.SetField(0,5,160);
        battle.World.SetField(210,5,130);
        Check(hero.BaseStat(3) == 200,"八卦宣花斧 adds 25 percent of base agility");
        int chance = battle.combat.PhysicalHitChance(0,210,false);
        ally.Status = 0;
        Check(battle.combat.PhysicalHitChance(0,210,false) > chance && hero.Stat(3) == 200,
            "武师 gets formation agility for physical hit rate while its officer stat stays at 200");
        battle.World.SetField(0,20,24);
        battle.World.SetField(0,6,160);
        Check(hero.BaseStat(4) == 192,"瓦面金装锏 adds 20 percent of base morale");
    }

    internal static void CheckPhysicalPlayback(this CampaignSession battle)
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

    private static void CheckSiegeStopsOnDefeat(string directory)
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

    internal static void CheckStrategies(this CampaignSession battle)
    {
        var hero = battle.Actor(0);
        var enemy = battle.Actor(59);
        var extra = battle.Actors.First(u => u.Active && u.Data.Side >= 2 && u != enemy);
        // Give the starting player access to a fire spell for the command-layer fixture.
        var fire = battle.strategies[0];
        fire.LearningLevels[hero.Data.ClassId] = 1;
        var cells = from y in Enumerable.Range(0,battle.Map.Rows) from x in Enumerable.Range(1,battle.Map.Columns-1)
                    where !battle.TerrainAllowsStrategy(fire.Id,battle.Terrain((x,y))) && battle.At((x,y)) == null && battle.At((x-1,y)) == null
                    select (x,y);
        var invalid = cells.First();
        hero.Position = (invalid.x-1,invalid.y);
        enemy.Position = invalid;
        battle.Select(hero);
        battle.PickDestination(hero.Position);
        Check(battle.SelectCommand(new(BattleCommandKind.Strategy,fire.Id)) == null,"select fire");
        int mp = hero.MP;
        var rejected = battle.UseCommand(invalid);
        Check(!rejected.Completed && rejected.ReopenStrategies && battle.Input == PlayerInput.Command
            && battle.Selected == hero && hero.MP == mp && !hero.Acted,"terrain rejection consumed action");

        var spell = battle.strategies[2];
        spell.LearningLevels[hero.Data.ClassId] = 0;
        spell.LearningLevels[enemy.Data.ClassId] = 1;
        var targets = from y in Enumerable.Range(1,battle.Map.Rows-1) from x in Enumerable.Range(1,battle.Map.Columns-1)
                      where battle.TerrainAllowsStrategy(spell.Id,battle.Terrain((x,y))) && battle.TerrainAllowsStrategy(spell.Id,battle.Terrain((x,y-1)))
                      && battle.At((x,y)) == null && battle.At((x,y-1)) == null && battle.At((x-1,y)) == null
                      select (x,y);
        var centre = targets.First();
        hero.Position = (centre.x-1,centre.y);
        enemy.Position = centre;
        extra.Position = (centre.x,centre.y-1);
        enemy.Status |= 8;
        extra.Status |= 8;
        // 孙子兵法 copies an adjacent enemy's spell and 孔明鹤氅 discounts its actual cost.
        battle.combat.SetScriptField(0,26,76);
        battle.combat.SetScriptField(0,23,51);
        int cost = spell.Mp-spell.Mp/2;
        Check(!battle.LearnedStrategies(hero).Contains(spell) && battle.CommandStrategies(hero).Contains(spell) &&
            battle.StrategyCost(hero,spell,hero.Position) == cost,"strategy imitation and discounted MP");
        Check(battle.SelectCommand(new(BattleCommandKind.Strategy,spell.Id)) == null,"select area spell");
        int hp = enemy.HP, secondHp = extra.HP;
        var cast = battle.UseCommand(centre).Cast!;
        Check(battle.RewardRecipient(0x403) == hero,"combat reward resolves the strategy caster");
        Check(cast != null && cast.Impacts[0].Unit == enemy && cast.Impacts.Any(i => i.Unit == extra)
            && hero.MP == mp && enemy.HP == hp && extra.HP == secondHp,"pre-animation state");
        battle.FinishCast(cast!);
        Check(hero.MP == mp-cost && enemy.HP < hp && extra.HP < secondHp,"post-animation state");
        int remaining = enemy.HP;
        battle.FinishCast(cast!);
        Check(hero.MP == mp-cost && enemy.HP == remaining,"duplicate settlement");
    }
}
