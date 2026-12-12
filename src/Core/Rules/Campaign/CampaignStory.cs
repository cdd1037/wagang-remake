using System;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    private EexScenario? storyFile;
    internal EexScenario StoryFile(string path,int number) => storyFile = EexScenario.Load(path,number,storyFile);
    internal uint ScriptRandomState => combat.RandomState;
    public StoryCheckpoint Story { get; private set; }
    public bool InPrologue => Story.ScriptNumber == 0 && Outcome == BattleOutcome.Victory;
    public bool CanContinueStory => Outcome == BattleOutcome.Victory && !Story.Ended && (Story.NextFile is {} next ? next < 200 && (next & 1) == 0 : Story.Source.Length == 0 || Story.Scene < Story.SceneCount);
    public StoryScene BeginStory(string path,int pendingClick = -1) => CanContinueStory
        ? new(path,Story,Flags,variables,this,pendingClick:pendingClick) :
        throw new InvalidOperationException("当前没有待播放的战后剧情。");

    internal static CampaignSession NewCampaign(string directory,SystemRecordFile systemFile)
    {
        var session = new CampaignSession(directory,systemFile)
        {
            Outcome = BattleOutcome.Victory,
            Story = new() { ScriptNumber = 0 }
        };
        // The prologue recruits Guan Yi before the first deployment.
        session.World.SetField(session.Setup.LeaderId,16,1);
        return session;
    }

    internal bool FinishPrologue()
    {
        if (Story.ScriptNumber != 0 || Story.NextFile != 1) return false;
        var prologue = Story;
        battleChapter = prologue.View?.Title;
        Story = new StoryCheckpoint { ScriptNumber = BattleNumber+1, Alignment = prologue.Alignment, SystemRecord = prologue.SystemRecord };
        Story.Recruits.UnionWith(prologue.Recruits);
        Flags.RemoveWhere(flag => flag < 256);
        variables[ScriptWorld.ScenarioCounter] = BattleNumber;
        victoryConditionMet = defeatConditionMet = false;
        World.Memory.ResetBattleVariables();
        foreach (var actor in Actors.Where(a => a.Data.Side == 0)) RestoreDeployment(actor);
        Outcome = BattleOutcome.InProgress;
        return true;
    }

    public void FinishStory(StoryScene story)
    {
        if (!CanContinueStory || !story.Finished || story.Owner != this || !story.StartedFrom(Story)) return;
        Flags.Clear();
        Flags.UnionWith(story.Flags);
        variables.Clear();
        foreach (var p in story.Variables) variables.Add(p.Key,p.Value);
        story.World.CommitFields(World);
        foreach (var actor in Actors) World.RefreshActor(actor);
        foreach (var entry in story.History) entry.ApplyTo(Chronicle);
        Story = story.Progress.Copy();
        Gold = story.Gold;
        combat.RandomState = story.RandomState;
    }
}
