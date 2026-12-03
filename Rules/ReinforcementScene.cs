using System;
using System.Collections.Generic;

namespace Wagang.Rules;

internal static class ReinforcementScene
{
    public static IEnumerable<SceneStep> Read(string directory, IReadOnlySet<int> flags,
        IReadOnlyList<OpeningEventUnit> units)
    {
        using var script = new SceneReader(directory);
        // The outer section tests flags 0x32 and 0x35 before the event dispatcher calls us.
        int[] cleanup = script.Words(0x6111, 0x53, 0x2c, 2, 4, 4, 4, 4, 3, 0x26);
        foreach (OpeningEventUnit unit in units)
            if (unit.OnMap && unit.Side == 2 && unit.X >= cleanup[2] && unit.X <= cleanup[4]
                && unit.Y >= cleanup[3] && unit.Y <= cleanup[5])
                yield return new(SceneOp.Retire, Person: unit.PersonId);

        if (flags.Contains(0x33))
        {
            int[] entry = script.Words(0x620a, 0x55, 0x40, 2, 4, 4, 4, 0x2b);
            yield return new(SceneOp.Revive, Person: entry[1], X: entry[3], Y: entry[4], Value: entry[5]);
        }

        int facing = flags.Contains(0x33) ? 0x622a : 0x6151;
        yield return Face(script, facing);
        yield return Face(script, facing + 0x1a);
        yield return Say(script, flags.Contains(0x33) ? 0x625e : 0x6185);
        yield return Face(script, flags.Contains(0x33) ? 0x62dc : 0x61de);
        yield return Face(script, 0x62f8);

        // Each reveal refers to a hidden enemy deployment entry in the S_00 roster.
        for (int index = 0; index < 8; index++)
        {
            int[] entry = script.Words(0x6320 + index * 0x10, 0x4c, 0x40, 2, 4);
            yield return new(SceneOp.Reveal, Person: entry[1]);
        }

        yield return Say(script, 0x63bd);
        yield return Move(script, 0x63f1);
        yield return Move(script, 0x6419);
        yield return Say(script, 0x6439);
        yield return Face(script, 0x64c7);
        yield return Face(script, 0x64e1);
        yield return Say(script, 0x64fb);
        yield return Say(script, 0x6863);
        yield return Say(script, 0x689a);
        yield return Retire(script, 0x6962);
        yield return Face(script, 0x6988);
        yield return Say(script, 0x69a2);
        yield return Face(script, 0x69d6);
        yield return Face(script, 0x69f0);
        yield return Say(script, 0x6a6d);
        yield return Say(script, 0x6b10);
        yield return Say(script, 0x6c5d);
        yield return new(SceneOp.Choice, Text: script.Text(0x6d48, 0x12));
    }

    public static IEnumerable<SceneStep> AfterChoice(string directory, int choice)
    {
        using var script = new SceneReader(directory);
        if (choice == script.Words(0x6d64, 0x13, 4)[0])
        {
            yield return ChangeVariable(script, 0x6d7f);
            yield return new(SceneOp.RestoreParty);
            yield return Say(script, 0x6d9b);
            yield return Face(script, 0x6e64);
            yield return Move(script, 0x6e86);
            yield return Say(script, 0x6ea6);
            yield return Retire(script, 0x6ec9);
            yield return Face(script, 0x6eef);
            yield return Say(script, 0x6f1b);
            yield return Say(script, 0x6f2e, 0x69);
            yield return new(SceneOp.ResultBonus);
            yield return Say(script, 0x794e, 0x69);
            yield return new(SceneOp.Spoils, Value: 0x7961);
            yield return Flag(script, 0x7987);
            yield return Flag(script, 0x7993);
            yield return Flag(script, 0x799f);
            yield return new(SceneOp.Victory);
            yield break;
        }

        if (choice != script.Words(0x79b1, 0x13, 4)[0])
            throw new ArgumentOutOfRangeException(nameof(choice));

        yield return ChangeVariable(script, 0x79bb);
        yield return Say(script, 0x79d5);
        yield return new(SceneOp.Reward, Value: script.Words(0x7b16, 0x3d, 0x17)[0]);
        yield return Face(script, 0x7b28);
        yield return Move(script, 0x7b4a);
        yield return Say(script, 0x7b6a);
        yield return Face(script, 0x7b85);
        yield return Retire(script, 0x7b9f);
        yield return Face(script, 0x7bc5);
        yield return Say(script, 0x7c54);

        yield return Say(script, 0x7cf0, 0x69);
        int initialLimit = script.Words(0x5d, 0x45, 0x26, 0x26, 4)[2];
        int[] limit = script.Words(0x7d09, 0x5d, 0x34, 4);
        yield return new(SceneOp.TurnLimit, Value: limit[0] == 1 ? initialLimit + limit[1] : limit[1]);
        yield return Say(script, 0x7d15, 0x69);
        yield return new(SceneOp.Conditions, Text: script.Text(0x7d2e, 0x19));
        yield return new(SceneOp.Goal, Text: script.Text(0x7d87, 0x1a));
        int[] goal = script.Words(0x7da2, 0x5b, 4, 4, 4, 4, 0x26);
        for (int x = goal[0]; x <= goal[2]; x++)
            for (int y = goal[1]; y <= goal[3]; y++)
                yield return new(SceneOp.Mark, X: x, Y: y);
        yield return new(SceneOp.FlashArea, Value: goal[4]);
        yield return new(SceneOp.Focus, Person: script.Words(0x7dc0, 0x5c, 2)[0]);
        yield return Flag(script, 0x7dc8);
    }

    private static SceneStep Say(SceneReader script, int offset, int opcode = 0x14) =>
        new(SceneOp.Say, Text: script.Text(offset, opcode));

    internal static SceneStep ChangeVariable(SceneReader script, int offset)
    {
        int[] args = script.Words(offset, 0x77, 0x51, 4, 0x53, 0x52, 4);
        if (args[0] != 2 || args[2] > 1 || args[3] != 0)
            throw new System.IO.InvalidDataException("首战变量增减指令格式不符。");
        return new(SceneOp.AddVariable, X: args[1], Value: args[2] == 0 ? args[4] : -args[4]);
    }

    private static SceneStep Face(SceneReader script, int offset)
    {
        int[] args = script.Words(offset, 0x4f, 2, 2, 0x2b);
        return new(SceneOp.Face, Person: args[0], X: args[2], Value: args[1] == 0xffff ? -1 : args[1]);
    }

    private static SceneStep Move(SceneReader script, int offset)
    {
        int[] args = script.Words(offset, 0x32, 0x40, 2, 4, 4, 4, 0x2b);
        return new(SceneOp.Move, Person: args[1], X: args[3], Y: args[4], Value: args[5]);
    }

    private static SceneStep Retire(SceneReader script, int offset) =>
        new(SceneOp.Retire, Person: script.Words(offset, 0x31, 0x2c, 2)[1]);

    private static SceneStep Flag(SceneReader script, int offset)
    {
        int[] args = script.Words(offset, 0x0b, 4, 0x27);
        return new(args[1] != 0 ? SceneOp.SetFlag : SceneOp.ClearFlag, Value: args[0]);
    }
}
