using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed record BattleDeployment(EexSection Layout,byte[] EntryFlags);

internal sealed class DeploymentScript
{
    private readonly EexSection prefix;
    private readonly int[] flagIds;
    private BattleDeployment? cached;

    private DeploymentScript(EexSection prefix,int[] flagIds)
    {
        this.prefix = prefix;
        this.flagIds = flagIds;
    }

    internal static DeploymentScript? Read(EexSection intro)
    {
        int end = Array.FindLastIndex(intro.Body,i => OpeningBattle.IsDeployment(i.Code));
        if (end < 0) return null;
        if (Array.FindIndex(intro.Body,0,end+1,i => i.Code == 0x76) < 0 && OpeningBattle.CanReadDeployment(intro))
            return new DeploymentScript(intro,[]) { cached = new(intro,[]) };

        if (intro.Body[end].Code != 0x27) return null;
        var prefix = intro with { Body = intro.Body[..(end+1)] };
        for (int k = 0; k < prefix.Body.Length; k++)
        {
            var op = prefix.Body[k];
            if (op.Indirect != null) return null;
            if (op.Code == 0x76)
            {
                if (!ReferenceEquals(op.JumpSection,intro) || op.JumpTo <= k || op.JumpTo > end) return null;
                // The full introduction is still used for playback. Keep this pass inside the deployment.
                prefix.Body[k] = op with { JumpSection = prefix };
            }
            else if (!OpeningBattle.IsDeployment(op.Code) && op.Code is not (0 or 2 or 3 or 5 or 0x0a or 0x0b or 0x44))
                return null;
        }

        // Only persistent flags cross the battlefield boundary. Playback starts with local flags clear.
        var flags = prefix.Body.Where(i => i.Code == 5).SelectMany(i => i.Args.Concat(i.FlagsOff!))
            .Where(id => id >= 256).Distinct().Order().ToArray();
        return new DeploymentScript(prefix,flags);
    }

    internal BattleDeployment? Select(IReadOnlySet<int>? flags = null)
    {
        if (cached != null)
        {
            bool same = true;
            for (int k = 0; k < flagIds.Length && same; k++)
                same = (flags?.Contains(flagIds[k]) == true) == (cached.EntryFlags[k] != 0);
            if (same) return cached;
        }
        return Resolve(Array.ConvertAll(flagIds,id => (byte)(flags?.Contains(id) == true ? 1 : 0)));
    }

    internal BattleDeployment Restore(BinaryReader reader)
    {
        var states = reader.ReadBytes(flagIds.Length);
        if (states.Length != flagIds.Length || states.Any(value => value > 1))
            throw new InvalidDataException("存档的入场旗标无效。");
        if (cached != null && states.AsSpan().SequenceEqual(cached.EntryFlags)) return cached;
        return Resolve(states) ?? throw new InvalidDataException("存档的入场旗标无法生成战场部署。");
    }

    private BattleDeployment? Resolve(byte[] states)
    {
        var flags = new HashSet<int>();
        for (int k = 0; k < states.Length; k++)
            if (states[k] != 0) flags.Add(flagIds[k]);
        var selected = new List<EexInstruction>();
        foreach (var op in EexMachine.Run(prefix,null,i => i.Args.All(flags.Contains) && !i.FlagsOff!.Any(flags.Contains)))
        {
            if (op.Code == 0x0a) flags.RemoveWhere(id => id < 256);
            else if (op.Code == 0x0b)
            {
                if (op.Args[1] == 0) flags.Remove(op.Args[0]);
                else flags.Add(op.Args[0]);
            }
            else if (OpeningBattle.IsDeployment(op.Code)) selected.Add(op);
        }
        var layout = prefix with { Body = selected.ToArray() };
        return cached = OpeningBattle.CanReadDeployment(layout) ? new(layout,states) : null;
    }
}
