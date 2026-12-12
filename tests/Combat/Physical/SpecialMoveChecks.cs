using Wagang.Rules;
using static BattleFixture;

internal static class SpecialMoveChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory,7,[new(0,15),new(1,15),new(3,15),new(8,15),new(17,15),
            new(5,15),new(7,15),new(19,15),new(26,15)]);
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
        BattleActor Prepare(int person,(int X,int Y)? destination = null)
        {
            var actor = battle.Actor(person);
            actor.Presence = UnitPresence.OnMap;
            actor.Position = (5,5);
            actor.Acted = false;
            battle.combat.ChangeMagic(person,255);
            battle.Select(actor);
            battle.PickDestination(destination ?? actor.Position);
            return actor;
        }
        SpecialAttack Execute(BattleActor actor)
        {
            Check(battle.CanSelectSpecial() && battle.SelectCommand(command) == null,"select special for "+actor.Data.Name);
            var result = battle.UseCommand(actor.Data.PersonId == 7 ? actor.Position : target.Position).Special!;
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
        Check(!battle.CanSelectSpecial() && battle.SelectCommand(command) != null,"axes require the teaching flag");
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
        target.Position = (5,8);
        extra.Position = (8,5);
        Check(!battle.CanSelectSpecial() && battle.SelectCommand(command) == "范围内没有敌军部队。",
            "disable the mace when all enemies are out of range");
        target.Position = (7,5);
        Check(!battle.CanAttack(qin,target) && battle.CanSelectSpecial(),"the mace can reach beyond normal attack range");
        battle.combat.ChangeMagic(8,-1);
        Check(battle.CanSelectSpecial() && battle.SelectCommand(command) == "MP未满","check MP only on click");
        battle.combat.ChangeMagic(8,1);
        var mace = Execute(qin);
        Check(mace.Move == SpecialMove.SpinningMace && mace.Hits.Any(h => h.Secondary && h.Defender == extra.Data.PersonId) &&
            extra.Buff(0) == 0 && extra.Buff(1) == 0,"two-cell mace reaches and weakens the enemy behind the target");
        target.Position = (6,5);
        var hammer = Prepare(17);
        int Damage(bool special) => battle.combat.PreviewDamage(17,target.Data.PersonId,0,0,special);
        battle.World.SetField(target.Data.PersonId,3,9999);
        Check(Damage(true) > Damage(false) && Execute(hammer).Hits.Count(h => !h.Secondary) == 1,
            "three-hammer animation resolves one defense-piercing blow");
        extra.Position = (7,5);
        var rider = Prepare(5);
        var charge = Execute(rider);
        Check(charge.Hits.Any(h => h.Secondary && h.Defender == extra.Data.PersonId) && rider.Position == (8,5) &&
            charge.After.Select(b => b.Stat).SequenceEqual(new[] {5,1,3}),"charge strikes the line and rides through it");
        var far = battle.Actors.First(u => u.Data.Slot >= 35 && u != target && u != extra);
        far.Position = (8,5);
        far.Presence = UnitPresence.OnMap;
        battle.World.SetField(far.Data.PersonId,7,9999);
        battle.combat.RestoreHealth(far.Data.BattleId);
        var friend = battle.Actor(8);
        foreach (var middle in new[] {UnitPresence.OnMap,UnitPresence.Hidden,UnitPresence.Retired})
        {
            extra.Presence = middle;
            battle.combat.LoseHealth(extra.Data.BattleId,extra.HP);
            friend.Position = (7,5);
            friend.Presence = middle == UnitPresence.Retired ? UnitPresence.OnMap : UnitPresence.Hidden;
            int hp = far.HP;
            var line = Execute(Prepare(5));
            Check(!line.Hits.Any(h => h.Defender == extra.Data.BattleId) &&
                (line.Hits.Any(h => h.Defender == far.Data.BattleId) && far.HP < hp) == (middle == UnitPresence.OnMap),
                "only an occupied enemy slot continues charge damage, without hitting a fallen unit again");
            Check(rider.Position == (middle == UnitPresence.OnMap ? (9,5) : middle == UnitPresence.Hidden ? (7,5) : (5,5)),
                "charge lands after the enemy line, in the first gap, or stays behind a friendly blocker");
        }
        far.Presence = friend.Presence = UnitPresence.Hidden;
        extra.Presence = UnitPresence.OnMap;
        battle.combat.RestoreHealth(extra.Data.BattleId);
        extra.Position = (6,6);
        target.Status = 0x4a;
        var sweep = Execute(Prepare(26));
        Check(sweep.Hits.Where(h => !h.Secondary).Select(h => h.Defender).SequenceEqual(new[] {extra.Data.PersonId,target.Data.PersonId})
            && target.Position == (7,5) && extra.Position == (7,6) && (target.Status & 0x4a) == 0,"sweep strikes in reverse then pushes forward");
        target.Position = (8,5);
        var luo = Prepare(19,(7,5));
        target.Status = 0x4a;
        var spear = Execute(luo);
        Check(spear.Approach.Count == 2 && luo.Position == (5,5) && target.Position == (6,5) &&
            spear.Approach[1].ClearedStatus == 0x4a && target.Buff(5) == 0,"returning spear leads the target back along the chosen trail");
        Check(!Execute(Prepare(19)).Banner,"stationary returning spear uses the plain blow");
        var wu = Prepare(7);
        target.Position = (8,5);
        int full = wu.MP;
        Check(!battle.CanSelectSpecial() && battle.SelectCommand(command) != null && wu.MP == full,"empty automatic sweep spends nothing");
        extra.Position = (5,4);
        target.Position = (6,5);
        var nearby = Execute(wu);
        Check(nearby.Hits.Where(h => !h.Secondary).Select(h => h.Defender).SequenceEqual(new[] {extra.Data.PersonId,target.Data.PersonId})
            && nearby.Hits.All(h => !h.Critical) && wu.MP == 0,"automatic sweep resolves neighbours in order");
        var sweeper = Prepare(26);
        extra.Position = (6,6);
        target.Status = 8;
        battle.combat.LoseHealth(target.Data.PersonId,target.HP-1);
        battle.World.Memory.Write(0x409191+sweeper.Data.ClassId,1,1);
        battle.World.SetField(26,21,1);
        battle.World.SetField(26,22,0);
        var overlapping = Execute(sweeper);
        Check(overlapping.Hits.Count(h => h.Defender == target.Data.PersonId) == 1 &&
            overlapping.Hits.Any(h => h.Defender == target.Data.PersonId && h.Secondary && h.RemainingHP == 0) &&
            overlapping.Hits[^1].Growth!.Any(g => g.Person == 26 && g.After.Experience == g.Before.Experience &&
                g.After.WeaponExperience == g.Before.WeaponExperience+1),"a fallen sweep target grants only weapon experience on its later turn");
    }
}
