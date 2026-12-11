using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed partial class ScriptWorld
{
    internal int SavingPermission
    {
        get => values.GetValueOrDefault(0x4ce004,1);
        set => values[0x4ce004] = value;
    }

    internal bool TestCondition(EexInstruction test,IReadOnlySet<int> flags,StoryCheckpoint progress)
    {
        var a = test.Args;
        return test.Code switch
        {
            2 => true,
            5 => test.MatchesFlags(flags),
            0x13 => Memory.MenuSelection == a[0],
            0x36 => TestAttribute(a),
            0x37 => Compare(a[0] switch
            {
                0 => Gold,
                1 => values.GetValueOrDefault(ScenarioCounter,InStory ? progress.ScriptNumber : battle.BattleNumber)/2,
                2 => progress.Alignment,
                _ => throw (InStory ? test.Unsupported() : new InvalidDataException($"无效的资源编号 {a[0]}。"))
            },a[1],a[2]),
            0x77 or 0x78 => ConditionWrite(test),
            0x79 => Memory.Compare(a),
            _ => throw test.Unsupported()
        };
    }

    // A script may retry a random player slot until it finds a unit in a rectangle.
    // Its event header also admits allies. An ally alone cannot satisfy the inner draw.
    internal bool CanRetrySlotDraw(EexInstruction jump)
    {
        var body = jump.JumpSection!.Body;
        int pc = jump.JumpTo;
        bool Next(int code,params ReadOnlySpan<int> args)
        {
            if (pc >= body.Length || body[pc].Code != code || body[pc].Indirect != null ||
                !body[pc].Args.AsSpan().SequenceEqual(args)) return false;
            pc++;
            return true;
        }
        if (!Next(0x77,2,4088,2,0,15)) return true;
        Next(0x78,0,0,65535,0); // Optional read of the absent person, before the random roll.
        if (!Next(0x71,0) || !Next(0x77,1,0,2,4,4088) || !Next(0x77,1,0,3,0,36) ||
            !Next(0x77,1,0,0,0,Units) || !Next(0x77,2,4088,2,1,0) || pc >= body.Length) return true;
        var area = body[pc];
        if (area.Code != 0x26 || area.Indirect is not [0] || area.VariableIndexAt(0) != 4088 ||
            area.SkipTo < 0 || area.SkipTo+1 >= body.Length || body[area.SkipTo].Code != 3 ||
            !ReferenceEquals(body[area.SkipTo+1],jump)) return true;
        var a = area.Args;
        return slots.Take(15).Any(u => u is { Active:true } && u.Position.X >= Math.Min(a[1],a[3]) &&
            u.Position.X <= Math.Max(a[1],a[3]) && u.Position.Y >= Math.Min(a[2],a[4]) && u.Position.Y <= Math.Max(a[2],a[4]));
    }

    // These instructions complete without yielding a presentation or changing section control flow.
    internal bool ApplyCommonCommand(EexInstruction op,HashSet<int> flags)
    {
        var a = op.Args;
        switch (op.Code)
        {
            case 0x08: SetInteraction(a[0]); break;
            case 0x0a: ClearLocal(flags); break;
            case 0x20: SetPortraitFlags(a[0]); break;
            case 0x3e: Equip(a); break;
            case 0x52: ChangeClass(a[0],a[1]); break;
            case 0x6f: RemoveItem(a[0]); break;
            case 0x74: SavingPermission = a[0]; break;
            case 0x75: SetField(a[0],27,a[1]); break;
            default: return false;
        }
        return true;
    }

    private static int ResourceChange(int old,int mode,int value,int maximum)
    {
        long v = mode switch { 0 => value, 1 => (long)old+value, 2 => (long)old-value,
            _ => throw new InvalidDataException($"无效的资源运算 {mode}。") };
        return (int)Math.Clamp(v,0,maximum);
    }

    internal void ChangeResource(int[] a,StoryCheckpoint progress)
    {
        switch (a[0])
        {
            case 0: Gold = ResourceChange(Gold,a[1],a[2],9999999); break;
            case 1: values[0x4b0776] = (byte)a[2]; break;
            case 2 when a[1] != 0 || (uint)a[2] <= 100:
                progress.Alignment = ResourceChange(progress.Alignment,a[1],a[2],100);
                break;
        }
    }

    // An on-map HP write yields a retreat step before the interpreter reads the next instruction.
    internal BattleActor? Transfer(int[] a)
    {
        int person = (ushort)a[2], field = a[3];
        if (a[1] == 0)
        {
            if (Field(person,field) is int value) Memory.Set(a[0],value);
        }
        else if (a[1] == 1)
        {
            int v = Memory.Variable(a[0]);
            if (pending == null && field is 7 or 8 or 33 or 34 && battle.ScriptActor(person) is {} target)
                battle.combat.TransferVital(target.Data.BattleId,field,v);
            else SetField(person,field,v);
            if (field == 33 && v <= 0 && battle.ScriptActor(person) is {} unit)
            {
                Memory.Set(10,1);
                if (pending == null && unit.Presence == UnitPresence.OnMap) return unit;
            }
        }
        else throw new InvalidDataException($"未知剧本数据方向 {a[1]}。");
        return null;
    }

    private bool ConditionWrite(EexInstruction op)
    {
        if (op.Code == 0x77) Memory.Calculate(op.Args);
        else if (Transfer(op.Args) is {} leaving) battle.ApplyStep(new(SceneOp.Retire,leaving.Data.PersonId));
        return true;
    }

    internal static bool Compare(int v,int threshold,int mode) => mode switch
    {
        0 => v >= threshold, 1 => v < threshold, _ => v == threshold
    };

    private bool TestAttribute(int[] a)
    {
        int id = a[0], attr = a[1];
        if (!InStory && id is >= 0x400 and <= 0x402) id = battle.RewardRecipient(id)?.Data.PersonId ?? -1;
        if ((uint)id >= 1024) return false;
        int value;
        if (attr <= 6) value = Field(id,attr+2)!.Value;
        else if (attr == 7) value = !InStory ? Field(id,33) ?? 255 : 255;
        else if (attr == 15 && id is >= 0x57 and <= 0x67) value = Inventory.Stacks.GetValueOrDefault(id);
        else return false;
        return Compare(value,a[2],a[3]);
    }

    internal BattleActor? ChangeAttribute(int[] a)
    {
        int id = a[0], attr = a[1], op = a[2];
        if (!InStory && id is >= 0x400 and <= 0x402) id = battle.RewardRecipient(id)?.Data.PersonId ?? -1;
        if ((uint)id >= 1024) return null;
        int field = attr switch { <= 6 => attr+2, 7 when !InStory => 33, 8 when !InStory => 34,
            >= 10 and <= 14 => attr-1, _ => -1 };
        if (field < 0 || Field(id,field) is not int old) return null;
        if (op == 1 && attr is >= 10 and <= 14)
        {
            // 0x406e5c reads four bytes starting at the ability, then writes only its low byte.
            int word = 0;
            for (int k = 0; k < 4; k++)
            {
                int offset = 0x21+attr-10+k;
                int b = offset switch
                {
                    <= 0x25 => Field(id,9+offset-0x21)!.Value,
                    0x26 => battle.Data.People[id][16],
                    0x27 => Field(id,14)!.Value,
                    _ => 0 // Reserved byte at person+0x28, cleared on initialization.
                };
                word |= b << (8*k);
            }
            SetField(id,field,(byte)Math.Min(unchecked(word+a[3]),120));
            return null;
        }
        int maximum = attr switch { <= 4 => 9999, 5 => 65535, 6 or 8 => 255, 7 => int.MaxValue, _ => 120 };
        long value = op switch { 0 => a[3], 1 => (long)old+a[3], 2 when attr == 8 => 0,
            2 => (long)old-a[3], _ => throw new InvalidDataException($"无效的属性运算 {op}。") };
        SetField(id,field,(int)Math.Clamp(value,0,maximum));
        if (field == 33 && battle.ScriptActor(id) is { HP: <= 0 } unit)
        {
            Memory.Set(10,1);
            if (unit.Presence == UnitPresence.OnMap) return unit;
        }
        return null;
    }
}
