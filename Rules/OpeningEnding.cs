using System.Collections.Generic;

namespace Wagang.Rules;

internal static class OpeningEnding
{
    public static IEnumerable<SceneStep> Breakthrough(string directory, int choice)
    {
        using var script = new SceneReader(directory);
        if (choice == 0)
        {
            yield return new(SceneOp.SetFlag, Value: script.Words(0x5d4f,0x0b,4)[0]);
            yield return new(SceneOp.Say, Text: script.Text(0x5daa,0x14));
            yield return new(SceneOp.Choice, Text: script.Text(0x5e6c,0x12));
        }
        else if (choice == 1) yield return new(SceneOp.Say, Text: script.Text(0x5e92,0x14));
        else
        {
            yield return new(SceneOp.Say, Text: script.Text(0x5f33,0x14));
            yield return new(SceneOp.Face, Person: 0, Value: 42);
            yield return new(SceneOp.Say, Text: script.Text(0x5fa7,0x14));
            yield return new(SceneOp.Say, Text: script.Text(0x6066,0x69));
            yield return new(SceneOp.TurnLimit, Value: 25 + script.Words(0x607f,0x5d,0x34,4)[1]);
            yield return new(SceneOp.Conditions, Text: script.Text(0x608b,0x19));
        }
    }

    public static IEnumerable<SceneStep> Victory(string directory, bool escaped, int turn, IReadOnlySet<int> flags)
    {
        using var script = new SceneReader(directory);
        if (!escaped)
        {
            yield return new(SceneOp.Say, Text: script.Text(0xb019,0x14));
            yield return new(SceneOp.Retire, Person: -1);
            yield return new(SceneOp.SetFlag, Value: 55);
            yield return new(SceneOp.Chronicle, Text: script.Text(0xb0af,0x16));
        }
        yield return new(SceneOp.RestoreParty);
        yield return new(SceneOp.Say, Text: script.Text(escaped ? 0xb15e : 0xbcfe,0x14));
        if (escaped) yield return new(SceneOp.Retire, Person: 0);
        yield return new(SceneOp.Say, Text: script.Text(escaped ? 0xb1a5 : 0xbd4f,0x69));
        yield return new(SceneOp.ResultBonus);
        yield return new(SceneOp.Say, Text: script.Text(escaped ? 0xbbc5 : 0xc76f,0x69));
        bool early = turn < script.Words(0xbbda,0x3f,4)[0];
        if (escaped && early) yield return new(SceneOp.Chronicle, Text: script.Text(0xbc4b,0x16));
        if ((!escaped || early) && flags.Contains(56) && flags.Contains(57))
            yield return new(SceneOp.SetFlag, Value: 714);
        yield return new(SceneOp.Spoils, Value: escaped ? (early ? 0xbc69 : 0xbbe8) : 0xc782);
        yield return new(SceneOp.SetFlag, Value: 0);
        yield return new(SceneOp.SetFlag, Value: 600);
        yield return new(SceneOp.SetFlag, Value: 702);
        yield return new(SceneOp.Victory);
    }
}
