using System;

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    private int CountFormationMembers(int person)
    {
        var unit = Actor(person);
        int count = 0;
        foreach (var (dx,dy) in AttackNeighbors)
        {
            var cell = (X:unit.Position.X+dx,Y:unit.Position.Y+dy);
            if ((uint)cell.X >= Map.Columns || (uint)cell.Y >= Map.Rows) continue;
            var member = World.OccupantAt(cell);
            if (member != null && (member.Data.Slot < 35) == (unit.Data.Slot < 35) &&
                member.Data.Family == unit.Data.Family && (member.Status & (8 | 0x40)) == 0)
                count++;
        }
        return count;
    }
}

internal sealed partial class ScriptWorld
{
    // The native occupancy lookup uses slot order and retains a unit until its retreat step.
    internal BattleActor? OccupantAt((int X,int Y) cell)
    {
        foreach (var unit in slots)
            if (unit?.Presence == UnitPresence.OnMap && unit.Position == cell) return unit;
        return null;
    }
}

internal sealed partial class CombatEngine
{
    internal Func<int,int>? FormationMembers { private get; set; }

    private int FormationStat(Combatant unit,int stat)
    {
        int value = stat == Attack ? unit.AttackBeforeDifficulty : unit.StatBeforeDifficulty(stat);
        int cls = unit.Deployment.ClassId;
        bool formed = stat switch
        {
            Attack => cls is 46 or 47,
            Defense => cls is 39 or 46,
            Agility => cls is >= 18 and <= 20,
            _ => false
        };
        if (formed && FormationMembers != null)
            value += value*15*FormationMembers(unit.Deployment.BattleId)/100;
        return unit.ScaleStat(value);
    }
}
