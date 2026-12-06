using System;
using System.Collections.Generic;

namespace Wagang.Original;

internal static class ScenarioCorrections
{
    // S_40 writes the optional positions selectively even when R_40 sends more people.
    // Use the remaining positions from S_40's complete formation. The original
    // can instead reuse an unrelated coordinate left by the previous battle.
    private static readonly (int X,int Y)[] S40OptionalPositions = [(30,23),(35,23),(34,30)];

    internal static void CompletePlayerDeployment(int scenarioNumber,int mapId,int playerCount,Dictionary<int,int[]> positions)
    {
        if (scenarioNumber != 81 || mapId != 40 || positions.Count >= playerCount ||
            positions.GetValueOrDefault(11) is not [11,34,22,0,0]) return;

        var occupied = new HashSet<(int,int)>();
        foreach (var entry in positions.Values) occupied.Add((entry[1],entry[2]));

        int slot = positions.Count;
        foreach (var (x,y) in S40OptionalPositions)
        {
            if (slot == playerCount) break;
            if (!occupied.Add((x,y))) continue;
            positions.Add(slot,[slot,x,y,0,0]);
            slot++;
        }
    }

    internal static void ApplyScriptPatches(int scenarioNumber,EexSection[][] scenes)
    {
        if ((scenarioNumber & 1) == 0) FixStoryDuelEndurance(scenes);
        if (scenes.Length < 2) return;
        switch (scenarioNumber)
        {
            case 9: SeparateS04Retreats(scenes[1]); break;
            case 31: FixS15Radiation(scenes[1]); break;
            case 33: FixS16PerfectVictory(scenes[1]); break;
            case 73 when scenes[0].Length == 1: FixS36JiangSong(scenes[0][0]); break;
            case 89: FixS44Cymbals(scenes[1]); break;
        }
    }

    private static void FixStoryDuelEndurance(EexSection[][] scenes)
    {
        foreach (var scene in scenes)
        foreach (var section in scene)
        {
            var body = section.Body;
            for (int index = 0; index < body.Length; index++)
            {
                if (body[index] is not { Code: 2, Text: "我方双层血格", SkipTo: var end } ||
                    end <= index || !HasLegacyEnduranceChecks(body,index+1,end)) continue;

                // The same gates decide both how many cells appear and where to place each cell.
                for (int branch = index+1; branch < end; branch++)
                {
                    var op = body[branch];
                    if (op.Code != 5) continue;
                    var required = op.Args is [var on] && UpdatedEnduranceFlag(on) is int newOn ? [newOn] : op.Args;
                    var excluded = op.FlagsOff is [var off] && UpdatedEnduranceFlag(off) is int newOff ? [newOff] : op.FlagsOff;
                    if (required != op.Args || excluded != op.FlagsOff)
                        body[branch] = op with { Args = required, FlagsOff = excluded };
                }
                index = end-1;
            }
        }
    }

    private static bool HasLegacyEnduranceChecks(EexInstruction[] body,int index,int end)
    {
        ReadOnlySpan<int> legacyFlags = [1250,1240,1230,1220,1210];
        foreach (int flag in legacyFlags)
        {
            if (index >= end || body[index] is not { Code: 5, Args: [var required], FlagsOff: [], SkipTo: var next } ||
                required != flag || next <= index) return false;
            index = next;
        }
        return index < end && body[index] is { Code: 5, Args: [], FlagsOff: [1210], SkipTo: var last } && last == end-1;
    }

    private static int? UpdatedEnduranceFlag(int flag) => flag switch
    {
        1220 => 1225, 1230 => 1240, 1240 => 1260, 1250 => 1280, _ => null
    };

    private static void FixS15Radiation(EexSection[] events)
    {
        foreach (var section in events)
        {
            if (section.Title is not ("核辐射" or "水辐射" or "核水辐射刷新")) continue;
            for (int index = 0; index < section.Body.Length; index++)
            {
                var op = section.Body[index];
                if (op.Code != 0x78 || op.Indirect != null) continue;
                if ((section.Title == "核辐射" && op.Args is [110,1,1,7]) ||
                    (section.Title == "水辐射" && op.Args is [111,1,1,8]))
                {
                    // Assign the computed base via the attribute setter, which also caps current HP/MP.
                    section.Body[index] = new(op.Offset,0x38,[1,op.Args[3]-2,0,0xfffe-op.Args[0]],Indirect:[3]);
                }
                else if (section.Title == "核水辐射刷新" && (op.Args is [110,1,1,33] or [111,1,1,34]))
                {
                    // The release script writes the bare base back over equipment bonuses on the next turn.
                    section.Body[index] = new(op.Offset,0x10,[]);
                }
            }
        }
    }

