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
}
