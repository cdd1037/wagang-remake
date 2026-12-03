using System;
using System.Collections.Generic;

namespace Wagang.Rules;

internal readonly record struct OpeningShardDrops(int Heaven, int Earth, int Human);

internal static class OpeningDrops
{
    // wagan.wa 0x4dcb09 runs at player command exit, before the fallen units are removed.
    // random takes an exclusive upper bound.
    public static OpeningShardDrops Roll(IEnumerable<OpeningEventUnit> units, Func<int, int> random)
    {
        int points = 0;
        foreach (OpeningEventUnit unit in units)
            if (unit.Side is 2 or 3 && unit.OnMap && (unit.HitPoints & 0xffff) == 0)
                points += Points(unit.PersonId);

        // The native order is count points, then roll and choose a shard for each success.
        int[] drops = new int[3];
        for (int point = 0; point < points; point++)
            if (random(100) < 10)
                drops[random(drops.Length)]++;

        return new(drops[0], drops[1], drops[2]);
    }

    // Named officer overrides from the first matching entry at wagan.wa 0x4dcc40.
    private static int Points(int person) => person switch
    {
        0 => 0,
        17 or 27 or 32 or 33 or 34 or 100 or 101 or 204 or 208 => 10,
        19 or 35 or 41 or 42 or 43 or 44 or 46 or 48 or 54 or 107 or 136 or 142 or 178 or 187 or 188 or 189 => 8,
        40 or 50 or 57 or 58 or 68 or 84 or 86 or 91 or 108 or 122 or 205 or 207 => 6,
        >= 210 => 1,
        _ => 3
    };
}
