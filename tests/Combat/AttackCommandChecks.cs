using Wagang.Original;
using Wagang.Rules;
using static BattleFixture;

internal static class AttackCommandChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory,7,[new(0,15),new(3,15)]);
        var hero = battle.Actor(0);
        var yuchi = battle.Actor(3);
        var enemies = battle.Actors.Where(a => a.Data.Slot >= 35 && a.Data.PersonId >= 210).Take(3).ToArray();
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        hero.Presence = UnitPresence.OnMap;
        hero.Position = (5,5);
        battle.Map.ScriptTerrain = (_,_) => 0;
        battle.World.SetField(0,17,0);
        battle.World.SetField(0,20,26); // 丈八滚云枪
        battle.World.SetField(0,26,83); // 六军镜·形势
        battle.World.Memory.Set(3183,4);
        battle.combat.ChangeMagic(3,-255);
        void Prepare()
        {
            (int,int)[] cells = [(5,4),(6,5),(4,5)];
            for (int i = 0; i < enemies.Length; i++)
            {
                var unit = enemies[i];
                unit.Presence = UnitPresence.OnMap;
                unit.Position = cells[i];
                unit.Status = 8;
                battle.combat.RestoreHealth(unit.Data.PersonId);
                battle.combat.LoseHealth(unit.Data.PersonId,unit.HP-1);
            }
            hero.Acted = false;
        }
        void SelectAttack()
        {
            battle.Select(hero);
            battle.PickDestination(hero.Position);
            battle.PickAttack();
        }
        Prepare();
        SelectAttack();
        var hits = battle.Strike(hero,enemies[0]);
        Check(hits.Where(h => h.Damage > 0).Select(h => h.Defender).SequenceEqual(new[] {enemies[0],enemies[2],enemies[1]}.Select(e => e.Data.PersonId)),
            "player guidance chains through the last live enemy in native range order");
        Check(battle.Input == PlayerInput.RepeatAttack && yuchi.MP == 0,"the second picker precedes command rewards");
        foreach (var enemy in enemies) battle.ApplyStep(new(SceneOp.Retire,enemy.Data.PersonId));
        battle.Cancel();
        Check(hero.Acted && battle.Selected == null && yuchi.MP == Math.Min(15,yuchi.MaxMP),"cancel still pays for retired first-round kills");

        Prepare();
        battle.Strike(hero,enemies[0]); // Without a player selection the automatic command grants only one follow-up.
        Check(enemies[1].HP == 1 && enemies[2].HP == 0,"AI guidance stops after the second target");
        Prepare();
        battle.World.SetField(0,20,255);
        SelectAttack();
        battle.Strike(hero,enemies[0]);
        Check(battle.ForecastAt(enemies[1].Position) != null,"second pick shows a physical forecast");
        battle.Strike(hero,enemies[1]);
        Check(battle.Input == PlayerInput.Command && enemies[2].HP == 1,"the second manual attack does not reopen the picker");
        battle.FinishPlayerAction();

        Prepare();
        SelectAttack();
        battle.Strike(hero,enemies[0]);
        var ending = new EexSection("换场",[],[new(0,0x11,[8])]);
        var steps = Play(battle,ending,0);
        Check(steps[0].Kind == SceneOp.FinishAttack && battle.CanSave && battle.Outcome == BattleOutcome.Victory,
            "a terminal event closes the pending attack before the victory save");
    }
}
