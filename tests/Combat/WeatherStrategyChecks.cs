using Wagang.Rules;
using static BattleFixture;

internal static class WeatherStrategyChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory);
        var caster = battle.Actor(0);
        caster.Presence = UnitPresence.OnMap;
        battle.World.SetField(0,8,200);
        battle.combat.ChangeMagic(0,200);
        battle.World.SetField(0,23,51); // 节约 MP halves the actual cost.

        void Cast(int id,WeatherChange expected)
        {
            var spell = battle.strategies[id];
            spell.LearningLevels[caster.Data.ClassId] = 1;
            caster.Acted = false;
            battle.Select(caster);
            battle.PickDestination(caster.Position);
            int shown = battle.WeatherKind, mp = caster.MP, exp = caster.Experience, weapon = caster.EquipmentExperience(0);
            uint seed = battle.combat.RandomState;
            Check(battle.SelectCommand(new(BattleCommandKind.Strategy,id)) == null,"select "+spell.Name);
            var cast = battle.UseCommand(caster.Position).Cast!;
            Check(cast.Weather == expected && cast.Impacts.Count == 0 && battle.combat.RandomState == seed &&
                battle.WeatherKind == shown && caster.MP == mp,"weather cast waits for presentation without a hit roll");
            if (expected.Changed) CombatEngine.ScriptRoll(ref seed,8);
            battle.FinishCast(cast);
            battle.FinishCast(cast);
            battle.FinishPlayerAction();
            Check(battle.WeatherKind == expected.Kind && battle.combat.RandomState == seed &&
                caster.MP == mp-spell.Mp/2 && caster.Experience == exp+20 && caster.EquipmentExperience(0) == weapon+3 &&
                caster.Acted,"weather strategy settles once, including when the level already matches");
        }

        Cast(60,new(1,1,false)); // S_00 starts at the first cloudy level of climate 2.
        Cast(58,new(5,3,true));
        battle.combat.RandomState = 0;
        for (int i = 0; i < 3; i++) battle.AdvancePhase(); // From storm level 5 to storm level 4.
        string save = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
        try
        {
            var checkpoint = (battle.combat.RandomState,caster.MP,caster.Experience,caster.EquipmentExperience(0));
            battle.Save(save);
            battle = CampaignSession.FromSave(directory,save);
            caster = battle.Actor(0);
            Check(battle.WeatherKind == 3 &&
                (battle.combat.RandomState,caster.MP,caster.Experience,caster.EquipmentExperience(0)) == checkpoint,"storm checkpoint");
            Cast(58,new(5,3,true)); // Equal displayed weather, distinct saved level.
            Cast(59,new(0,0,true));
        }
        finally { File.Delete(save); }

        battle.World.SetField(0,26,84); // 六军镜·权谋, together with 节约 MP.
        battle.World.SetField(0,19,0); // Isolate MP payments from the next level's MP growth.
        var weatherSpell = battle.strategies[60];
        weatherSpell.LearningLevels[caster.Data.ClassId] = 1;
        for (int i = 0; i < 2; i++)
        {
            caster.Acted = false;
            battle.Select(caster);
            battle.PickDestination(caster.Position);
            int mp = caster.MP, firstCost = battle.StrategyCost(caster,weatherSpell,caster.Position);
            void CastWeather()
            {
                Check(battle.SelectCommand(new(BattleCommandKind.Strategy,60)) == null,"select consecutive weather spell");
                battle.FinishCast(battle.UseCommand(caster.Position).Cast!);
            }
            CastWeather();
            Check(battle.Input == PlayerInput.RepeatStrategy && !caster.Acted && caster.MP == mp-firstCost &&
                battle.BaseStrategyCost(weatherSpell) == 2*weatherSpell.Mp,"first cast opens the second list after normal payment");
            Check(battle.SelectCommand(new(BattleCommandKind.Strategy,60)) == null,"pick a second spell");
            battle.Cancel();
            Check(battle.Input == PlayerInput.RepeatStrategy,"cancelling target selection retains the second cast");
            if (i == 0) CastWeather();
            else Check(battle.CancelStrategyList(),"cancelling the second list spends the action");
            battle.FinishPlayerAction();
            Check(caster.Acted && caster.MP == mp-firstCost-(i == 0 ? weatherSpell.Mp : 0) &&
                battle.BaseStrategyCost(weatherSpell) == weatherSpell.Mp,"second cast or cancellation closes the command");
        }
    }
}
