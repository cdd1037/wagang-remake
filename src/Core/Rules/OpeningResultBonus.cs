using System;

namespace Wagang.Rules;

internal readonly record struct OpeningResultBonus(int Stat, int Amount)
{
    // Selection from the surviving player slots precedes this roll in S_00.wagan.
    // random takes an exclusive upper bound.
    public static OpeningResultBonus Roll(int classId, Func<int, int> random, bool eligible)
    {
        if (!eligible)
            return new(-1, 0);

        // The original omits attack for class 44 and classes 27 through 32.
        // It rolls each remaining probability only when the preceding one fails.
        if (classId != 44 && classId is not (>= 27 and <= 32) && random(100) < 20)
            return new(0, 3);
        if (random(100) < 25)
            return new(1, 3);
        if (random(100) < 33)
            return new(2, 3);
        return new(random(100) < 50 ? 3 : 4, 3);
    }
}
