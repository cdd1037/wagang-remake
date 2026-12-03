using System.Collections.Generic;

namespace Wagang.Rules;

internal static class AmbushScene
{
    private const int Hero = 0;
    private const int MaShumou = 59;
    private const int GaoTansheng = 116;

    public static IEnumerable<SceneStep> Ambush(string directory, IReadOnlySet<int> flags,
        IReadOnlyList<OpeningEventUnit> units)
    {
        using var script = new SceneReader(directory);
        foreach (SceneStep step in TurnToward(units, MaShumou, GaoTansheng))
            yield return step;
        yield return Dialogue(script, 0x7e5a, MaShumou);
        foreach (SceneStep step in TurnToward(units, GaoTansheng, MaShumou))
            yield return step;
        yield return Dialogue(script, 0x7ec5, GaoTansheng);
        // The intervening turn toward person 300 has no target in this deployment.
        yield return Dialogue(script, 0x7f04, GaoTansheng);
        yield return new(SceneOp.Reveal, Person: script.Words(0x7f3e, 0x4c, 0x40, 2, 4)[1]);
        yield return new(SceneOp.Reveal, Person: script.Words(0x7f4e, 0x4c, 0x40, 2, 4)[1]);
        foreach (SceneStep step in TurnToward(units, GaoTansheng, MaShumou))
            yield return step;
        yield return new(SceneOp.SetAi, Person: GaoTansheng, Value: 1);
        yield return new(SceneOp.SetFlag, Value: 30);
        yield return Dialogue(script, 0x7fd3, Hero);
        yield return Dialogue(script, 0x7ff0, MaShumou);
        foreach (SceneStep step in TurnToward(units, MaShumou, Hero))
            yield return step;
        yield return Dialogue(script, 0x8036, MaShumou);
    }

    public static IEnumerable<SceneStep> EscapeOrder(string directory, IReadOnlySet<int> flags,
        IReadOnlyList<OpeningEventUnit> units)
    {
        using var script = new SceneReader(directory);
        yield return Dialogue(script, 0x8338, MaShumou);
        foreach (SceneStep step in TurnToward(units, Hero, MaShumou))
            yield return step;
        yield return Dialogue(script, 0x839e, Hero);
        // Script AI 6 maps to movement-only AI (runtime mode 4).
        yield return new(SceneOp.SetAi, Person: MaShumou, X: 19, Y: 0, Value: 4);
        yield return new(SceneOp.SetFlag, Value: 6);
    }

    private static IEnumerable<SceneStep> TurnToward(IReadOnlyList<OpeningEventUnit> units, int person, int target)
    {
        if (FindOnMap(units, person) is not { } actor || FindOnMap(units, target) is null)
            yield break;

        yield return new(SceneOp.Focus, Person: person, X: actor.X, Y: actor.Y);
        yield return new(SceneOp.Face, Person: person, Value: target);
    }

    private static OpeningEventUnit? FindOnMap(IReadOnlyList<OpeningEventUnit> units, int person)
    {
        foreach (OpeningEventUnit unit in units)
            if (unit.OnMap && unit.PersonId == person)
                return unit;
        return null;
    }

    private static SceneStep Dialogue(SceneReader script, int offset, int person) =>
        new(SceneOp.Say, Person: person, Text: script.Text(offset, 0x14));
}
