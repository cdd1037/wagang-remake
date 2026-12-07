using Wagang.Rules;
using static BattleFixture;

internal static class ReactivationChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory);
        var caster = battle.Actor(0);
        var ally = battle.Actors.First(a => a.Data.Side == 1);
        var enemy = battle.Actors.First(a => a.Data.Side >= 2);
        foreach (var a in battle.Actors) a.Presence = UnitPresence.Hidden;
        foreach (var a in new[] { caster,ally,enemy }) a.Presence = UnitPresence.OnMap;
        caster.Position = (5,5);
        ally.Position = (6,6);
        enemy.Position = (4,5);
        var spell = battle.strategies[57];
        battle.World.SetField(0,8,200);
        battle.combat.ChangeMagic(0,200);
        int mp = caster.MP, cost = battle.StrategyCost(caster,spell,caster.Position);
        int slotFlag = ScriptWorld.ReactivationUsed+caster.Data.Slot;
        int enemySlotFlag = ScriptWorld.ReactivationUsed+enemy.Data.Slot;
        int Flags(CampaignSession game,int address) => (byte)game.World.Memory.Read(address);
        battle.Select(caster);
        battle.PickDestination(caster.Position);
        var command = new BattleCommand(BattleCommandKind.Strategy,57);
        foreach (int id in new[] { 44,45,57 })
        {
            battle.strategies[id].LearningLevels[caster.Data.ClassId] = 1;
            Check(battle.SelectCommand(new(BattleCommandKind.Strategy,id)) == null,$"strategy {id} can open its target picker");
            var self = battle.UseCommand(caster.Position);
            Check(self is { Completed:false, ReopenStrategies:true, RefusalSound:2, Text:"不能对自己使用。" } &&
                Flags(battle,slotFlag) == 0 && caster.MP == mp && battle.Input == PlayerInput.Command,
                $"strategy {id} requests SE 2 and reopens the list without spending a use");
        }
        Check(battle.SelectCommand(command) == null && battle.UseCommand(enemy.Position) is { Completed:false, RefusalSound:null } &&
            battle.CanCastAt(caster,caster.Position,spell,ally),"player may choose an unspent ally, including diagonally");
        battle.World.SetField(ally.Data.PersonId,31,0x46);
        var cast = battle.UseCommand(ally.Position).Cast;
        Check(cast?.Impacts.Single().Reactivates == true && Flags(battle,slotFlag) == 1 && ally.Acted &&
            caster.MP == mp,"战备 reserves the caster slot before the target animation");
        battle.FinishCast(cast!);
        battle.FinishCast(cast!);
        battle.FinishPlayerAction();
        Check(battle.World.Field(ally.Data.PersonId,31) == 0x40 && caster.MP == mp-cost,
            "settlement restores the ally's action and charges the caster exactly once");

        using var files = new TestFiles();
        string path = files.PathFor();
        battle.Save(path);
        var loaded = CampaignSession.FromSave(directory,path);
        var loadedCaster = loaded.Actor(0);
        loaded.strategies[57].LearningLevels[loadedCaster.Data.ClassId] = 1;
        loadedCaster.Acted = false; // A second strategist restored the first caster's action.
        loaded.Select(loadedCaster);
        loaded.PickDestination(loadedCaster.Position);
        Check(Flags(loaded,slotFlag) == 1 && loaded.SelectCommand(command) == "不能再用了！",
            "loading and receiving another action preserve the caster's limit");
        loaded.Cancel();
        loaded.World.Memory.Write(enemySlotFlag,1,1);
        loaded.AdvancePhase();
        _ = loaded.StartPhaseEffects().ToArray();
        Check(Flags(loaded,slotFlag) == 1 && Flags(loaded,enemySlotFlag) == 1,"friend phase preserves both sides");
        loaded.AdvancePhase();
        _ = loaded.StartPhaseEffects().ToArray();
        Check(Flags(loaded,slotFlag) == 1 && Flags(loaded,enemySlotFlag) == 0,"enemy phase resets enemy slots");
        loaded.AdvancePhase();
        _ = loaded.StartPhaseEffects().ToArray();
        Check(Flags(loaded,slotFlag) == 0,"new player phase clears the caster's limit");

        // Isolate the AI's strategy choice from attacks and other learned strategies.
        caster.Position = (2,2);
        var partner = battle.Actors.First(a => a != enemy && a.Data.Side >= 2);
        partner.Presence = UnitPresence.OnMap;
        partner.Position = (5,5);
        partner.Data = partner.Data with { Family = 0 };
        partner.AiMode = 1;
        enemy.AiMode = 2;
        enemy.Status = 0x20;
        ally.Presence = UnitPresence.Hidden;
        foreach (var s in battle.strategies) s.LearningLevels[enemy.Data.ClassId] = (byte)(s.Id == 57 ? 1 : 0);
        battle.World.SetField(enemy.Data.PersonId,8,200);
        battle.combat.ChangeMagic(enemy.Data.PersonId,200);
        Check(!battle.CanCastAt(enemy,enemy.Position,spell,partner),"AI skips an ally that has not acted");
        battle.Map.ScriptTerrain = (x,y) => (byte)((x,y) == partner.Position ? 18 : 0);
        battle.AdvancePhase();
        battle.AdvancePhase();
        // Record the ally's move after the phase reset clears its action flags.
        battle.World.SetField(partner.Data.PersonId,31,4);
        foreach (int status in new[] { 8,0x40 })
        {
            partner.Status = status;
            var blocked = battle.PlanAndMove(enemy);
            Check(blocked.Target == null && battle.PlannedStrategy == null && !enemy.Acted,
                "AI skips 战备 when the moved ally would still be unable to act");
        }
        partner.Status = 0;
        using var order = battle.AutomaticOrder().GetEnumerator();
        Check(order.MoveNext() && order.Current == enemy,"skip the moved ally's earlier place in the phase");
        var plan = battle.PlanAndMove(enemy);
        Check(plan.Target == partner && battle.PlannedStrategy == 57,"AI scores and selects a moved-only ally");
        var automatic = battle.ExecutePlannedStrategy(enemy,partner);
        Check(automatic != null,"AI can execute its chosen 战备");
        battle.FinishCast(automatic!);
        Check(battle.World.Field(partner.Data.PersonId,31) == 0 && Flags(battle,enemySlotFlag) == 1,
            "AI restores the action and spends its own slot limit");
        Check(order.MoveNext() && order.Current == partner,"战备 restarts the order and reaches the restored ally");

        var next = new CampaignSession(directory,7,[new(0,38),new(137,38)]);
        battle.World.CopyCampaignTo(next.World,[0]);
        Check(Flags(next,slotFlag) == 0,"battle-local 战备 flags do not follow the army to the next deployment");
        var newCaster = next.Actor(0);
        var immune = next.Actor(137);
        newCaster.Position = (5,5);
        immune.Position = (6,5);
        newCaster.Presence = immune.Presence = UnitPresence.OnMap;
        immune.Acted = true;
        next.strategies[57].LearningLevels[newCaster.Data.ClassId] = 1;
        next.World.SetField(0,8,200);
        next.combat.ChangeMagic(0,200);
        next.Select(newCaster);
        next.PickDestination(newCaster.Position);
        Check(next.SelectCommand(command) == null,"战备 is available on the new deployment");
        var miss = next.UseCommand(immune.Position).Cast;
        Check(miss?.Impacts.Single().Description == "未命中" && Flags(next,slotFlag) == 1,
            "a target's strategy immunity does not refund the caster's use");
        next.FinishCast(miss!);
        Check(immune.Acted,"a missed 战备 leaves the target's action spent");
    }
}
