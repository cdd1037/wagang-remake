using System;
using System.Collections.Generic;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed partial class BattleSession
{
    private readonly Dictionary<int,int> killWeights = new();
    private int commandKills;
    private int commandKillPoints;

    private void LoadKillWeights(NativeResources engine)
    {
        for (int i = 0; i < 100; i++)
        {
            int address = 0x4dcc40 + i*4;
            killWeights.TryAdd(engine.WordAt(address),engine.ByteAt(address+3));
        }
    }

    private void RecordCombatResult(BattleActor source,OpeningEventUnit[] before)
    {
        foreach (var previous in before)
        {
            if (!previous.Active || combat.Health(previous.BattleId) != 0) continue;
            World.Memory.Set(10,1);
            if (source != Selected || Phase != OpeningPhase.Player || Actor(previous.BattleId).Data.Slot < 35) continue;
            // Keep the kill through any intervening retreat and count each newly fallen unit once.
            commandKills++;
            commandKillPoints += previous.PersonId >= 210 ? 1 : killWeights.GetValueOrDefault(previous.PersonId,3);
        }
    }

    // 0x4DCB09 runs after the path skills and before the next battle event.
    private void SettleCommandKills()
    {
        for (int i = 0; i < commandKillPoints; i++)
        {
            if (combat.RollPercent() >= 10) continue;
            int id = 3007 + combat.Roll(3);
            World.Memory.Set(id,World.Memory.Variable(id)+1);
        }
        if (World.Memory.Variable(3183) >= 4 && byId.TryGetValue(3,out var yuchi))
        {
            int cap = World.Field(3,8)!.Value + (yuchi.Equipment(2) switch { 67 => 15, 68 => 30, _ => 0 });
            combat.ChangeMagic(3,Math.Min(cap,yuchi.MP+5*commandKills)-yuchi.MP);
        }
        commandKills = commandKillPoints = 0;
    }
}