    private static void FixS16PerfectVictory(EexSection[] events)
    {
        var victory = Array.Find(events,s => s.Title == "战斗胜利（完胜）");
        if (victory == null) return;
        int index = Array.FindIndex(victory.Conditions,i => i is { Offset: 0x1cc2a, Code: 0x42 });
        if (index < 0) return;

        // A cleared wave can bring in fresh troops. Count enemies still on the map,
        // just as the reinforcement sections do, before granting perfect victory.
        victory.Conditions[index] = new(0x1cc2a,0x41,[5,0,2,0,0,0,0,0]);
    }

    private static void SeparateS04Retreats(EexSection[] events)
    {
        var retreat = Array.Find(events,s => s.Title == "鲁明星撤退确认");
        if (retreat == null) return;
        int check = Array.FindIndex(retreat.Conditions,i => i is { Offset: 0xb051, Code: 5, FlagsOff: [62] });
        int set = Array.FindIndex(retreat.Body,i => i is { Offset: 0xb061, Code: 0x0b, Args: [62,1] });
        if (check < 0 || set < 0) return;

        // S_04 uses 62 for both retreats and does not use the local flag 63.
        retreat.Conditions[check] = retreat.Conditions[check] with { FlagsOff = [63] };
        retreat.Body[set] = retreat.Body[set] with { Args = [63,1] };
    }

    private static void FixS36JiangSong(EexSection opening)
    {
        var body = opening.Body;
        int low = Array.FindIndex(body,i => i is { Offset: 0x8e1c, Code: 0x79, Args: [4,0,2,0,20] });
        if (low >= 0 && low+6 < body.Length && body[low+2] is { Code: 0 } exit &&
            body[low+3] is { Offset: 0x8e56, Code: 0x79, Args: [4,0,2,0,40] } middle && middle.SkipTo == low+6)
        {
            // After setting class 6, skip the separate check that would overwrite it with 7.
            body[low+2] = new(exit.Offset,0x76,[body[middle.SkipTo].Offset-exit.Offset-8])
                { JumpSection = opening, JumpTo = middle.SkipTo };
        }

        int gear = Array.FindIndex(body,i => i is { Offset: 0x8ede, Code: 0x48, Args: [14,0,0,7,0,1] });
        if (gear >= 0) body[gear] = body[gear] with { IssueGuestEquipment = true };
    }

    private static void FixS44Cymbals(EexSection[] events)
    {
        foreach (var section in events)
        {
            if (!section.Title.StartsWith("血手飞钹（",StringComparison.Ordinal)) continue;
            var body = section.Body;
            for (int flash = 6; flash+5 < body.Length; flash++)
            {
                if (body[flash] is not { Code: 0x5b, Args: [14,16,22,14,1] } ||
                    body[flash-5] is not { Code: 0x1f, Args: [18,10] } ||
                    body[flash-1] is not { Code: 0x6b, Args: [18,10,104,1] }) continue;

                // The fallback has no occupancy check. Both variants share the same effects.
                var chance = body[flash-6];
                bool counted = flash >= 7 && chance is { Code: 0x6e, Args: [50] } &&
                    body[flash-7] is { Code: 0x41, Args: [4,3,0,1,14,6,22,14] } count && count.SkipTo > flash+5;
                if (!counted && chance is not { Code: 0x6e, Args: [100] }) continue;
                if (!HasCymbalDebuffs(body.AsSpan(flash+1,5))) continue;

                // Keep the authored Y=16 edge and use the same ordered area for targeting and playback.
                if (counted) body[flash-7] = body[flash-7] with { Args = [4,3,0,1,14,14,22,16] };
                body[flash-5] = body[flash-5] with { Args = [18,15] };
                body[flash-1] = body[flash-1] with { Args = [18,15,104,1] };
                body[flash] = body[flash] with { Args = [14,14,22,16,1] };
                for (int stat = 0; stat < 5; stat++)
                {
                    int index = flash+1+stat;
                    body[index] = body[index] with { Args = [2,65535,0,14,14,22,16,4,stat,0,65535,0,0] };
                }
            }
        }
    }

    private static bool HasCymbalDebuffs(ReadOnlySpan<EexInstruction> effects)
    {
        for (int stat = 0; stat < effects.Length; stat++)
            if (effects[stat] is not { Code: 0x4d, Args: [2,65535,0,14,16,22,14,4,var targetStat,0,65535,0,0] } ||
                targetStat != stat) return false;
        return true;
    }
}
