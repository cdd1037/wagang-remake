using System.Collections.Generic;
using System.Linq;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal enum SpecialMove { Canglong, FaceWhip, ThreeAxes, KillerMace, SpinningMace, ThreeHammers, Charge, Sweep, ReturningSpear, Intimidate }
internal readonly record struct SpecialBuff(BattleActor Unit,int Stat,bool Raised);
internal sealed record SpecialWalk(BattleActor Unit,Cell From,IReadOnlyList<Cell> Path,int ClearedStatus = 0);
internal sealed record SpecialAttack(SpecialMove Move,List<CombatHit> Hits,List<SpecialBuff> Before,List<SpecialBuff> After)
{
    internal List<SpecialWalk> Approach { get; } = [];
    internal List<SpecialWalk> Displacements { get; } = [];
    internal bool Banner => Move != SpecialMove.ReturningSpear || Approach.Count != 0;
    internal string Name => Move switch
    {
        SpecialMove.Canglong => "苍龙过阵枪", SpecialMove.FaceWhip => "夺面鞭", SpecialMove.ThreeAxes => "三板斧",
        SpecialMove.KillerMace => "杀手锏", SpecialMove.SpinningMace => "回旋杀手锏", SpecialMove.ThreeHammers => "尽命三锤",
        SpecialMove.Charge => "踏破连营", SpecialMove.Sweep => "横扫千军", SpecialMove.ReturningSpear => "回马枪",
        SpecialMove.Intimidate => "威震八荒",
        _ => throw new System.ArgumentOutOfRangeException(nameof(Move))
    };
}

internal sealed partial class CampaignSession
{
    internal SpecialMove? SpecialMoveFor(BattleActor actor)
    {
        int person = actor.Data.PersonId;
        if (person == 0) return SpecialMove.Canglong;
        if (person == 7) return SpecialMove.Intimidate;
        if (person == 5 && (actor.Status & 2) != 0) return null;
        if (person == 1)
        {
            uint flags = World.Memory.Read(0x55ac04);
            if ((byte)flags == 0 || (flags & 0xffff00) != 0) return null;
        }
        if (person == World.Memory.Variable(3974)) return SpecialMove.FaceWhip;
        return person switch
        {
            1 => SpecialMove.ThreeAxes,
            5 => SpecialMove.Charge, 19 => SpecialMove.ReturningSpear, 26 => SpecialMove.Sweep,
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
            combat.SetBuff(unit.Data.BattleId,stat,stage);
            changes.Add(new(unit,stat,raise));
        }
        if (move == SpecialMove.FaceWhip)
        {
            Change(actor,0,true,result.Before);
            Change(actor,1,true,result.Before);
        }
        var direction = (X:target.Position.X-actor.Position.X,Y:target.Position.Y-actor.Position.Y);
        if (move == SpecialMove.ReturningSpear)
        {
            target.Face(target.Position,actor.Position);
            if (commandPath.Count > 0) LureTarget(actor,target,result);
        }
        var victims = move switch
        {
            SpecialMove.Intimidate => NearbySpecialTargets(actor),
            SpecialMove.Sweep => SweepTargets(target,direction).ToArray(),
            _ => new[] { target }
        };
        void Blow(BattleActor victim)
        {
            if (!victim.Active)
            {
                var growth = combat.SkippedSpecialGrowth(person);
                if (result.Hits.Count > 0)
                {
                    var previous = result.Hits[^1];
                    result.Hits[^1] = previous with { Growth = (previous.Growth ?? []).Concat(growth).ToArray() };
                }
                return;
            }
            var hits = combat.SpecialBlow(person,victim.Data.BattleId,Terrain(actor.Position),Terrain(victim.Position),move);
            result.Hits.AddRange(hits);
            RememberAttack(hits);
        }
        if (move == SpecialMove.ThreeAxes)
        {
            for (int i=0; i<3 && target.Active; i++) Blow(target);
        }
        else
        {
            foreach (var victim in move == SpecialMove.Sweep ? victims.Reverse() : victims)
            {
                Blow(victim);
                if (move == SpecialMove.Intimidate && actor.HP == 0) break;
            }
        }
        if (move == SpecialMove.Sweep)
            foreach (var victim in victims) PushSpecial(victim,direction,result);
        if (move == SpecialMove.Charge && ChargeThrough(actor,direction,result))
            foreach (int stat in new[] {5,1,3}) Change(actor,stat,true,result.After);
        if (move == SpecialMove.ReturningSpear && result.Approach.Count != 0) Change(target,5,false,result.After);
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
