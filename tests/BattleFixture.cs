using Wagang.Original;
using Wagang.Rules;

internal static class BattleFixture
{
    internal static BattleSession StartBattle(string directory)
    {
        var battle = new BattleSession(directory);
        Play(battle,battle.Events.Introduction,0);
        return battle;
    }

    internal static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    internal static BattleStrategy SelectStrategy(BattleSession battle,BattleActor caster,int id)
    {
        var spell = battle.strategies[id];
        spell.LearningLevels[caster.Data.ClassId] = 1;
        battle.Select(caster);
        battle.PickDestination(caster.Position);
        var refusal = battle.SelectCommand(new(BattleCommandKind.Strategy,id));
        Check(refusal == null,$"select {spell.Name}: {refusal}");
        return spell;
    }

    internal static List<SceneStep> Play(BattleSession game, EexSection e, int answer)
    {
        int choice = 0;
        var steps = new List<SceneStep>();
        foreach (var step in game.Scene(e,() => choice))
        {
            steps.Add(step);
            if (step.Kind == SceneOp.Choice)
            {
                Check(choice == 0 && answer > 0,"unexpected or repeated choice");
                choice = answer;
            }
            else game.ApplyStep(step);
        }
        return steps;
    }
}
