using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed record ScriptCheckpoint(int Turn, OpeningPhase Phase, IReadOnlyList<OpeningEventUnit> Units,
    IReadOnlySet<int> Flags, int Leader, int TurnLimit)
{
    private static bool Compare(int value, int threshold, int mode) => mode switch
    {
        0 => value >= threshold, 1 => value < threshold, _ => value == threshold
    };

    private IEnumerable<OpeningEventUnit> Select(int person) => Units.Where(u => u.Active && (person switch
    {
        0x400 => true, 0x401 => u.Side < 2, 0x402 => u.Side >= 2, _ => u.PersonId == person
    }));

    internal static bool SideMatches(int side, int selector) => selector switch
    {
        4 => side < 2, 5 => side >= 2, 6 or 0xffff => true, _ => side == selector
    };

    internal bool Matches(EexInstruction test, int choice = 0)
    {
        int[] a = test.Args;
        return test.Code switch
        {
            2 => true,
            5 => a.All(Flags.Contains) && !test.FlagsOff!.Any(Flags.Contains),
            0x13 => a[0] == choice,
            0x25 => Select(a[0]).Any(u => u.X == a[1] && u.Y == a[2]),
            0x26 => Select(a[0]).Any(u => u.X >= Math.Min(a[1],a[3]) && u.X <= Math.Max(a[1],a[3])
                && u.Y >= Math.Min(a[2],a[4]) && u.Y <= Math.Max(a[2],a[4])),
            0x2e when a[2] == 1 => Select(a[0]).Any(u => Select(a[1]).Any(v => u.PersonId != v.PersonId
                && Math.Abs(u.X-v.X) <= 1 && Math.Abs(u.Y-v.Y) <= 1)),
            0x36 when a[1] == 7 => Units.Any(u => u.PersonId == a[0] && Compare(u.HitPoints,a[2],a[3])),
            0x43 => Turn > TurnLimit || !Units.Any(u => u.PersonId == Leader && u.Active),
            0x42 => !Units.Any(u => u.OnMap && u.Side >= 2),
            0x3f => Compare(Turn,a[0],a[1]),
            0x40 => (int)Phase == a[0],
            0x41 => Compare(Units.Count(u => u.OnMap && SideMatches(u.Side,a[0]) &&
                (a[3] != 1 || (u.X >= a[4] && u.Y >= a[5] && u.X <= a[6] && u.Y <= a[7]))),a[1],a[2]),
            _ => throw BattleScript.Unsupported(test)
        };
    }
}

internal static class BattleScript
{
    internal static InvalidDataException Unsupported(EexInstruction i) =>
        new($"未支持的 EEX 指令或参数 0x{i.Code:X2}（0x{i.Offset:X}）。");

