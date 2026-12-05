using Wagang.Rules;
using static BattleFixture;

internal static class CommandPathChecks
{
    internal static void Run(string directory)
    {
        var game = new CampaignSession(directory,7,[new(15,15),new(16,15),new(3,15)]);
        var luo = game.Actor(15);
        var smith = game.Actor(16);
        var yuchi = game.Actor(3);
        var enemies = game.Actors.Where(a => a.Data.Slot >= 35 && a.Data.PersonId >= 210).Take(2).ToArray();
        foreach (var actor in game.Actors) actor.Presence = UnitPresence.Hidden;
        foreach (var actor in new[] {luo,smith,yuchi}.Concat(enemies)) actor.Presence = UnitPresence.OnMap;
        game.Map.ScriptTerrain = (_,_) => 0;
        luo.Position = (4,5);
        smith.Position = (5,5);
        yuchi.Position = (3,4);
        enemies[0].Position = (7,5);
        enemies[1].Position = (8,5);
        foreach (var enemy in enemies)
        {
            game.World.SetField(enemy.Data.PersonId,7,3000);
            game.combat.RestoreHealth(enemy.Data.PersonId);
            enemy.Status = 8;
        }
        game.World.SetField(15,17,6);
        game.World.SetField(15,26,47);
        int target = enemies[0].Data.PersonId;
        int Preview() => game.combat.PreviewDamage(15,target,0,0);
        int original = Preview();
        void Move(BattleActor actor,(int X,int Y) to)
        {
            actor.Acted = false;
            game.Select(actor);
            Check(game.PickDestination(to) is {Count:2},"walk through a friendly unit");
        }
        Move(luo,(6,5));
        Check(Preview() == original*110/100*110/100,"charge compounds per axis displacement");
        game.Cancel();
        Check(luo.Position == (4,5) && Preview() == original,"cancel discards the command path");

        game.World.Memory.Write(0x55ac48,15);
        for (int i=0; i<5; i++) game.World.SetField(16,2+i,350);
        game.World.SetField(16,7,501); // Nonzero high word in each of the five unaligned reads.
        game.World.Memory.Set(3183,4);
        game.combat.ChangeMagic(3,-255);
        foreach (var enemy in enemies) game.combat.LoseHealth(enemy.Data.PersonId,enemy.HP-1);
        Move(luo,(6,5));
        game.PickAttack();
        game.Strike(luo,enemies[0]);
        Check(enemies.All(e => e.HP == 0) && yuchi.MP == 0,"piercing kills precede command rewards");
        game.combat.RandomState = 55; // After 波若, both shard draws succeed and select 人.
        var boruo = game.FinishPlayerAction().OfType<BoruoEffect>().Single();
        Check(boruo.Unit == smith && boruo.Grew && smith.Buff(boruo.Stat) == 6 &&
            game.World.Field(16,2+boruo.Stat) == 351,"波若 grants the actual stat word and strong buff");
        Check(yuchi.MP == Math.Min(10,yuchi.MaxMP) && game.World.Memory.Variable(3009) == 2,
            "later battle pays both kills after path RNG");

        smith.Position = (3,5);
        yuchi.Position = (4,5);
        game.World.SetField(3,20,23);
        game.World.SetField(3,21,9);
        game.World.SetField(3,22,249);
        game.World.Memory.Write(0x55ac60,16);
        Move(smith,(5,5));
        game.combat.RandomState = 42; // Weapon roll.
        var forged = game.FinishPlayerAction().OfType<ForgingEffect>().Single();
        Check(forged.Unit == yuchi && forged.Leveled && yuchi.EquipmentLevel(0) == 10 &&
            yuchi.EquipmentExperience(0) == 255,"锻造 raises the passed ally's treasure to its final level");
        Check(game.World.Memory.Variable(3009) == 2 && yuchi.MP == Math.Min(10,yuchi.MaxMP),
            "waiting does not pay for the previous kills again");

        game.World.SetField(15,26,85); // 六军镜·阴阳
        luo.Position = (4,5);
        smith.Position = (5,5);
        yuchi.Position = (7,5);
        Move(luo,(6,5));
        var firstPath = game.FinishPlayerAction().OfType<BoruoEffect>().Single();
        Check(firstPath.Unit == smith && game.Input == PlayerInput.RepeatMove && !luo.Acted && !game.CanSave,
            "the first path settles before the second move");
        Check(game.PickDestination((8,5)) is { Count:2 },"second move gets its own movement budget");
        var secondPath = game.FinishPlayerAction().OfType<BoruoEffect>().Single();
        Check(secondPath.Unit == yuchi && luo.Position == (8,5) && luo.Acted && game.CanSave &&
            (game.World.Field(15,31) & 6) == 6,"second move settles its own path then ends the action");
        luo.Acted = false;
        game.Select(luo);
        game.PickDestination(luo.Position);
        game.FinishPlayerAction();
        Check(game.Input == PlayerInput.RepeatMove,"waiting in place still grants the extra move");
        game.Cancel();
        Check(luo.Acted && luo.Position == (8,5) && game.Selected == null,"declining the move ends the action in place");
    }
}
