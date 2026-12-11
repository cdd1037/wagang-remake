using Wagang.Rules;
using static BattleFixture;

internal static class MovementGearChecks
{
    internal static void Run(string directory)
    {
        CheckOccupiedMovementCells(directory);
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

    private static void CheckOccupiedMovementCells(string directory)
    {
        var battle = new CampaignSession(directory,7,[new(0,15),new(11,15),new(13,15)]);
        var hero = battle.Actor(0);
        var teammate = battle.Actor(11);
        var ally = battle.Actors.First(a => a.Data.Side == 1);
        var enemy = battle.Actors.First(a => a.Data.Side >= 2);
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        hero.Presence = teammate.Presence = ally.Presence = enemy.Presence = UnitPresence.OnMap;
        hero.Position = (1,5);
        teammate.Position = (2,5);
        ally.Position = (3,5);
        enemy.Position = (6,5);
        battle.Map.ScriptTerrain = (_,y) => y == 5 ? (byte)0 : (byte)5;
        battle.World.SetField(0,17,21);

        battle.Select(hero);
        Check(battle.MovementCells.Contains(teammate.Position) && battle.MovementCells.Contains(ally.Position) &&
            !battle.MovementCells.Contains(enemy.Position),"movement overlay includes both friendly sides and excludes enemy occupants");
        Check(battle.PickDestination(teammate.Position) == null && battle.PickDestination(ally.Position) == null,
            "highlighted friendly occupants cannot be selected as destinations");
        Check(battle.PickDestination((4,5))?.SequenceEqual([(2,5),(3,5),(4,5)]) == true,
            "a legal path can pass through both friendly sides");
        battle.Cancel();

        ally.AiMode = 4;
        ally.Destination = (0,5);
        var move = battle.PlanAiMovement(ally);
        Check(move?.MovementCells?.Contains(teammate.Position) == true &&
            move.MovementCells.Contains(hero.Position) && move.Decision.Destination == (0,5),
            "AI previews include friendly occupants while movement ends on a free cell");
    }
}
