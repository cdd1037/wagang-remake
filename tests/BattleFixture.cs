using Wagang.Original;
using Wagang.Rules;

internal static class BattleFixture
{
    internal static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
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
