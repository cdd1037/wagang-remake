using System;
using System.Collections.Generic;

namespace Wagang.Rules;

internal abstract record PathSkillEffect(BattleActor Unit);
internal sealed record BoruoEffect(BattleActor Unit,int Stat,bool BuffChanged,bool Grew) : PathSkillEffect(Unit);
internal sealed record ForgingEffect(BattleActor Unit,int Slot,bool Leveled) : PathSkillEffect(Unit);

internal sealed partial class CampaignSession
{
    // 0x4D8D95 reads the common player path, even for a helper or counterattacker.
    private int ChargeDistance(int person)
    {
        if (commandPath.Count == 0) return 0;
        var position = Actor(person).Position;
        return Math.Max(Math.Abs(position.X-origin.X),Math.Abs(position.Y-origin.Y));
    }

    private IReadOnlyList<PathSkillEffect> ApplyPathSkill(BattleActor actor)
    {
        int steps = commandPath.Count;
        if (steps < 2) return [];
        int person = actor.Data.PersonId;
        bool enabled = person switch
        {
            15 => (byte)World.Memory.Read(0x55ac48) != 0,
            16 => (byte)World.Memory.Read(0x55ac60) != 0,
            _ => false
        };
        if (!enabled) return [];

        var effects = new List<PathSkillEffect>();
        int chance = 10/(steps-1);
        for (int i = steps-1; i >= 0; i--)
        {
            var cell = i == 0 ? origin : commandPath[i-1];
            if (World.OccupantAt(cell) is not {} target) continue;
            if (person == 15)
            {
                var effect = combat.ApplyBoruo(target,chance);
                effects.Add(effect);
                if (!effect.Grew) chance = 0;
            }
            else if (combat.ApplyForging(target) is {} forging)
                effects.Add(forging);
        }
        return effects;
    }
}

internal sealed partial class CombatEngine
{
    internal Func<int,int>? ChargeDistance { private get; set; }

    internal BoruoEffect ApplyBoruo(BattleActor target,int chance)
    {
        var unit = units[target.Data.BattleId];
        int stat = Roll(5);
        bool changed = unit.Buffs[stat] != 6;
        unit.Buffs[stat] = 6;
        int word = (ushort)unit.Stats[stat];
        // 0x4D921D tests the signed word, but subtracts the unaligned DWORD.
        // After morale (+0x19) come a padding byte and the first byte of base HP (+0x1C).
        int next = stat < 4 ? unit.Stats[stat+1] : (byte)unit.BaseHealth << 8;
        uint dword = (uint)(word | next << 16);
        uint factor = (short)word <= 300 ? 100u : (short)word <= 400 ? unchecked(400u-dword) : 0;
        bool grew = RollPercent() < unchecked((uint)chance*factor)/100;
        if (grew) unit.Stats[stat] = (ushort)(word+1);
        return new(target,stat,changed,grew);
    }

    internal ForgingEffect? ApplyForging(BattleActor target)
    {
        var gear = units[target.Data.BattleId].Gear;
        int slot = RollPercent() < 50 ? 1 : 0;
        int level = gear.Level(slot);
        return gear.Forge(slot) ? new(target,slot,gear.Level(slot) != level) : null;
    }
}
