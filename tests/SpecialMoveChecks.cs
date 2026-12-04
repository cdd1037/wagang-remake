using Wagang.Rules;
using static BattleFixture;

internal static class SpecialMoveChecks
{
    internal static void Run(string directory)
    {
        var battle = new BattleSession(directory,7,[new(0,15),new(1,15),new(3,15),new(8,15),new(17,15)]);
        var enemies = battle.Actors.Where(a => a.Data.Slot >= 35).Take(2).ToArray();
        var target = enemies[0];
        var extra = enemies[1];
        var command = new BattleCommand(BattleCommandKind.Special);
        battle.Map.ScriptTerrain = (_,_) => 0;
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        foreach (var enemy in enemies)
        {
            enemy.Presence = UnitPresence.OnMap;
            battle.World.SetField(enemy.Data.PersonId,7,9999);
            battle.combat.RestoreHealth(enemy.Data.PersonId);
        }
        target.Position = (6,5);
        extra.Position = (7,5);
        BattleActor Prepare(int person)
        {
            var actor = battle.Actor(person);
            actor.Presence = UnitPresence.OnMap;
            actor.Position = (5,5);
            actor.Acted = false;
            battle.combat.ChangeMagic(person,255);
            battle.Select(actor);
            battle.PickDestination(actor.Position);
            return actor;
        }
        SpecialAttack Execute(BattleActor actor)
        {
            Check(battle.SelectCommand(command) == null,"select special for "+actor.Data.Name);
            var result = battle.UseCommand(target.Position).Special!;
            battle.FinishPlayerAction();
            actor.Presence = UnitPresence.Hidden;
            return result;
        }
        battle.World.Memory.Write(0x55ac0c,1);
        var hero = Prepare(0);
        var dragon = Execute(hero);
        Check(dragon.After.Select(b => b.Stat).SequenceEqual(new[] {0,0,3,3}) && hero.Buff(3) == 6 && target.Buff(3) == 0,
            "only unlocked dragon stages change after the blow");
        battle.World.Memory.Set(3974,3);
        var whip = Execute(Prepare(3));
        Check(whip.Before.Select(b => b.Stat).SequenceEqual(new[] {0,1}),"dynamic whip raises attack and defense before striking");
        var axe = Prepare(1);
        Check(battle.SelectCommand(command) != null,"axes require the teaching flag");
        battle.World.Memory.Write(0x55ac04,1);
        battle.World.Memory.Set(3185,3);
        battle.World.SetField(1,20,25);
        battle.World.SetField(1,21,5);
        int mp = axe.MP;
        Check(battle.SelectCommand(command) == null && battle.ForecastAt(target.Position)?.HitChance == 70,"trained axe hit forecast");
        battle.Cancel();
        Check(axe.MP == mp && !axe.Acted,"cancelling special targeting spends nothing");
        Check(Execute(axe).Hits.Count(h => !h.Secondary) == 3,"three independent axe blows against a survivor");
        Prepare(1);
        target.Status = 8;
        battle.combat.LoseHealth(target.Data.PersonId,target.HP-1);
        Check(Execute(axe).Hits.Count(h => !h.Secondary) == 1 && battle.World.Memory.Variable(10) == 1,
            "a lethal axe ends the sequence and triggers the retreat event");
        battle.combat.RestoreHealth(target.Data.PersonId);
        var qin = Prepare(8);
        battle.World.SetField(8,17,43);
        battle.World.Memory.Set(3981,8);
        target.Position = (7,5);
        extra.Position = (8,5);
        var mace = Execute(qin);
        Check(mace.Move == SpecialMove.SpinningMace && mace.Hits.Any(h => h.Secondary && h.Defender == extra.Data.PersonId) &&
            extra.Buff(0) == 0 && extra.Buff(1) == 0,"two-cell mace reaches and weakens the enemy behind the target");
        target.Position = (6,5);
        var hammer = Prepare(17);
        int Damage(bool special) => battle.combat.PreviewDamage(17,target.Data.PersonId,0,0,special);
        battle.World.SetField(target.Data.PersonId,3,9999);
        Check(Damage(true) > Damage(false) && Execute(hammer).Hits.Count(h => !h.Secondary) == 1,
            "three-hammer animation resolves one defense-piercing blow");
    }
}
