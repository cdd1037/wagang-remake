using Wagang.Original;
using Wagang.Rules;

internal static class BattleFixture
{
    internal static CampaignSession StartBattle(string directory)
    {
        var battle = new CampaignSession(directory);
        Play(battle,battle.Events.Introduction,0);
        return battle;
    }

    internal static StoryScene OpenTown(CampaignSession battle,string directory)
    {
        battle.ApplyStep(new(SceneOp.Victory));
        battle.Story.ScriptNumber = 0;
        battle.Story.Scene = 1;
        battle.World.SetField(0xc02,27,1);
        return battle.BeginStory(directory);
    }

    internal static void FillWarehouse(PartyInventory inventory)
    {
        int occupied = inventory.Equipment.Count();
        for (int i=occupied;i<PartyInventory.Capacity;i++) inventory.Receive(new(47,255,255));
    }

    internal static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    internal static BattleStrategy SelectStrategy(CampaignSession battle,BattleActor caster,int id)
    {
        var spell = battle.strategies[id];
        spell.LearningLevels[caster.Data.ClassId] = 1;
        battle.Select(caster);
        battle.PickDestination(caster.Position);
        var refusal = battle.SelectCommand(new(BattleCommandKind.Strategy,id));
        Check(refusal == null,$"select {spell.Name}: {refusal}");
        return spell;
    }

    internal static void PlayEvents(CampaignSession battle, int answer = 1)
    {
        foreach (var section in battle.CheckEvents()) Play(battle, section, answer);
    }

    internal static List<SceneStep> Play(CampaignSession game, EexSection e, int answer)
    {
        int choice = 0;
        var steps = new List<SceneStep>();
        foreach (var step in game.Scene(e,() => choice))
        {
            steps.Add(step);
            if (step.Kind == SceneOp.Choice)
            {
                Check(choice == 0 && answer > 0,"unexpected or repeated choice");
                choice = answer;
            }
            else game.ApplyStep(step);
        }
        return steps;
    }

    internal static void DefeatForCheck(this CampaignSession battle, int person) => battle.combat.LoseHealth(person,battle.Actor(person).HP);
}
