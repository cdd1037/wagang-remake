using Wagang.Rules;
using static BattleFixture;

internal static class AilmentStrategyChecks
{
    internal static void Run(string directory)
    {
        var battle = new BattleSession(directory,7,[new(22,10),new(137,10)]);
        var caster = battle.Actor(22);
        var immune = battle.Actor(137);
        var foes = battle.Actors.Where(u => u.Data.Side >= 2 && u.Data.ClassId < 39).Take(2).ToArray();
        var target = foes[0];
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        caster.Presence = target.Presence = UnitPresence.OnMap;
        caster.Position = (5,5);
        target.Position = (6,5);
        battle.World.SetField(22,8,200);
        battle.World.SetField(target.Data.PersonId,7,500);
        void Cast(int id,uint seed)
        {
            caster.Acted = false;
            battle.combat.ChangeMagic(22,200);
            var spell = battle.strategies[id];
            spell.LearningLevels[caster.Data.ClassId] = 1;
            battle.Select(caster);
            battle.PickDestination(caster.Position);
            Check(battle.SelectCommand(new(BattleCommandKind.Strategy,id)) == null,spell.Name);
            int hp = target.HP, status = target.Status;
            battle.combat.RandomState = seed;
            var cast = battle.UseCommand(target.Position).Cast;
            Check(cast != null && target.HP == hp && target.Status == status,"ailment and damage wait for presentation");
            battle.FinishCast(cast!);
            battle.FinishPlayerAction();
        }
        static uint SeedFor(int chance,bool status,bool damage)
        {
            for (uint seed = 0; seed < 10000; seed++)
            {
                uint state = seed;
                bool first = OpeningCombat.ScriptRoll(ref state,100) < chance;
                bool second = OpeningCombat.ScriptRoll(ref state,100) < chance;
                if (first == status && second == damage) return seed;
            }
            throw new InvalidOperationException("No independent-roll fixture");
        }
        foreach (var (id,bit) in new[] { (31,8),(32,8),(33,16),(34,16),(35,2),(36,2),(37,4) })
        {
            target.Status = 0;
            battle.combat.RestoreHealth(target.Data.PersonId);
            int chance = battle.SpellHitChance(caster,battle.strategies[id],target);
            Cast(id,SeedFor(chance,true,false));
            Check(target.Status == bit && target.HP == target.MaxHP,"landed ailment without damage: "+id);
            if (id is < 33 or > 36) continue;
            target.Status = 0;
            Cast(id,SeedFor(chance,false,true));
            Check(target.Status == 0 && target.HP < target.MaxHP,"damage without ailment: "+id);
        }

        target.Status = 0;
        foes[1].Presence = UnitPresence.OnMap;
        foes[1].Position = (6,6);
        foes[1].Status = 8;
        battle.combat.LoseHealth(foes[1].Data.PersonId,foes[1].HP-1);
        Cast(36,SeedFor(battle.SpellHitChance(caster,battle.strategies[36],target),true,false));
        Check(target.Movement == 0 && foes[1].HP == 0 && foes[1].Status == 8,
            "area paralysis stops movement and skips the lethal secondary target");
        var trapped = target.Ai;
        Check((OpeningAi.StartPhase(trapped,60,() => 99).Status & 2) != 0 &&
            (OpeningAi.StartPhase(trapped,60,() => 0).Status & 2) == 0,"paralysis persists until its recovery roll succeeds");
        Check(battle.SpellHitChance(caster,battle.strategies[31],immune) == 0 &&
            battle.SpellHitChance(caster,battle.strategies[46],immune) == 0,"金刚 precedes confusion and guaranteed hit cases");

        int baseDamage = Math.Max(0,caster.Level+45+(battle.combat.Spirit(22)-battle.combat.Spirit(target.Data.PersonId))/3)
            * battle.World.Tables.StrategyPower(35)/100;
        Check(battle.PreviewStrategyAmount(caster,battle.strategies[35],target) == baseDamage + baseDamage/2,
            "徐茂功·秘计 adds half to the trap damage forecast");
    }
}
