using Wagang.Rules;
using static BattleFixture;

internal static class AssassinationChecks
{
    internal static void Run(string directory)
    {
        var battle = new CampaignSession(directory,7,[new(22,10),new(137,10)]);
        var caster = battle.Actor(22);
        var immune = battle.Actor(137);
        var target = battle.Actors.First(a => a.Data.Side >= 2 && a.Data.PersonId >= 210);
        var officer = battle.Actors.First(a => a.Data.Side >= 2 && a.Data.PersonId < 210);
        int targetId = target.Data.PersonId, slot = target.Data.Slot;
        foreach (var unit in battle.Actors) unit.Presence = UnitPresence.Hidden;
        caster.Presence = target.Presence = officer.Presence = UnitPresence.OnMap;
        caster.Position = (5,5);
        target.Position = (8,5);
        officer.Position = (5,8);
        officer.Status = 8;
        battle.World.SetField(22,8,200);
        Check(battle.World.AssassinationTurns(slot) == 0 && (byte)battle.World.Memory.Read(0x569f73+slot) == 255,
            "old saves and new battles default to an unmarked target");

        void Cast(BattleActor victim,bool hit)
        {
            var spell = battle.strategies[21];
            spell.LearningLevels[caster.Data.ClassId] = 1;
            caster.Acted = false;
            battle.combat.ChangeMagic(22,200);
            battle.Select(caster);
            battle.PickDestination(caster.Position);
            string? refusal = battle.SelectCommand(new(BattleCommandKind.Strategy,21));
            Check(refusal == null,"select assassination: "+refusal);
            var forecast = battle.ForecastAt(victim.Position);
            int oldMark = battle.World.AssassinationTurns(victim.Data.Slot), hp = victim.HP, mp = caster.MP;
            int exp = 100*caster.Level+caster.Experience, diff = victim.Level-caster.Level;
            Check(forecast?.HitChance == (hit ? 100 : 0) && battle.World.AssassinationTurns(victim.Data.Slot) == oldMark,
                "assassination forecast leaves the mark untouched");
            var cast = battle.UseCommand(victim.Position).Cast!;
            Check(cast.Impacts.Single().MarksAssassination == hit &&
                battle.World.AssassinationTurns(victim.Data.Slot) == (hit ? 2 : oldMark),
                "real casting records a successful mark before the animation");
            battle.FinishCast(cast);
            battle.FinishPlayerAction();
            int gain = diff > 0 ? Math.Min(100,10+diff*4) : Math.Max(5,10+diff/2);
            Check(victim.HP == hp && battle.World.AssassinationTurns(victim.Data.Slot) == (hit ? 2 : oldMark) &&
                caster.MP == mp-battle.StrategyCost(caster,spell,caster.Position) && 100*caster.Level+caster.Experience == exp+gain,
                "assassination uses normal nonlethal strategy EXP and MP");
        }
        PhaseChange[] Next()
        {
            battle.AdvancePhase();
            return battle.StartPhaseEffects().ToArray();
        }

        Cast(officer,false);
        Cast(target,true);
        Check(battle.SpellHitChance(target,battle.strategies[21],immune) == 0,"金刚 protects red side as well");
        Next();
        Next();
        Check(battle.World.AssassinationTurns(slot) == 2,"enemy and friend phases leave enemy mark alone");
        Next();
        Check(battle.World.AssassinationTurns(slot) == 1,"first opposite phase counts down once");
        Cast(target,true);
        Next(); Next(); Next();
        string save = Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")+".wgb");
        try
        {
            battle.Save(save);
            battle = CampaignSession.FromSave(directory,save);
            caster = battle.Actor(22);
            target = battle.Actor(targetId);
            int oldHP = target.HP;
            Check(battle.World.AssassinationTurns(slot) == 1 &&
                (byte)battle.World.Memory.Read(0x569f73+slot) == caster.Data.Slot,"saved countdown retains its caster");
            Next(); Next();
            var change = Next().Single(c => c.Effect == PhaseEffect.Assassination);
            Check(change.Actor == target && change.Value == oldHP && target.HP == 1 && target.Active &&
                battle.World.Memory.Variable(10) == 1 && (byte)battle.World.Memory.Read(0x569f73+slot) == 255,
                "second opposite phase leaves exactly one HP and sets EV10");
        }
        finally { File.Delete(save); }

        battle.Actor(officer.Data.PersonId).Presence = UnitPresence.Hidden;
        battle.combat.RestoreHealth(targetId);
        foreach (var spell in battle.strategies) spell.LearningLevels[target.Data.ClassId] = (byte)(spell.Id == 21 ? 1 : 0);
        battle.World.SetField(targetId,8,200);
        battle.combat.ChangeMagic(targetId,200);
        target.AiMode = 2;
        target.Status = 2 | 0x20;
        var plan = battle.PlanAndMove(target);
        Check(plan.Target == caster && battle.PlannedStrategy == 21,"enemy AI chooses assassination against a named red officer");
        var aiCast = battle.ExecutePlannedStrategy(target,caster)!;
        battle.FinishCast(aiCast);
        int hp = caster.HP;
        battle.World.MarkAssassination(slot,caster.Data.Slot);
        battle.ApplyStep(new(SceneOp.Retire,targetId,Value:1));
        Check(battle.World.AssassinationTurns(slot) == 0 && battle.World.AssassinationTurns(caster.Data.Slot) == 2 &&
            (byte)battle.World.Memory.Read(0x569f73+caster.Data.Slot) == 255,"departure clears its mark and invalidates its outgoing link");
        Next(); Next(); Next(); Next();
        Check(Next().All(c => c.Effect != PhaseEffect.Assassination) && caster.HP == hp &&
            battle.World.AssassinationTurns(caster.Data.Slot) == 0,"cancelled assassination expires harmlessly");

        CheckAiCountdown(directory);
    }

