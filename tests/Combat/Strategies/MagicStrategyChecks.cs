using Wagang.Rules;
using static BattleFixture;

internal static class MagicStrategyChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory,7,[new(0,10),new(179,10)]);
        var caster = battle.Actor(0);
        var fang = battle.Actor(179);
        var enemy = battle.Actors.First(u => u.Data.Side >= 2 && u.Data.PersonId != 137);
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        caster.Presence = fang.Presence = enemy.Presence = UnitPresence.OnMap;
        caster.Position = (5,5);
        fang.Position = (5,6);
        enemy.Position = (6,5);
        foreach (var unit in new[] {caster,fang,enemy}) battle.World.SetField(unit.Data.PersonId,8,200);

        void Magic(BattleActor unit,int mp) => battle.World.SetField(unit.Data.PersonId,34,mp);
        void Select(int id)
        {
            caster.Acted = false;
            battle.strategies[id].LearningLevels[caster.Data.ClassId] = 1;
            battle.Select(caster);
            battle.PickDestination(caster.Position);
        }
        (StrategyCast Cast,BattleForecast Forecast) Cast(int id,BattleActor target)
        {
            Select(id);
            Check(battle.SelectCommand(new(BattleCommandKind.Strategy,id)) == null,"select MP strategy "+id);
            int hp = target.HP, mp = target.MP;
            uint rng = battle.combat.RandomState;
            var forecast = battle.ForecastAt(target.Position);
            Check(forecast != null && rng == battle.combat.RandomState,"MP forecast consumes no RNG");
            var cast = battle.UseCommand(target.Position).Cast;
            Check(cast != null && target.HP == hp && target.MP == mp,"MP effect waits for presentation");
            battle.FinishCast(cast!);
            battle.FinishPlayerAction();
            return (cast!,forecast!);
        }

        Magic(caster,caster.MaxMP);
        Magic(enemy,5);
        enemy.Status = 8;
        int health = enemy.HP;
        var (drain,preview) = Cast(22,enemy);
        Check(preview is { MagicChange:-5, HealthChange:0 } && enemy.MP == 0 && enemy.HP == health &&
            drain.AbsorbedMagic == 5 && caster.MP == caster.MaxMP,"暗鬼 caps at target MP and restores after the fee");
        Cast(22,enemy);
        Check(caster.MP == caster.MaxMP-2,"empty enemy MP still costs the discounted fee");

        foreach (var (id,initial,gain,cost) in new[] { (44,0,24,12),(45,170,30,24) })
        {
            Magic(caster,100);
            Magic(fang,initial);
            uint rng = battle.combat.RandomState;
            var (heal,forecast) = Cast(id,fang);
            Check(forecast.MagicChange == gain && heal.Impacts.Single().MagicChange == gain &&
                fang.MP == initial+gain && caster.MP == 100-cost && rng == battle.combat.RandomState,
                "MP support uses base cost for recovery without a hit roll: "+id);
        }

        battle.World.SetField(0,33,2);
        Select(62);
        Check(battle.SelectCommand(new(BattleCommandKind.Strategy,62)) == "ＨＰ不足。" &&
            !battle.CanCastAt(caster,caster.Position,battle.strategies[62],caster),"暝思 refuses at two HP");
        battle.Cancel();
        foreach (var (hp,mp,hpAfter,mpAfter) in new[] { (3,1,1,1),(50,100,1,123),(51,199,1,199) })
        {
            battle.World.SetField(0,33,hp);
            Magic(caster,mp);
            int exp = caster.Level*100+caster.Experience;
            var (meditate,forecast) = Cast(62,caster);
            Check(meditate.Impacts.Single().HealthChange == hpAfter-hp && forecast.HealthChange == hpAfter-hp &&
                caster.HP == hpAfter && caster.MP == mpAfter && caster.Level*100+caster.Experience == exp+10,
                "暝思 keeps one HP, rounds down, caps the recovery, then pays 房谋: "+hp);
        }

        fang.Presence = UnitPresence.Hidden;
        enemy.AiMode = 2;
        enemy.Status = 2 | 0x20;
        foreach (var spell in battle.strategies) spell.LearningLevels[enemy.Data.ClassId] = 0;
        battle.strategies[22].LearningLevels[enemy.Data.ClassId] = 1;
        Magic(enemy,40);
        Magic(caster,29);
        Check(battle.PlanAndMove(enemy).Target == null,"AI ignores 暗鬼 against less than 30 MP");
        Magic(caster,30);
        caster.Status = 8;
        int armour = caster.EquipmentExperience(1);
        battle.WriteLiveField(enemy,31,0);
        Check(battle.PlanAndMove(enemy).Target == caster && battle.PlannedStrategy == 22,"AI chooses 暗鬼 at one fifth MP");
        var attack = battle.ExecutePlannedStrategy(enemy,caster)!;
        battle.FinishCast(attack);
        Check(caster.MP < 30 && caster.HP == 1 && caster.EquipmentExperience(1) > armour,
            "MP drain earns target armour experience without damaging HP");

        var recipient = battle.Actors.First(u => u.Data.Side >= 2 && u.Data.Family == 9);
        recipient.Presence = UnitPresence.OnMap;
        recipient.Position = (6,6);
        battle.World.SetField(recipient.Data.PersonId,8,200);
        battle.strategies[22].LearningLevels[enemy.Data.ClassId] = 0;
        Magic(enemy,100);
        foreach (int id in new[] {44,45})
        {
            battle.strategies[id].LearningLevels[enemy.Data.ClassId] = 1;
            Magic(recipient,40);
            recipient.Acted = false;
            battle.WriteLiveField(enemy,31,0);
            Check(battle.PlanAndMove(enemy).Target == null,"AI reserves MP support for a unit that moved or acted");
            recipient.Acted = true;
            battle.WriteLiveField(enemy,31,0);
            Check(battle.PlanAndMove(enemy).Target == recipient && battle.PlannedStrategy == id,"AI selects MP support: "+id);
            battle.FinishCast(battle.ExecutePlannedStrategy(enemy,recipient)!);
            Check(recipient.MP == 40+battle.strategies[id].Mp,"AI settles MP support: "+id);
            battle.strategies[id].LearningLevels[enemy.Data.ClassId] = 0;
        }
        foreach (var spell in battle.strategies) spell.LearningLevels[recipient.Data.ClassId] = 0;
        battle.strategies[62].LearningLevels[recipient.Data.ClassId] = 1;
        recipient.AiMode = 2;
        recipient.Status = 2 | 0x20;
        Magic(recipient,40);
        battle.WriteLiveField(recipient,31,0);
        Check(battle.PlanAndMove(recipient).Target == recipient && battle.PlannedStrategy == 62,
            "low-MP spellcaster selects 暝思 on itself");
    }
}