    internal static IEnumerable<SceneStep> Run(EexSection section, BattleSession battle, Func<int> choice)
    {
        int[] duelists = [];
        int winner = -1;
        for (int pc = 0; pc < section.Body.Length;)
        {
            var i = section.Body[pc++];
            if (i.SkipTo >= 0)
            {
                if (!battle.Checkpoint().Matches(i,choice())) pc = i.SkipTo;
                continue;
            }
            if (i.JumpTo >= 0) { pc = i.JumpTo; continue; }
            var a = i.Args;
            switch (i.Code)
            {
                // OpeningBattle consumed the deployment and map records when creating the roster.
                case 0x44: case 0x45: case 0x46: case 0x47: case 0x48: case 0x4a: case 0x4b:
                case 0x27: case 0x1c: case 0x08: case EexSection.OpeningVariables:
                    break;
                case 0x5a: yield return new(SceneOp.BattleStart); break;
                case 0x4d when a[0] == 0 && a[9] == 0xffff && a[12] == 0:
                    yield return new(SceneOp.StageDamage,Person:a[1],X:a[10],Value:a[11]);
                    break;
                case 0x68:
                    duelists = battle.Actor(a[0]).Data.Side < 2 ? [a[1],a[0]] : [a[0],a[1]];
                    winner = -1;
                    yield return new(SceneOp.DuelSetup,duelists[0],duelists[1],Value:a[2]);
                    break;
                case 0x60: case 0x63:
                    yield return new(i.Code == 0x60 ? SceneOp.DuelEnter : SceneOp.DuelSpeech,
                        Person:duelists[a[0]],X:a[0],Value:a[2],Text:i.Text);
                    break;
                case 0x61: yield return new(SceneOp.DuelStart); break;
                case 0x64: yield return new(SceneOp.DuelAction,X:a[0],Value:a[1]); break;
                case 0x66 when a[1] == 1: yield return new(SceneOp.DuelDash,X:a[0],Value:a[2]); break;
                case 0x62:
                    winner = a[0];
                    yield return new(SceneOp.DuelWin,Person:duelists[winner],X:winner);
                    break;
                case 0x5f:
                    int award = winner == 1 && battle.Actor(duelists[1]).Data.PlayerControlled
                        ? OpeningCombat.DuelExperience(battle.Actor(duelists[0]).Level-battle.Actor(duelists[1]).Level) : 0;
                    yield return new(SceneOp.DuelClose,Person:duelists[1],X:duelists[0],Value:award);
                    break;
                case 0x0e: yield return new(SceneOp.Defeat); yield break;
                case 0x23: yield return new(SceneOp.Sound,Person:a[0],Value:a[1]); break;
                case 0x58 when a[0] == 2:
                    yield return new(SceneOp.TreasureMark,X:a[3],Y:a[4],Value:a[1]); break;
                case 0x0c: yield break;
                case 0x0d:
                    foreach (var outro in Run(battle.Events.AfterVictory,battle,choice)) yield return outro;
                    yield return new(SceneOp.Victory);
                    yield break;
                case 0x1d: yield return new(SceneOp.FadeToBlack); break;
                case 0x09: yield return new(SceneOp.Delay,Value:a[0]); break;
                case 0x0b: yield return new(a[1] == 0 ? SceneOp.ClearFlag : SceneOp.SetFlag,Value:a[0]); break;
                case 0x12: yield return new(SceneOp.Choice,Text:i.Text); break;
                case 0x14: case 0x69: yield return new(SceneOp.Say,Text:i.Text); break;
                case 0x16: yield return new(SceneOp.Chronicle,Text:i.Text); break;
                case 0x19: yield return new(SceneOp.Conditions,Text:i.Text); break;
                case 0x1a: yield return new(SceneOp.Goal,Text:i.Text); break;
                case 0x24: yield return new(SceneOp.Music,Value:a[0]); break;
                case 0x31 when a[0] == 0:
                case 0x53 when a[0] == 0:
                    yield return new(SceneOp.Retire,Person:a[1],Value:i.Code == 0x31 ? 1 : a[7] == 1 ? 2 : 0);
                    break;
                case 0x53 when a[0] == 1:
                    var departing = battle.EventUnits().Where(u => u.OnMap && ScriptCheckpoint.SideMatches(u.Side,a[6])
                        && u.X >= a[2] && u.X <= a[4] && u.Y >= a[3] && u.Y <= a[5]);
                    foreach (var unit in departing.OrderBy(u => u.Y).ThenBy(u => u.X))
                        yield return new(SceneOp.Retire,Person:unit.PersonId,Value:a[7] is 0 or 0xffff ? 0 : 1);
                    break;
                case 0x32 when a[0] == 0:
                case 0x55 when a[0] == 0:
                    yield return new(i.Code == 0x55 ? SceneOp.Revive : SceneOp.Move,a[1],a[3],a[4],a[5]);
                    break;
                case 0x3d: yield return new(SceneOp.Reward,Person:a[3],Value:a[0]); break;
                case 0x49: break; // The 0x59 reward screen has already closed.
                case 0x4c when a[0] == 0: yield return new(SceneOp.Reveal,Person:a[1]); break;
                case 0x4e when a[0] is 0 or 0xffff && a[7] is 1 or 6:
                    yield return new(SceneOp.SetAi,a[1],a[7] == 6 ? a[9] : -1,a[7] == 6 ? a[10] : -1,
                        Wagang.Original.OpeningBattle.AiModes[a[7]]);
                    break;
                case 0x4f:
                    if (battle.AtPerson(a[0]) is not {} source) break;
                    int facing = a[2] & 3;
                    if (a[1] != 0xffff)
                    {
                        if (battle.AtPerson(a[1]) is not {} target) break;
                        int dx = target.Position.X-source.Position.X, dy = target.Position.Y-source.Position.Y;
                        facing = Math.Abs(dx) >= Math.Abs(dy) ? (dx < 0 ? 3 : 1) : (dy < 0 ? 0 : 2);
                        if (a[3] == 1) facing = (facing+2)%4;
                    }
                    if (source.Facing == facing) break;
                    if (a[4] != 0)
                    {
                        yield return new(SceneOp.Focus,Person:a[0]);
                        yield return new(SceneOp.Delay,Value:4);
                    }
                    yield return new(SceneOp.Face,Person:a[0],X:facing,Value:-1);
                    if (a[5] != 0) yield return new(SceneOp.Delay,Value:4);
                    break;
                case 0x50:
                    yield return new(SceneOp.Action,a[0],a[2],a[3],a[1]);
                    break;
                case 0x51: yield return new(SceneOp.RestoreParty); break;
                case 0x59: yield return new(SceneOp.Spoils,Value:a[0],Items:[a[1],a[3],a[5]]); break;
                case 0x5b:
                    for (int y = a[1]; y <= a[3]; y++)
                        for (int x = a[0]; x <= a[2]; x++)
                            yield return new(SceneOp.Mark,X:x,Y:y);
                    yield return new(SceneOp.FlashArea,Value:a[4]);
                    break;
                case 0x5c: yield return new(SceneOp.Focus,Person:a[0]); break;
                case 0x5d when a[0] == 1: yield return new(SceneOp.TurnLimit,Value:battle.TurnLimit+a[1]); break;
                case 0x5d when a[0] == 0:
                    if (battle.Turn+1 < a[1]) yield return new(SceneOp.TurnLimit,Value:a[1]);
                    break;
                case 0x77 when a[0] == 2 && a[3] == 0 && a[2] is 0 or 1 or 2:
                    yield return new(a[2] == 2 ? SceneOp.SetVariable : SceneOp.AddVariable,
                        X:a[1],Value:a[2] == 1 ? -a[4] : a[4]);
                    break;
                case 0x78 when a[3] == 1 && a[1] is 0 or 1:
                    yield return new(a[1] == 0 ? SceneOp.ReadPortrait : SceneOp.WritePortrait,Person:a[2],X:a[0]);
                    break;
                case EexSection.DropsAtActionEnd: break; // BattleSession.CollectDrops sampled the defeated units at command exit.
                case EexSection.ResultBonus: yield return new(SceneOp.ResultBonus); break;
                default: throw Unsupported(i);
            }
        }
    }

}
