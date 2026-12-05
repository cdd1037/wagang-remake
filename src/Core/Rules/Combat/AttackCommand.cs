using System;
using System.Collections.Generic;
using System.Linq;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal sealed partial class CombatEngine
{
    // 0x436586 visits each range in its own order; its fallback is the last eligible occupant.
    private static readonly Cell[][] AttackOffsets = BuildAttackOffsets();
    private static readonly HashSet<Cell>[] RangeCells = AttackOffsets.Select(cells => cells.ToHashSet()).ToArray();

    public static bool InRange(int code,int dx,int dy,bool includeOrigin = false)
    {
        if (dx == 0 && dy == 0) return includeOrigin;
        return code == 10 || (uint)code < RangeCells.Length && RangeCells[code].Contains((dx,dy));
    }

    internal static ReadOnlySpan<Cell> OrderedOffsets(int code) =>
        (uint)code < AttackOffsets.Length ? AttackOffsets[code] : [];

    internal static bool PrecedesInRange(int code,Cell center,Cell candidate,Cell current)
    {
        if (candidate == center || current == center)
            return candidate == center && current != center;
        if (code == 10)
            return candidate.Y < current.Y || (candidate.Y == current.Y && candidate.X < current.X);

        var offsets = OrderedOffsets(code);
        return offsets.IndexOf((candidate.X-center.X,candidate.Y-center.Y)) <
            offsets.IndexOf((current.X-center.X,current.Y-center.Y));
    }

    private static Cell[][] BuildAttackOffsets()
    {
        Cell[] adjacent = [(0,-1),(1,0),(0,1),(-1,0)];
        Cell[] diagonal = [(1,-1),(1,1),(-1,1),(-1,-1)];
        static Cell[] Axes(int d) => [(-d,0),(d,0),(0,-d),(0,d)];
        static Cell[] Sides(int d) => [(-1,-d),(-1,d),(0,-d),(0,d),(1,-d),(1,d),
            (d,-1),(-d,-1),(d,0),(-d,0),(d,1),(-d,1)];
        static Cell[] LongRange(int max)
        {
            var cells = new List<Cell>();
            for (int y = 0; y <= max; y++)
                for (int x = max-y; x >= 0 && x+y >= 3; x--)
                    cells.AddRange([(-x,-y),(x,y),(-x,y),(x,-y)]);
            return cells.ToArray();
        }
        Cell[] range3 = [..diagonal,..Sides(2),..Axes(3)];
        Cell[] range4 = [..diagonal,..Sides(2),..Sides(3),(-2,-2),(2,2),(2,-2),(-2,2),..Axes(4)];
        var range14 = Enumerable.Range(-1,3).SelectMany(i => new Cell[] {(-3,i),(3,i),(i,-3),(i,3)}).ToArray();
        var range15 = Enumerable.Range(-2,5).SelectMany(i => new Cell[] {(i,-3),(i,3),(-3,i),(3,i)}).ToArray();
        return [adjacent,[..adjacent,..diagonal],[..diagonal,..Axes(2)],range3,range4,[..adjacent,..Axes(2)],
            [..adjacent,..diagonal,..Axes(2)],LongRange(4),LongRange(5),LongRange(3),[],[],
            [..adjacent,..range3],[..adjacent,..range4],range14,range15];
    }

}

internal sealed partial class CampaignSession
{
    private BattleActor? FindPhysicalTarget(BattleActor attacker,Cell from,BattleActor? preferred = null)
    {
        int range = combat.RangeCode(attacker.Data.BattleId);
        if ((attacker.Status & 0x20) != 0) return null;
        if (preferred is { Active:true } && (attacker.Data.Slot < 35) != (preferred.Data.Slot < 35) &&
            combat.CanReach(attacker.Data.BattleId,preferred.Position.X-from.X,preferred.Position.Y-from.Y)) return preferred;
        if (range == 10)
            return Actors.Where(a => a.Active && (a.Data.Slot < 35) != (attacker.Data.Slot < 35))
                .OrderBy(a => a.Position.Y).ThenBy(a => a.Position.X).LastOrDefault();
        var offsets = CombatEngine.OrderedOffsets(range);
        for (int i = offsets.Length-1; i >= 0; i--)
        {
            var (x,y) = offsets[i];
            var target = World.OccupantAt((from.X+x,from.Y+y));
            if (target is { Active:true } && (attacker.Data.Slot < 35) != (target.Data.Slot < 35)) return target;
        }
        return null;
    }

    public IReadOnlyList<CombatHit> Strike(BattleActor attacker,BattleActor defender) =>
        ResolveAttack(attacker,defender).SelectMany(round => round.Hits).ToArray();

    internal List<AttackRound> ResolveAttack(BattleActor attacker,BattleActor defender)
    {
        var rounds = new List<AttackRound>();
        List<CombatHit>? strikes = null;
        var before = EventUnits();
        bool guided = false;
        while (attacker.Active && (attacker.Status & 8) == 0 && CanAttack(attacker,defender))
        {
            attacker.Face(attacker.Position,defender.Position);
            defender.Face(defender.Position,attacker.Position);
            int person = attacker.Data.BattleId, target = defender.Data.BattleId;
            if (attacker == Selected) World.Tables.SecondStrike = false; // player command, including guided follow-ups
            var technique = combat.RollCommandTechnique(person,target);
            if (technique == AttackTechnique.HammerBarrage)
            {
                rounds.Add(HammerAttack(attacker,defender));
                strikes = null;
            }
            else
            {
                var volley = combat.CommandStrike(person,target,Terrain(attacker.Position),Terrain(defender.Position),
                    defender.Position.X-attacker.Position.X,defender.Position.Y-attacker.Position.Y,technique);
                if (volley.Count == 0) break;
                if (strikes == null)
                {
                    strikes = [];
                    rounds.Add(new(strikes));
                }
                strikes.AddRange(volley);
                RememberAttack(volley);
            }
            if (defender.HP != 0 || (guided && attacker != Selected) || combat.EquipmentEffect(attacker.Data.BattleId,46) == null) break;
            // The counter check prefers the striker's slot (0x406431). After a kill it cannot be a living enemy.
            if (FindPhysicalTarget(attacker,attacker.Position) is not {} next) break;
            defender = next;
            guided = true;
        }
        if (rounds.Count == 0) return rounds;
        RecordCombatResult(attacker,before);
        if (attacker == Selected)
        {
            if (Input == PlayerInput.RepeatAttack) Input = PlayerInput.Command;
            else if (Input == PlayerInput.Target && attacker.Available && (attacker.Status & 0x20) == 0 &&
                combat.EquipmentEffect(attacker.Data.BattleId,90).HasValue)
            {
                Input = PlayerInput.RepeatAttack;
                commandActor = attacker;
                variables[ScriptWorld.ActingPerson] = attacker.Data.PersonId;
            }
        }
        return rounds;
    }
}
