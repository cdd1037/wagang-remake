using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed record BattleEventContext(int Turn, BattlePhase Phase, IReadOnlyList<EventUnit> Units,
    IReadOnlySet<int> Flags, int Leader, CampaignSession Battle)
{
    private static bool Compare(int value, int threshold, int mode) => mode switch
    {
        0 => value >= threshold, 1 => value < threshold, _ => value == threshold
    };

    private IEnumerable<EventUnit> Select(int person) => Units.Where(u => u.Active && (person switch
    {
        0x400 => true, 0x401 => u.Side < 2, 0x402 => u.Side >= 2, _ => u.PersonId == person
    }));

    private IEnumerable<EventUnit> AdjacentCandidates(int person) => person >= 0x400 ? Select(person) :
        Units.Where(u => u.PersonId == person && u.Presence != UnitPresence.Empty).Take(1).Where(u => u.Active);

    internal static bool SideMatches(int side, int selector) => selector switch
    {
        4 => side < 2, 5 => side >= 2, 6 or 0xffff => true, _ => side == selector
    };

    internal bool Matches(EexInstruction test)
    {
        test = test.Resolve(Battle.World.Memory.Variable);
        int[] a = test.Args;
        return test.Code switch
        {
            2 => true,
            0x79 => Battle.World.Memory.Compare(a),
            0x6e => Battle.ScriptChance(a[0]),
            5 => a.All(Flags.Contains) && !test.FlagsOff!.Any(Flags.Contains),
            0x13 => a[0] == Battle.World.Memory.MenuSelection,
            0x25 => Select(a[0]).Any(u => u.X == a[1] && u.Y == a[2]),
            0x26 => Select(a[0]).Any(u => u.X >= Math.Min(a[1],a[3]) && u.X <= Math.Max(a[1],a[3])
                && u.Y >= Math.Min(a[2],a[4]) && u.Y <= Math.Max(a[2],a[4])),
            0x2e => a[0] < 0x400 && AdjacentCandidates(a[0]).Any(u => AdjacentCandidates(a[1]).Any(v => u.BattleId != v.BattleId
                && Math.Abs(u.X-v.X) <= 1 && Math.Abs(u.Y-v.Y) <= 1 && (a[2] != 0 || a[1] >= 0x200 ||
                Battle.CanAttack(Battle.Actor(u.BattleId),Battle.Actor(v.BattleId)) &&
                Battle.CanAttack(Battle.Actor(v.BattleId),Battle.Actor(u.BattleId))))),
            0x36 => Battle.World.TestAttribute(a,true),
            0x37 => Compare(Battle.ScriptResource(a[0]),a[1],a[2]),
            0x77 => Battle.World.ConditionWrite(test),
            0x78 => Battle.World.ConditionWrite(test),
            0x43 => Battle.ScriptDefeat(Leader),
            0x42 => Battle.ScriptVictory(Units),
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

    private static IEnumerable<SceneStep> TerrainSteps(EexInstruction op,CampaignSession battle)
    {
        int[] a = op.Args;
        bool fire = op.Code == 0x21;
        int x = fire ? a[0] : a[3], y = fire ? a[1] : a[4];
        if ((uint)x >= battle.Map.Columns || (uint)y >= battle.Map.Rows || (fire && a[2] > 1)) yield break;
        int patch = fire ? 0 : a[0], terrain = fire ? 0 : a[2];
        if (patch is 1 or 2 && (byte)battle.World.Memory.Read(0x44c2de) is var markedTerrain && markedTerrain != 0x90)
            terrain = markedTerrain;
        bool undo = (fire ? a[2] : a[1]) != 0;
        bool scroll = (fire ? a[3] : a[5]) is not (0 or 65535);
        bool quiet = (fire ? a[4] : a[6]) is not (0 or 65535);
        int index = battle.FindTerrainChange((x,y),patch);
        if (scroll && (undo ? index >= 0 : !quiet)) yield return new(SceneOp.Focus,X:x,Y:y);
        int previous = index < 0 ? -1 : battle.TerrainChanges[index].After;
        byte recordedPatch = !undo && patch >= 4 && (byte)battle.World.Memory.Variable(0) == 1 ? (byte)255 : (byte)patch;
        var edit = new TerrainEdit(recordedPatch,(byte)terrain,undo,!fire && scroll);
        yield return new(SceneOp.ChangeTerrain,X:x,Y:y,TerrainEdit:edit);
        if (undo && index < 0) yield break;
        if (patch < 4)
        {
            if (undo || quiet) yield break;
            if (patch is 0 or 2) yield return new(SceneOp.TerrainSound,Person:19);
            yield return new(SceneOp.TerrainDelay,Value:1);
            yield break;
        }
        bool gate = (undo || !quiet) && (undo ? previous : terrain) == 17;
        bool playsGateSound = false;
        if (gate)
        {
            bool beside = new[] {(x-1,y),(x+1,y),(x,y-1),(x,y+1)}.Any(c =>
                (uint)c.Item1 < battle.Map.Columns && (uint)c.Item2 < battle.Map.Rows && battle.Terrain(c) == 17);
            playsGateSound = undo ? beside : !beside;
            if (playsGateSound)
            {
                yield return new(SceneOp.TerrainSound,Person:18);
                // Native gate sounds start before the pause and the patch redraw.
                yield return new(SceneOp.SoundDelay,Value:15);
            }
        }
        else if (!undo && !quiet && terrain is 12 or 15)
            yield return new(SceneOp.TerrainSound,Person:terrain == 12 ? 16 : 15);

        if (recordedPatch != 255) yield return new(SceneOp.DrawTerrainPatch,X:x,Y:y,TerrainEdit:edit);
        if (gate && !playsGateSound) yield return new(SceneOp.SoundDelay,Value:25);
    }

    // Rectangle effects run four independent scans. Read each occupied cell again after retreats.
    private static IEnumerable<SceneStep> StageChanges(int[] args,CampaignSession battle)
    {
        if (args[0] != 2)
        {
            foreach (var unit in battle.ScriptTargets(args[0],args[1],args[2],args[3],args[4],args[5],args[6],args[7]))
            {
                yield return new(SceneOp.StageDamage,unit.Data.BattleId,X:args[10],Value:args[11],Items:args);
                if (args[11] is not (0 or 65535) && unit.HP == 0 && unit.Presence == UnitPresence.OnMap)
                    yield return new(SceneOp.Retire,unit.Data.BattleId);
            }
            yield break;
        }
        IEnumerable<BattleActor> Targets()
        {
            for (int y = args[4]; y <= args[6] && y < battle.Map.Rows; y++)
                for (int x = args[3]; x <= args[5] && x < battle.Map.Columns; x++)
                    if (battle.World.OccupantAt((x,y)) is {} unit && BattleEventContext.SideMatches(unit.Data.Side,args[7]))
                        yield return unit;
        }
        foreach (int field in new[] {8,10,11,12})
        {
            bool enabled = field switch
            {
                8 => (uint)args[8] < 6,
                10 => args[10] != 65535,
                _ => args[field] is not (0 or 65535)
            };
            if (!enabled) continue;
            var spec = (int[])args.Clone();
            spec[8] = spec[10] = 65535;
            spec[11] = spec[12] = 0;
            spec[field] = args[field];
            foreach (var target in Targets())
            {
                yield return new(SceneOp.StageDamage,target.Data.BattleId,X:spec[10],Value:spec[11],Items:spec);
                if (field == 11 && target.HP == 0 && target.Presence == UnitPresence.OnMap)
                    yield return new(SceneOp.Retire,target.Data.BattleId);
            }
        }
    }

    internal static IEnumerable<SceneStep> Run(EexSection section, CampaignSession battle, Func<int> choice)
    {
        int[] duelists = [];
        int duelExperience = 0;
        bool victory = false, markDefeat = false, endFile = false;
        bool introduction = ReferenceEquals(section,battle.Events.Introduction);
        string defeatReason = "";
        foreach (var i in EexMachine.Run(section,battle.World.Memory,op => battle.Checkpoint().Matches(op),choice,battle.World.CanRetrySlotDraw))
        {
            var a = i.Args;
            if (duelists.Length == 0 && i.Code is >= 0x5f and <= 0x66) continue;
            // A mid-attack event may finish the battle before the second target is chosen.
            if (battle.Input == PlayerInput.RepeatAttack && i.Code is 0x0d or 0x0e or 0x11)
                yield return new(SceneOp.FinishAttack);
            switch (i.Code)
            {
                // BattleSetup consumed the deployment and map records when creating the roster.
                case 0x44: battle.World.Tables.ClearGrudge(0,115); break;
                case 0x48 when i.IssueGuestEquipment:
                    if (battle.ScriptActor(a[0]) is { Data.Side: 1 } && battle.World.Field(a[0],16) != 0)
                        battle.World.Equip(a,true);
                    break;
                case 0x45: case 0x46: case 0x47: case 0x48: case 0x4b:
                    break;
                case 0x27: yield return new(SceneOp.BattleMapCard,Text:battle.BattleLabel); break;
                case 0x08: battle.World.SetInteraction(a[0]); break;
                case 0x4a: battle.World.ConfigureBattleSortie(a); break;
                case 0x5a: yield return new(SceneOp.BattleStart); break;
                case 0x4d:
                    foreach (var change in StageChanges(a,battle)) yield return change;
                    break;
                case 0x21: case 0x58:
                    foreach (var step in TerrainSteps(i,battle)) yield return step;
                    break;
                case 0x6b when a[2] == 65535: break;
                case 0x6b:
                    if (a[3] != 0) yield return new(SceneOp.Focus,X:a[0],Y:a[1]);
                    yield return new(SceneOp.CellEffect,X:a[0],Y:a[1],Value:a[2]);
                    break;
                case 0x68:
                    duelists = [];
                    duelExperience = 0;
                    if (battle.ScriptActor(a[0]) is not {} first || battle.ScriptActor(a[1]) == null) break;
                    bool firstOnRight = battle.World.Field(a[0],16) == 0 ||
                        (battle.World.Field(a[1],16) != 0 && first.Data.Slot < 35);
                    duelists = firstOnRight ? [a[1],a[0]] : [a[0],a[1]];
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
                    var right = battle.Actor(duelists[1]);
                    var left = battle.Actor(duelists[0]);
                    duelExperience = a[0] == 1 && right.Data.Side == 0
                        ? CombatEngine.DuelExperience(left.Level-right.Level)*(left.Data.PersonId == battle.Setup.BossId ? 2 : 1)
                        : 0;
                    yield return new(SceneOp.DuelWin,Person:duelists[a[0]],X:a[0]);
                    break;
                case 0x5f:
                    yield return new(SceneOp.DuelClose,Person:duelists[1],X:duelists[0],Value:duelExperience);
                    duelists = [];
                    break;
                case 0x1b:
                    if (battle.ScriptActor(a[0]) is {} speakerUnit) battle.SetRetreatLine(speakerUnit,a[1] != 0);
                    break;
                case 0x1f: yield return new(SceneOp.Focus,X:a[0],Y:a[1]); break;
                case 0x20: battle.World.SetPortraitFlags(a[0]); break;
                case 0x6c: battle.World.CopyPerson(a[0],a[1]); break;
                case 0x71: battle.RunSpecial(a[0]); break;
                case 0x11:
                    battle.SetNextScript(a[0]);
                    endFile = true;
                    break;
                case 0x0e: markDefeat = true; break;
                case 0x23: yield return new(SceneOp.Sound,Person:a[0],Value:a[1]); break;
                case 0x0c when markDefeat: break; // EexMachine stops the section after this instruction.
                case 0x0c: yield break;
                case 0x0d: battle.World.SetInteraction(0); victory = !introduction; break;
                case 0x1c: yield return new(SceneOp.FadeFromBlack); break;
                case 0x1d: yield return new(SceneOp.FadeToBlack); break;
                case 0x09: yield return new(SceneOp.Delay,Value:a[0]); break;
                case 0x0b: yield return new(a[1] == 0 ? SceneOp.ClearFlag : SceneOp.SetFlag,Value:a[0]); break;
                case 0x12: yield return new(SceneOp.Choice,Person:a[1],Text:i.Text); break;
                case 0x14: yield return new(SceneOp.Say,Text:i.Text); break;
                case 0x15:
                    if (a[1] == 0xffff) break;
                    var speaker = battle.ScriptActor(a[0]);
                    if (speaker?.Presence != UnitPresence.OnMap) speaker = battle.ScriptActor(a[1]);
                    bool offMap = speaker?.Presence != UnitPresence.OnMap;
                    if ((uint)a[1] < 1024)
                        yield return new(SceneOp.Say,Person:offMap ? a[1] : speaker!.Data.PersonId,
                            Value:offMap ? 1 : 0,Text:i.Text.Split("\n&",2)[0]);
                    break;
                case 0x69: yield return new(SceneOp.Notice,Text:i.Text); break;
                case 0x16:
                    int category = battle.World.Memory.TakeChronicleCategory();
                    if (category == 0) defeatReason = i.Text;
                    yield return new(category == 0 ? SceneOp.Information : SceneOp.Chronicle,Value:category,Text:i.Text);
                    break;
                case 0x19: yield return new(SceneOp.Conditions,Text:i.Text); break;
                case 0x1a: yield return new(SceneOp.Goal,Text:i.Text); break;
                case 0x24: yield return new(SceneOp.Music,Value:a[0]); break;
                case 0x31 when a[0] is 0 or 0xffff:
                case 0x53 when a[0] is 0 or 0xffff:
                    var leaving = a[1] is >= 0x400 and <= 0x402 ? battle.RewardRecipient(a[1]) : battle.ScriptActor(a[1]);
                    if (leaving?.Presence != UnitPresence.OnMap) break;
                    yield return new(SceneOp.Retire,Person:leaving.Data.BattleId,Value:i.Code == 0x31 ? 1 : a[7] == 1 ? 2 : 0);
                    break;
                case 0x31: case 0x53:
                    var departing = battle.EventUnits().Where(u => u.OnMap && BattleEventContext.SideMatches(u.Side,a[6])
                        && u.X >= a[2] && u.X <= a[4] && u.Y >= a[3] && u.Y <= a[5]);
                    foreach (var unit in departing.OrderBy(u => u.Y).ThenBy(u => u.X))
                        yield return new(SceneOp.Retire,Person:unit.BattleId,Value:i.Code == 0x31 ? 1 : a[7] is 0 or 0xffff ? 0 : 1);
                    break;
                case 0x32: case 0x55: case 0x6d:
                    var moving = battle.ScriptUnit(a[0],a[1],a[2]);
                    bool reenter = i.Code == 0x55 || (i.Code == 0x6d && a[7] == 1);
                    if (moving == null || (reenter ? !moving.Defeated :
                        moving.Presence != UnitPresence.OnMap && !(moving.Presence == UnitPresence.Retired && a[0] is 0 or 65535))) break;
                    int destX = a[3], destY = a[4], direction = a[5];
                    if (i.Code == 0x6d)
                    {
                        if (battle.ScriptActor(a[3]) is not {} anchor) break;
                        static int Offset(int position,int offset) => offset <= 40 ? position+offset : Math.Max(0,position-(offset-40));
                        destX = Offset(anchor.Position.X,a[4]);
                        destY = Offset(anchor.Position.Y,a[5]);
                        direction = a[6];
                    }
                    if (!reenter && moving.Presence == UnitPresence.Retired)
                    {
                        moving.Position = ((byte)destX,(byte)destY);
                        break;
                    }
                    yield return new(reenter ? SceneOp.Revive : SceneOp.Move,moving.Data.BattleId,(byte)destX,(byte)destY,direction);
                    break;
                case 0x3d:
                    if ((uint)a[0] < 104)
                    {
                        var recipient = a[2] is 0 or 0xffff ? null : battle.RewardRecipient(a[3]);
                        yield return new(SceneOp.Reward,Person:recipient?.Data.PersonId ?? -1,Value:a[0],ItemLevel:a[1]);
                    }
                    break;
                case 0x49: break; // The 0x59 reward screen has already closed.
                case 0x30: case 0x4c:
                    var hidden = i.Code == 0x30 ? battle.ScriptActor(a[0]) : battle.ScriptUnit(a[0],a[1],a[2]);
                    if (hidden?.Presence == UnitPresence.Hidden)
                        yield return new(SceneOp.Reveal,Person:hidden.Data.BattleId);
                    break;
                case 0x4e:
                    if ((uint)a[7] >= BattleSetup.AiModes.Length) break;
                    var targets = a[0] is 0 or 65535 ? battle.Actors.Where(u => u.Data.PersonId == a[1]) :
                        battle.ScriptTargets(2,0,0,a[2],a[3],a[4],a[5],a[6]);
                    foreach (var u in targets.Where(u => battle.World.Field(u.Data.PersonId,16) != 0))
                    {
                        int x = (byte)a[9], y = (byte)a[10];
                        bool cell = a[7] is 4 or 6 && x < battle.Map.Columns && y < battle.Map.Rows;
                        yield return new(SceneOp.SetAi,u.Data.BattleId,cell ? x : -1,cell ? y : -1,
                            BattleSetup.AiModes[a[7]],Items:a);
                    }
                    break;
                case 0x4f:
                    if (battle.ScriptActor(a[0]) is not { Presence: UnitPresence.OnMap } source) break;
                    int facing = a[2] & 3;
                    if (a[1] != 0xffff)
                    {
                        if (battle.ScriptActor(a[1]) is not { Presence: UnitPresence.OnMap } target) break;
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
                    if (a[1] != 0xffff && battle.ScriptActor(a[0]) is { Presence: UnitPresence.OnMap })
                        yield return new(SceneOp.Action,a[0],a[2],a[3],a[1]);
                    break;
                case 0x51: yield return new(SceneOp.RestoreParty); break;
                case 0x59: yield return new(SceneOp.Spoils,Spoils:battle.PrepareSpoils(a[0],[(a[1],a[2]),(a[3],a[4]),(a[5],a[6])])); break;
                case 0x5b:
                    yield return new(SceneOp.FlashArea,Items:a);
                    break;
                case 0x5c:
                    if (battle.ScriptActor(a[0]) is {} focus && focus.Presence == UnitPresence.OnMap)
                        yield return new(SceneOp.Focus,Person:a[0]);
                    break;
                case 0x5d when a[0] == 1: yield return new(SceneOp.TurnLimit,Value:battle.TurnLimit+a[1]); break;
                case 0x5d when a[0] == 0:
                    if (battle.Turn+1 < a[1]) yield return new(SceneOp.TurnLimit,Value:a[1]);
                    break;
                case 0x78: case 0x38:
                    var defeated = i.Code == 0x78 ? battle.World.Transfer(a) : battle.World.ChangeAttribute(a,true);
                    if (defeated != null) yield return new(SceneOp.Retire,defeated.Data.BattleId);
                    break;
                case 0x3a: battle.ChangeResource(a); break;
                case 0x74: battle.SetScriptSaving(a[0]); break;
                case 0x6f: battle.World.RemoveItem(a[0]); break;
                case 0x75: battle.World.SetField(a[0],27,a[1]); break;
                case 0x0a: battle.World.ClearLocal(battle.Flags); break;
                case 0x3b: break; // Recruitment is a town operation.
                case 0x3e: battle.World.Equip(a,true); break;
                case 0x52: battle.World.ChangeClass(a[0],a[1]); break;
                case EexSection.ResultBonus: yield return new(SceneOp.ResultBonus); break;
                default: throw Unsupported(i);
            }
        }
        if (markDefeat)
        {
            yield return new(SceneOp.Defeat,Text:defeatReason);
            yield break;
        }
        if (introduction || ReferenceEquals(section,battle.Events.AfterVictory)) yield break;
        if (victory)
            foreach (var outro in Run(battle.Events.AfterVictory,battle,choice)) yield return outro;
        if (victory || endFile) yield return new(SceneOp.Victory);
    }

}
