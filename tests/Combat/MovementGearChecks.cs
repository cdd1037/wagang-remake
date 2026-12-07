using Wagang.Rules;
using static BattleFixture;

internal static class MovementGearChecks
{
    internal static void Run(string directory)
    {
        var battle = StartBattle(directory);
        var rider = battle.Actor(0);
        var enemy = battle.Actor(59);
        foreach (var unit in battle.Actors.Where(a => a != rider)) unit.Presence = UnitPresence.Hidden;
        rider.Position = (1,5);
        battle.World.SetField(0,17,21); // Cavalry family 7 spends three points in swamp.
        byte terrain = 10;
        battle.Map.ScriptTerrain = (x,y) => y == 5 ? terrain : (byte)5;
        int Reach(int accessory)
        {
            battle.World.SetField(0,26,accessory);
            battle.Select(rider);
            Check(battle.MovementCells.All(cell => cell.Y == 5),"equipment preserves impassable terrain");
            int last = battle.MovementCells.Max(cell => cell.X);
            battle.Cancel();
            return last;
        }
        Check(Reach(255) == 3 && Reach(61) == 4 && battle.TerrainPercent(rider) == 100 && Reach(62) == 7,
            "swamp costs three, two with 黄骠马, one with 虎类豹");
        terrain = 0;
        Check(Reach(63) == 9 && new OfficerReading(battle.World,0).BaseMovement == 8 && rider.Movement == 8,
            "movement accessory adds two to the report and the reachable budget");
        enemy.Presence = UnitPresence.OnMap;
        enemy.Position = (3,6);
        Check(Reach(255) == 3 && Reach(60) == 7,"突击移动 crosses an enemy zone of control");
        enemy.Position = (4,5);
        Check(Reach(60) == 3,"突击移动 cannot pass or stop on an enemy");
        rider.Position = (3,6);
        enemy.Position = (1,5);
        enemy.AiMode = 4;
        enemy.Destination = (6,5);
        battle.World.SetField(59,26,60);
        Check(battle.PlanAndMove(enemy).Path.Last() == (6,5),"AI uses the same mounted route through a zone of control");
    }
}
