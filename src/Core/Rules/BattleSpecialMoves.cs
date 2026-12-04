using System.Collections.Generic;

namespace Wagang.Rules;

internal enum SpecialMove { Canglong, FaceWhip, ThreeAxes, KillerMace, SpinningMace, ThreeHammers }
internal readonly record struct SpecialBuff(BattleActor Unit,int Stat,bool Raised);
internal sealed record SpecialAttack(SpecialMove Move,List<CombatHit> Hits,List<SpecialBuff> Before,List<SpecialBuff> After)
{
    internal string Name => Move switch
    {
        SpecialMove.Canglong => "苍龙过阵枪", SpecialMove.FaceWhip => "夺面鞭", SpecialMove.ThreeAxes => "三板斧",
        SpecialMove.KillerMace => "杀手锏", SpecialMove.SpinningMace => "回旋杀手锏", SpecialMove.ThreeHammers => "尽命三锤",
        _ => throw new System.ArgumentOutOfRangeException(nameof(Move))
    };
}

internal sealed partial class BattleSession
{
    internal SpecialMove? SpecialMoveFor(BattleActor actor)
    {
        int person = actor.Data.PersonId;
        if (person == 0) return SpecialMove.Canglong;
        if (person == 7 || person == 5 && (actor.Status & 2) != 0) return null;
        if (person == 1)
        {
            uint flags = World.Memory.Read(0x55ac04);
            if ((byte)flags == 0 || (flags & 0xffff00) != 0) return null;
        }
        if (person == World.Memory.Variable(3974)) return SpecialMove.FaceWhip;
        return person switch
        {
            1 => SpecialMove.ThreeAxes,
            8 => (byte)World.Memory.Variable(3981) == person ? SpecialMove.SpinningMace : SpecialMove.KillerMace,
            17 => SpecialMove.ThreeHammers,
            _ => null
        };
    }

    private SpecialAttack UseSpecialMove(BattleActor actor,BattleActor target,SpecialMove move)
    {
        var before = EventUnits();
        var result = new SpecialAttack(move,[],[],[]);
        int person = actor.Data.PersonId;
        actor.Face(actor.Position,target.Position);
        combat.ChangeMagic(person,-actor.MP);
        void Change(BattleActor unit,int stat,bool raise,List<SpecialBuff> changes)
        {
            int stage = raise ? 6 : 0;
            if (unit.Presence != UnitPresence.OnMap || unit.Buff(stat) == stage) return;
            combat.SetBuff(unit.Data.PersonId,stat,stage);
            changes.Add(new(unit,stat,raise));
        }
        if (move == SpecialMove.FaceWhip)
        {
            Change(actor,0,true,result.Before);
            Change(actor,1,true,result.Before);
        }
        int blows = move == SpecialMove.ThreeAxes ? 3 : 1;
        for (int i = 0; i < blows && target.Active; i++)
        {
            var hits = combat.SpecialBlow(person,target.Data.PersonId,Terrain(actor.Position),Terrain(target.Position),
                spinningMace:move == SpecialMove.SpinningMace);
            result.Hits.AddRange(hits);
            RememberAttack(hits);
        }
        if (move == SpecialMove.Canglong)
        {
            void Pair(int stat)
            {
                Change(actor,stat,true,result.After);
                Change(target,stat,false,result.After);
            }
            Pair(0);
            if (World.Memory.Read(0x55ac08) == 1) Pair(1);
            if (World.Memory.Read(0x55ac0c) == 1) Pair(3);
            if (World.Memory.Read(0x55ac10) == 1) Pair(2);
            if (World.Memory.Read(0x55ac14) == 1) Pair(4);
        }
        if (move is SpecialMove.KillerMace or SpecialMove.SpinningMace)
        {
            Change(target,0,false,result.After);
            Change(target,1,false,result.After);
            if (move == SpecialMove.SpinningMace && result.Hits.Count > 1)
            {
                var secondary = Actor(result.Hits[1].Defender);
                Change(secondary,0,false,result.After);
                Change(secondary,1,false,result.After);
            }
        }
        RecordCombatResult(actor,before);
        return result;
    }
}
