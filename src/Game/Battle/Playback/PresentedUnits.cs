using System.Collections.Generic;
using System.Linq;
using Wagang.Rules;
using Cell = (int X,int Y);

namespace Wagang.Game;

// Combat resolves a command before its animation starts. Only fields awaiting playback are overridden.
internal sealed class PresentedUnits
{
    internal sealed class Frame
    {
        internal (int HP,int MaxHP)? Health;
        internal int? Status;
        internal Cell? Position;
        internal int? Facing;
        internal int? ActionFlags;
    }

    private readonly Dictionary<BattleActor,Frame> frames = [];
    internal Frame? Find(BattleActor unit) => frames.GetValueOrDefault(unit);
    internal Frame this[BattleActor unit]
    {
        get
        {
            if (!frames.TryGetValue(unit,out var frame))
            {
                frame = new();
                frames.Add(unit,frame);
            }
            return frame;
        }
    }

    internal void Clear() => frames.Clear();

    internal void BeginStrikes(CampaignSession battle,IReadOnlyList<AttackRound> rounds,SpecialAttack? special)
    {
        void RememberHealth(BattleActor unit,CombatReading reading) =>
            this[unit].Health ??= (reading.HP,reading.MaxHP);

        // Combat has already resolved the entire command. Keep each unit's earliest reading
        // on screen until its part of the playback, including during the siege notice.
        foreach (var round in rounds)
        {
            foreach (var change in round.Barrage?.OpeningGrowth ?? [])
                RememberHealth(battle.Actor(change.Person),change.Before);
            foreach (var hit in round.Hits)
            {
                var defender = battle.Actor(hit.Defender);
                RememberHealth(defender,hit.Before);
                this[defender].Status ??= hit.StatusBefore;
                if (hit.AttackerActionFlagsBefore is int flags)
                    this[battle.Actor(hit.Attacker)].ActionFlags ??= flags;
                if (hit.LifeDrain is {} drain)
                    RememberHealth(battle.Actor(drain.Person),drain.Before);
                foreach (var change in hit.Growth ?? [])
                    RememberHealth(battle.Actor(change.Person),change.Before);
                if (hit.Facing is not {} facing) continue;
                this[battle.Actor(hit.Attacker)].Facing ??= facing.AttackerBefore;
                this[defender].Facing ??= facing.DefenderBefore;
            }
            foreach (var status in round.Barrage?.Statuses ?? [])
                this[status.Unit].Status ??= status.Before;
        }
        if (special != null)
            foreach (var walk in special.Approach.Concat(special.Displacements))
                this[walk.Unit].Position ??= walk.From;
    }
}