    private static void CheckAiCountdown(string directory)
    {
        var battle = new CampaignSession(directory,19,[new(0,45),new(8,45)]);
        var assassin = battle.Actor(700);
        var target = battle.Actor(0);
        foreach (var actor in battle.Actors) actor.Presence = UnitPresence.Hidden;
        assassin.Presence = target.Presence = UnitPresence.OnMap;
        assassin.Position = (12,12);
        target.Position = (9,12);
        assassin.AiMode = 2;
        battle.Map.ScriptTerrain = (_,_) => 5;
        battle.World.SetField(0,7,2000);
        battle.combat.RestoreHealth(0);

        void AdvanceToEnemy()
        {
            do
            {
                battle.AdvancePhase();
                _ = battle.StartPhaseEffects().ToArray();
            } while (battle.Phase != BattlePhase.Enemy);
        }

        AdvanceToEnemy();
        battle.combat.RandomState = 1;
        Check(battle.PlanAndMove(assassin).Target == target && battle.PlannedStrategy == 21,
            "the S_09 enemy uses its learned assassination against an unmarked officer");
        battle.FinishCast(battle.ExecutePlannedStrategy(assassin,target)!);
        AdvanceToEnemy();

        int slot = target.Data.Slot;
        Check(battle.World.AssassinationTurns(slot) == 1 && target.HP == target.MaxHP,"the first mark is about to resolve");
        battle.combat.RandomState = 1;
        battle.PlanAndMove(assassin);
        Check(battle.PlannedStrategy != 21 && battle.World.AssassinationTurns(slot) == 1,
            "AI leaves a pending assassination alone");
        AdvanceToEnemy();
        Check(target.HP == 1 && battle.World.AssassinationTurns(slot) == 0,"the original mark resolves on schedule");

        battle.combat.RestoreHealth(0);
        battle.World.MarkAssassination(slot,assassin.Data.Slot);
        battle.World.CancelAssassinations(assassin.Data.Slot);
        Check(battle.World.AssassinationTurns(slot) == 2 && battle.CanCastAt(assassin,assassin.Position,battle.strategies[21],target),
            "an invalidated countdown does not block a new AI assassination");
    }
}
