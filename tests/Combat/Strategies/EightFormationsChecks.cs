using Wagang.Rules;
using static BattleFixture;

internal static class EightFormationsChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory);
        Check(!battle.strategies[38].FocusTargetBeforeCast &&
            battle.strategies[58..61].All(spell => !spell.FocusTargetBeforeCast) && battle.strategies[0].FocusTargetBeforeCast,
            "八阵图 and weather skip the pre-cast focus, ordinary fire magic focuses its target");
        var caster = battle.Actor(0);
        var foes = battle.Actors.Where(u => u.Data.Side >= 2 && u.Data.PersonId != battle.Setup.BossId).Take(2).ToArray();
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        caster.Presence = foes[0].Presence = foes[1].Presence = UnitPresence.OnMap;
        caster.Position = (5,5);
        foes[0].Position = (6,5);
        foes[1].Position = (6,6);
        battle.World.SetField(0,8,200);
        battle.combat.ChangeMagic(0,200);
        battle.combat.LoseHealth(foes[0].Data.PersonId,1);
        foes[1].Status = 0;
        SelectStrategy(battle,caster,38);
        // First target recovers to full, second target is confused. Neither outcome rolls damage.
        uint seed = 0, finalState;
        do
        {
            finalState = ++seed;
        } while (CombatEngine.ScriptRoll(ref finalState,8) != 7 || CombatEngine.ScriptRoll(ref finalState,8) != 1);
        battle.combat.RandomState = seed;
        Check(battle.ForecastAt(foes[0].Position)?.Amount > 0 && battle.combat.RandomState == seed,
            "八阵 forecast shows potential damage without drawing outcomes");
        int experience = 100*caster.Level+caster.Experience;
        int killExp = CombatEngine.DuelExperience(foes[0].Level-caster.Level);
        var cast = battle.UseCommand(foes[0].Position).Cast!;
        Check(cast.Impacts.Count == 2 && cast.Impacts[0].HealthChange == 1 && cast.Impacts[1].AppliedStatus == 8 &&
            foes[0].HP == foes[0].MaxHP-1 && foes[1].Status == 0 && battle.combat.RandomState == finalState,
            "八阵 records individual outcomes before settlement");
        battle.FinishCast(cast);
        Check(foes[0].HP == foes[0].MaxHP && foes[1].Status == 8 && battle.World.Memory.Variable(10) == 0 &&
            caster.Level*100+caster.Experience == experience+killExp,"八阵 healing grants original EXP without a defeat event");
    }
}
