using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal enum BattlePhase { Player, Friend, Enemy }

internal readonly record struct EventUnit(int PersonId,int BattleId,int X,int Y,int Side,int HitPoints,UnitPresence Presence)
{
    public bool OnMap => Presence == UnitPresence.OnMap;
    public bool Active => OnMap && HitPoints > 0;
}

internal sealed class BattleScenario
{
    private readonly EexSection[] scripted;
    private readonly Dictionary<EexSection,((int,int) Cell,int Flag)> pickups = new();
    private readonly HashSet<EexSection> eliminationSections = new();
    public int PollCount => scripted.Length;
    public EexSection Introduction { get; }
    internal DeploymentScript? Deployment { get; }
    public EexSection AfterVictory { get; }
    public string VictoryConditions { get; }
    public string Goal { get; }

    private BattleScenario(EexScenario file)
    {
        var scenes = file.Scenes;
        if (scenes.Length != 3 || scenes[0].Length != 1 || scenes[2].Length != 1)
            throw new InvalidDataException($"{EexScenario.FileName(file.Number)} 的战场部署暂不支持。");
        Introduction = scenes[0][0];
        Deployment = DeploymentScript.Read(Introduction);
        AfterVictory = scenes[2][0];
        VictoryConditions = Introduction.Body.FirstOrDefault(i => i.Code == 0x19)?.Text ?? "";
        Goal = Introduction.Body.FirstOrDefault(i => i.Code == 0x1a)?.Text ?? "";
        scripted = scenes[1];
        foreach (var section in scripted)
        {
            if (TilePickup(section) is {} pickup) pickups.Add(section,pickup);
            if (section.Conditions.Any(i => i.Code == 0x42 || i.Code == 0x41 && i.Args is [2 or 5,0,2,0 or 1,..]) &&
                section.Body.Any(i => i.Code == 0x0d) && !section.Body.Any(i => i.Code == 0x0e))
                eliminationSections.Add(section);
        }
    }

    // A one-shot reward on a friendly tile. The body may branch on difficulty to grant more.
    private static ((int,int) Cell,int Flag)? TilePickup(EexSection section)
    {
        if (section.Conditions.Any(i => i.Code is not (2 or 5 or 0x25)) ||
            section.Body is not [.., { Code: 0x0b, Args: [var flag,1] }, { Code: 0 }]) return null;
        bool item = section.Body.Any(i => i.Code == 0x3d) &&
            section.Body.All(i => i.Code is 0 or 2 or 3 or 5 or 0x79 or 0x3d or 0x0b);
        bool materials = section.Body.Any(IsMaterialGrant) && section.Body.All(i =>
            i.Code is 0 or 2 or 3 or 5 or 0x0b or 0x69 or 0x6e or 0x79 || IsMaterialGrant(i) ||
            i is { Code: 0x58, Args: [2,1,..] } || i.Code == 0x76 && ReferenceEquals(i.JumpSection,section));
        if (!item && !materials) return null;
        var cells = section.Conditions.Where(i => i.Code == 0x25).ToArray();
        return cells is [{ Indirect: null, Args: [0x401,var x,var y] }] &&
            section.Conditions.Any(i => i.Code == 5 && i.FlagsOff!.Contains(flag)) ? ((x,y),flag) : null;
    }

    private static bool IsMaterialGrant(EexInstruction op) => op is { Code: 0x77, Args: [2,>= 3007 and <= 3010,0,0,> 0] };

    public static BattleScenario Load(string directory,int number = 1)
    {
        if ((number & 1) == 0) throw new InvalidDataException("战场入口需要 S 剧本。");
        var file = EexScenario.Load(directory,number);
        return new BattleScenario(file);
    }

    internal static BattleScenario LoadCampaign(string directory,int number)
    {
        var events = Load(directory,number);
        if (events.Deployment == null)
            throw new InvalidDataException($"{EexScenario.FileName(number)} 的部署需要动态执行开场剧本。");
        return events;
    }

    public EexSection? Check(BattleEventContext state) =>
        EexMachine.Select(scripted,test => state.Matches(test));

    internal int? PickupFlag(EexSection section,(int,int)? landing) =>
        pickups.TryGetValue(section,out var pickup) && pickup.Cell == landing ? pickup.Flag : null;

    internal IEnumerable<EexSection> UnlockedByPickup(BattleEventContext state,int flag) =>
        scripted.Where(s => s.Conditions.All(i => i.Code is 2 or 5) &&
            s.Conditions.Any(i => i.Code == 5 && i.Args.Contains(flag)) &&
            s.Conditions.All(i => state.Matches(i)));

    // S_11 can either end the battle or announce a new objective after the same clear.
    // Follow only leading flag tests and their ELSE blocks, without executing any script.
    private static bool EndsInSceneChange(EexInstruction[] body,IReadOnlySet<int> flags)
    {
        int start = 0, end = body.Length;
        while (end-start >= 2)
        {
            if (body[end-2].Code == 0x0d && body[end-1].Code == 0) return true;
            var guard = body[start];
            if (guard.Code != 5 || guard.SkipTo <= start || guard.SkipTo >= end) return false;
            if (!guard.Args.All(flags.Contains) || guard.FlagsOff!.Any(flags.Contains))
            {
                start = guard.SkipTo;
                guard = body[start];
                if (guard.Code != 3 || guard.SkipTo <= start || guard.SkipTo >= end) return false;
            }
            start++;
            end = guard.SkipTo;
        }
        return false;
    }

    internal EexSection? Check(BattleEventContext state,(int,int)? landing,HashSet<EexSection> unlocked)
    {
        var selected = Check(state);
        if (selected == null || (landing == null && unlocked.Count == 0) || !eliminationSections.Contains(selected) ||
            !EndsInSceneChange(selected.Body,state.Flags))
            return selected;
        // Only recheck pure position/flag headers. Other events retain their original priority and side effects.
        return scripted.LastOrDefault(s => (PickupFlag(s,landing).HasValue || unlocked.Contains(s)) &&
            s.Conditions.All(i => state.Matches(i))) ?? selected;
    }
}
