using Wagang.Rules;
using static BattleFixture;

internal static class ElementStrategyChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory);
        var caster = battle.Actor(0);
        var enemies = battle.Actors.Where(u => u.Data.Side >= 2).Take(5).ToArray();
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        caster.Presence = UnitPresence.OnMap;
        caster.Position = (5,5);
        caster.Status = 0;
        battle.World.SetField(0,8,200);
        Check(battle.strategies.Take(20).All(CampaignSession.SupportsStrategy) &&
            battle.World.Tables.StrategyPower(4) == 100 && battle.World.Tables.StrategyPower(19) == 120,
            "all twenty elemental spells use the native power table");

        void Place(int index,(int X,int Y) position,byte terrain)
        {
            var u = enemies[index];
            u.Presence = UnitPresence.OnMap;
            u.Status = 8;
            u.Position = position;
            battle.combat.RestoreHealth(u.Data.PersonId);
            battle.World.SetTerrain(position.X,position.Y,terrain);
        }
        StrategyCast Cast(int id,(int,int) cell)
        {
            caster.Acted = false;
            battle.combat.ChangeMagic(0,200);
            var spell = SelectStrategy(battle,caster,id);
            var result = battle.UseCommand(cell);
            Check(result.Cast != null,spell.Name+" "+result.Text);
            battle.FinishCast(result.Cast!);
            battle.FinishPlayerAction();
            return result.Cast!;
        }
        Place(0,(6,5),0);
        Place(1,(8,5),0);
        Place(2,(11,5),0);
        Place(3,(12,5),0);
        Place(4,(9,5),13);
        Check(Cast(4,(6,5)).Impacts.Select(i => i.Unit).SequenceEqual(enemies[..3]),
            "赤链 traverses five more squares, skipping unsuitable terrain");
        Place(0,(6,6),7);
        Place(1,(6,5),7);
        Place(2,(5,6),7);
        Check(Cast(9,(6,6)).Impacts.Select(i => i.Unit).SequenceEqual(enemies[..3]),
            "狂澜 sweeps the two flanks of a diagonal target");
        Check(battle.SpellHitChance(enemies[0],battle.strategies[9],caster) == 0,
            "狂澜's leader hit rate starts at zero");
        Place(0,(6,6),0);
        Place(1,(7,7),0);
        Place(2,(6,5),0);
        battle.World.SetField(0,20,23); // 轩辕神枪
        battle.World.SetField(0,21,9);
        battle.World.SetField(0,22,0);
        Check(Cast(12,(6,6)).Impacts.Select(i => i.Unit).SequenceEqual(new[] { enemies[0],enemies[2],enemies[1] }),
            "萧瑟 includes diagonals in native roll order");
        Check(caster.EquipmentExperience(0) == 1,"a multi-target strategy grants one point to a level-nine weapon");
        Place(3,(18,18),0);
        Place(4,(15,15),2);
        Check(Cast(14,caster.Position).Impacts.Any(i => i.Unit == enemies[3]) &&
            enemies[4].HP == enemies[4].MaxHP,"飓风 scans distant enemy slots and filters terrain");
        foreach (var enemy in enemies) enemy.Presence = UnitPresence.Hidden;
        int before = 100*caster.Level+caster.Experience, weapon = caster.EquipmentExperience(0);
        Check(Cast(14,caster.Position).Impacts.Count == 0 && caster.MP < caster.MaxMP &&
            100*caster.Level+caster.Experience == before+10 && caster.EquipmentExperience(0) == weapon,
            "an empty 飓风 completes with caster experience and no weapon experience");

        var ai = enemies[0];
        Place(0,(9,5),0);
        ai.Status = 2 | 0x20; // Stationary, with physical attacks sealed.
        ai.AiMode = 2;
        battle.combat.LoseHealth(0,caster.HP-1);
        battle.World.SetTerrain(5,5,7);
        battle.World.SetField(ai.Data.PersonId,8,200);
        battle.combat.ChangeMagic(ai.Data.PersonId,200);
        foreach (var spell in battle.strategies) spell.LearningLevels[ai.Data.ClassId] = 0;
        battle.strategies[7].LearningLevels[ai.Data.ClassId] = 1;
        battle.combat.RandomState = 1;
        var (_,target) = battle.PlanAndMove(ai);
        Check(target == caster && battle.PlannedStrategy == 7 &&
            battle.ExecutePlannedStrategy(ai,caster) is { Spell.Id: 7 },"AI chooses 潮汐 at four tiles on water");

        int person = enemies[0].Data.PersonId;
        battle.World.SetField(0,23,52);
        battle.World.SetField(0,24,9);
        battle.World.SetField(0,25,0);
        battle.combat.AwardStrategyExperience(person,0,[(0,false,false)]);
        Check(caster.EquipmentExperience(1) == 0,"a harmless strategy grants no armor experience");
        battle.combat.AwardStrategyExperience(person,0,[(0,false,true)]);
        Check(caster.EquipmentExperience(1) == 1,"strategy damage grants one point to level-nine armor");
        int previousWeapon = caster.EquipmentExperience(0);
        battle.World.SetField(0,26,79); // 轩辕宝鉴
        _ = battle.StartPhaseEffects().ToArray();
        Check(caster.EquipmentExperience(0) == previousWeapon+3,"the weapon book grants three at level nine");
        battle.World.SetField(0,26,80); // 天闻录
        _ = battle.StartPhaseEffects().ToArray();
        Check(caster.EquipmentExperience(1) == 4,"the armor book grants three at level nine");

        battle.World.SetField(0,22,0);
        int characterExperience = caster.Experience, characterLevel = caster.Level;
        battle.combat.SuppressCharacterExperience = true;
        Check(battle.combat.StrategyAward(0,2,[],false) == (0,1),"assistance suppresses the strategy's displayed character award");
        battle.combat.AwardStrategyExperience(0,2,[]);
        battle.combat.AwardDuel(0,100);
        battle.combat.AwardLevelFruit(0,100);
        Check(caster.Experience == characterExperience && caster.Level == characterLevel && caster.EquipmentExperience(0) == 1,
            "assistance blocks character growth without blocking weapon experience");
        battle.combat.SuppressCharacterExperience = false;

        foreach (bool commander in new[] { false,true })
        {
            var opening = battle.Setup with { BossId = commander ? person : 65535 };
            var combat = CombatEngine.Load(battle.Data,opening,battle.World.Tables,42);
            int expected = CombatEngine.DuelExperience(combat.Level(person)-combat.Level(0)) * (commander ? 2 : 1);
            int Progress() => combat.Level(0)*100+combat.Experience(0);
            int start = Progress();
            combat.LoseHealth(person,combat.Health(person)-1);
            combat.SetStatus(person,8);
            combat.Strike(0,person,0,0,1,0,allowCounter:false);
            Check(Progress() == start + expected,"physical kill experience for the configured commander");
            combat = CombatEngine.Load(battle.Data,opening,battle.World.Tables,42);
            combat.AwardStrategyExperience(0,0,[(person,true,true)]);
            Check(Progress() == start + expected,"strategy kill experience for the configured commander");
        }
    }
}
