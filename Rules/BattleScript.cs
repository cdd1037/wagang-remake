using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed record ScriptCheckpoint(int Turn, OpeningPhase Phase, IReadOnlyList<OpeningEventUnit> Units,
    IReadOnlySet<int> Flags, int Leader, int TurnLimit, BattleSession Battle)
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
        test = test.Resolve(Battle.World.Memory.Variable);
        int[] a = test.Args;
        return test.Code switch
        {
            2 => true,
            4 => (choice == 1 ? 1 : 0) == a[0],
            0x79 => Battle.World.Memory.Compare(a),
            0x6e => Battle.ScriptChance(a[0]),
            5 => a.All(Flags.Contains) && !test.FlagsOff!.Any(Flags.Contains),
            0x13 => a[0] == choice,
            0x25 => Select(a[0]).Any(u => u.X == a[1] && u.Y == a[2]),
            0x26 => Select(a[0]).Any(u => u.X >= Math.Min(a[1],a[3]) && u.X <= Math.Max(a[1],a[3])
                && u.Y >= Math.Min(a[2],a[4]) && u.Y <= Math.Max(a[2],a[4])),
            0x2e => a[0] < 0x400 && Select(a[0]).Any(u => Select(a[1]).Any(v => u.PersonId != v.PersonId
                && Math.Abs(u.X-v.X) <= 1 && Math.Abs(u.Y-v.Y) <= 1 && (a[2] != 0 || a[1] >= 0x200 ||
                Battle.CanAttack(Battle.Actor(u.PersonId),Battle.Actor(v.PersonId)) &&
                Battle.CanAttack(Battle.Actor(v.PersonId),Battle.Actor(u.PersonId))))),
            0x36 => Battle.World.TestAttribute(a,true),
            0x37 => Compare(Battle.ScriptResource(a[0]),a[1],a[2]),
            0x77 => Battle.World.ConditionWrite(test),
            0x78 => Battle.World.ConditionWrite(test),
            0x43 => (TurnLimit > 0 && Turn > TurnLimit) || Battle.ScriptDefeat(Leader),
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
        bool victory = false;
        string defeatReason = "";
        foreach (var i in EexMachine.Run(section,battle.World.Memory,op => battle.Checkpoint().Matches(op,choice())))
        {
            var a = i.Args;
            switch (i.Code)
            {
                // OpeningBattle consumed the deployment and map records when creating the roster.
                case 0x44: case 0x45: case 0x46: case 0x47: case 0x48: case 0x4b:
                case 0x27: case 0x1c: case 0x08:
                    break;
                case 0x4a: battle.World.ConfigureBattleSortie(a); break;
                case 0x5a: yield return new(SceneOp.BattleStart); break;
                case 0x4d:
                    foreach (var target in battle.ScriptTargets(a[0],a[1],a[2],a[3],a[4],a[5],a[6],a[7]))
                        yield return new(SceneOp.StageDamage,target.Data.PersonId,X:a[10],Value:a[11],Items:a);
                    break;
                case 0x21:
                    if ((uint)a[0] < battle.Map.Columns && (uint)a[1] < battle.Map.Rows && a[2] is 0 or 1)
                    {
                        if (a[3] is not (0 or 65535) && a[4] != 1) yield return new(SceneOp.Focus,X:a[0],Y:a[1]);
                        yield return new(SceneOp.FireTerrain,X:a[0],Y:a[1],Value:a[2]);
                        if (a[2] == 0 && a[4] != 1) yield return new(SceneOp.Sound,Person:19,Value:1);
                    }
                    break;
                case 0x6b when a[2] == 65535: break;
                case 0x6b when a[2] < 100:
                    if (a[3] != 0) yield return new(SceneOp.Focus,X:a[0],Y:a[1]);
                    yield return new(SceneOp.CellEffect,X:a[0],Y:a[1],Value:a[2]);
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
                case 0x65 when a[1] <= 4:
                    yield return new(SceneOp.DuelBlow,X:a[0],Y:a[2],Value:a[1]);
                    break;
                case 0x66 when a[1] <= 2:
                    yield return new(SceneOp.DuelSpecial,X:a[0],Y:a[1],Value:a[2]);
                    break;
                case 0x62:
                    winner = a[0];
                    yield return new(SceneOp.DuelWin,Person:duelists[winner],X:winner);
                    break;
                case 0x5f:
                    int award = winner == 1 && battle.Actor(duelists[1]).Data.PlayerControlled
                        ? OpeningCombat.DuelExperience(battle.Actor(duelists[0]).Level-battle.Actor(duelists[1]).Level) : 0;
                    yield return new(SceneOp.DuelClose,Person:duelists[1],X:duelists[0],Value:award);
                    break;
                case 0x0e: yield return new(SceneOp.Defeat,Text:defeatReason); yield break;
                case 0x23: yield return new(SceneOp.Sound,Person:a[0],Value:a[1]); break;
                case 0x58 when a[0] == 2:
                    yield return new(SceneOp.TreasureMark,X:a[3],Y:a[4],Value:a[1]); break;
                case 0x0c: yield break;
                case 0x0d: victory = true; break;
                case 0x1d: yield return new(SceneOp.FadeToBlack); break;
                case 0x09: yield return new(SceneOp.Delay,Value:a[0]); break;
                case 0x0b: yield return new(a[1] == 0 ? SceneOp.ClearFlag : SceneOp.SetFlag,Value:a[0]); break;
                case 0x12: yield return new(SceneOp.Choice,Person:a[1],Text:i.Text); break;
                case 0x14: yield return new(SceneOp.Say,Text:i.Text); break;
                case 0x15:
                    if (a[1] == 0xffff) break;
                    var speaker = battle.ScriptActor(a[0]);
                    if (speaker?.Presence != UnitPresence.OnMap) speaker = battle.ScriptActor(a[1]);
                    if (speaker?.Presence == UnitPresence.OnMap)
                        yield return new(SceneOp.Say,Person:speaker.Data.PersonId,Text:i.Text.Split("\n&",2)[0]);
                    break;
                case 0x69: yield return new(SceneOp.Notice,Text:i.Text); break;
                case 0x16:
                    int category = battle.World.Memory.TakeChronicleCategory();
                    if (category == 0) defeatReason = i.Text;
                    yield return new(category == 0 ? SceneOp.Say : SceneOp.Chronicle,Value:category,Text:i.Text);
                    break;
                case 0x19: yield return new(SceneOp.Conditions,Text:i.Text); break;
                case 0x1a: yield return new(SceneOp.Goal,Text:i.Text); break;
                case 0x24: yield return new(SceneOp.Music,Value:a[0]); break;
                case 0x31 when a[0] is 0 or 0xffff:
                case 0x53 when a[0] is 0 or 0xffff:
                    if (battle.ScriptActor(a[1]) == null) break;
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
                case 0x3d:
                    if ((uint)a[0] < 104)
                    {
                        var recipient = a[2] is 0 or 0xffff ? null : battle.RewardRecipient(a[3]);
                        yield return new(SceneOp.Reward,Person:recipient?.Data.PersonId ?? -1,Value:a[0]);
                    }
                    break;
                case 0x49: break; // The 0x59 reward screen has already closed.
                case 0x4c:
                    if (battle.ScriptUnit(a[0],a[1],a[2]) is {} hidden && hidden.Presence == UnitPresence.Hidden && hidden.HP > 0)
                        yield return new(SceneOp.Reveal,Person:hidden.Data.PersonId);
                    break;
                case 0x4e:
                    if ((uint)a[7] >= OpeningBattle.AiModes.Length) break;
                    var targets = a[0] is 0 or 65535 ? battle.Actors.Where(u => u.Data.PersonId == a[1]) :
                        battle.ScriptTargets(2,0,0,a[2],a[3],a[4],a[5],a[6]);
                    foreach (var u in targets.Where(u => !u.Data.PlayerControlled))
                    {
                        bool cell = a[7] is 4 or 6 && (uint)a[9] < battle.Map.Columns && (uint)a[10] < battle.Map.Rows;
                        yield return new(SceneOp.SetAi,u.Data.PersonId,cell ? a[9] : -1,cell ? a[10] : -1,
                            OpeningBattle.AiModes[a[7]],Items:a);
                    }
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
                case 0x78: battle.World.Transfer(a); break;
                case 0x38: battle.World.ChangeAttribute(a,true); break;
                case 0x3a: battle.ChangeResource(a); break;
                case 0x74: battle.SetScriptSaving(a[0]); break;
                case 0x6f: battle.RemoveScriptItem(a[0]); break;
                case 0x75: battle.World.SetField(a[0],27,a[1]); break;
                case 0x0a: battle.World.ClearLocal(battle.Flags); break;
                case 0x3b: break; // Recruitment is a town operation.
                case 0x3e: battle.World.Equip(a,true); break;
                case 0x52: battle.World.ChangeClass(a[0],a[1]); break;
                case EexSection.DropsAtActionEnd: break; // BattleSession.CollectDrops sampled the defeated units at command exit.
                case EexSection.ResultBonus: yield return new(SceneOp.ResultBonus); break;
                default: throw Unsupported(i);
            }
        }
        if (victory)
        {
            foreach (var outro in Run(battle.Events.AfterVictory,battle,choice)) yield return outro;
            yield return new(SceneOp.Victory);
        }
    }

}
