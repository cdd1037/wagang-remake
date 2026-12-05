using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class AiObjectiveChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory);
        var escort = battle.Actor(35);
        var leader = battle.Actor(0);
        var enemy = battle.Actor(59);
        foreach (var actor in battle.Actors) actor.Presence = UnitPresence.Hidden;
        escort.Presence = leader.Presence = UnitPresence.OnMap;
        escort.Position = (4,7);
        leader.Position = (4,4);
        leader.AiMode = 0;
        leader.Destination = (4,5);
        battle.World.SetField(35,17,0);
        battle.Map.ScriptTerrain = (_,_) => 0;
        void Order(int mode,int target,int x,int y) => Play(battle,new EexSection("",[],
            [new(0,0x4e,[0,35,0,0,0,0,0,mode,target,x,y])]),1);
        Order(6,65535,8,7);
        Order(5,0,0,0);
        var follow = battle.PlanAndMove(escort);
        Check(follow.Path.Count > 0 && follow.Target == null && escort.Position != leader.Destination &&
            Math.Abs(escort.Position.X-4)+Math.Abs(escort.Position.Y-4) == 1 && escort.AiMode == 4,
            "follow the live unit and leave its destination free");

        string path = Path.GetTempFileName();
        try
        {
            battle.Save(path);
            var saved = CampaignSession.FromSave(directory,path).Actor(35);
            Check(saved.Data.TargetPerson == 0 && saved.Destination == (8,7),"save both the active person and stored point");
        }
        finally { File.Delete(path); }

        battle.WriteLiveField(escort,31,0x80);
        escort.Position = (6,7);
        Order(6,65535,8,7);
        Order(6,65535,255,255);
        enemy.Position = (9,7);
        enemy.Presence = UnitPresence.OnMap;
        var action = battle.PlanAndMove(escort);
        Check(action.Path.Last() == (8,7) && escort.Data.TargetPerson == -1 && escort.AiMode == 3 &&
            action.Target == enemy && escort.Acted,"valid point clears the person and pass flag, invalid point preserves it, arrival permits attack");
        int address = 0x4b2c50+escort.Data.Slot*36+8;
        Check((battle.World.Memory.Read(address) & 0xffffff) == 0x0708ff,"script sees the current point and empty target slot");
        Order(5,0,0,0);
        leader.Presence = UnitPresence.Retired;
        battle.WriteLiveField(escort,31,0);
        battle.PlanAndMove(escort);
        Check(escort.Data.TargetPerson == -1 && escort.AiMode == 1,"a missing escort target releases the unit to active AI");

        escort.Position = (2,7);
        enemy.Position = (4,7);
        Order(6,65535,14,7);
        battle.WriteLiveField(escort,31,0x80);
        battle.Map.ScriptTerrain = (_,y) => (byte)(y == 7 ? 0 : 255);
        var scripted = battle.PlanAiMovement(escort)!;
        Check(scripted.MovementCells == null && escort.Position == (2,7),"a forced trip has no preview and has not moved yet");
        var scriptedTarget = battle.CommitAiMovement(escort,scripted);
        Check(scripted.Path.Contains(enemy.Position) && escort.Position == (14,7) && escort.AiMode == 3 &&
            scriptedTarget == null && !escort.Acted,"a forced trip crosses the blocked corridor without a combat action");

        var field = new CampaignSession(directory,45,[new(0,20),new(8,20)]);
        Play(field,field.Events.Introduction,1);
        var defender = field.Actor(246);
        var attacker = field.Actor(0);
        attacker.Position = (22,20);
        field.AdvancePhase();
        field.AdvancePhase();
        Check(field.AutomaticOrder().Contains(defender) && defender.AiMode == 3,"S_22 passive defender receives a turn");
        defender.Status = 0x20;
        field.combat.RandomState = 512;
        var feared = field.PlanAndMove(defender);
        Check(defender.Position == (26,17) && feared.Path.Count == 0 && feared.Target == null &&
            field.PlannedStrategy == null && !defender.Acted,"fear leaves the passive defender in place without polling a landing event");
        defender.Status = 0;
        field.combat.RandomState = 512;
        var recovered = field.PlanAiMovement(defender)!;
        Check(defender.Position == (26,17) && !defender.Acted && recovered.MovementCells!.Contains((24,18)) &&
            !field.AiPreviewRange(defender).Contains(attacker.Position),"move preview uses the origin, before movement or action flags");
        var attackTarget = field.CommitAiMovement(defender,recovered);
        Check(recovered.Path.LastOrDefault() == (24,18) && attackTarget == attacker &&
            field.PlannedStrategy == null && defender.Acted,"without fear the same defender moves and attacks");
        var seed = field.combat.RandomState;
        int hp = attacker.HP;
        Check(field.AiPreviewRange(defender).Contains(attacker.Position) &&
            field.ForecastAiAction(defender,attacker) is { HitChance:not null } &&
            field.combat.RandomState == seed && attacker.HP == hp,"attack preview uses the destination without resolving combat");
    }
}
