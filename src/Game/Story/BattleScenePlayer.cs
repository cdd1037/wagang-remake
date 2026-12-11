using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private bool SkipBattleScenePresentation() => skipIntroduction || board.SkipPresentation;
    private bool SkipScriptDialogue => SkipBattleScenePresentation() || fastStory;

    private async Task ResolveEvents(BattleActor? cancelledCommand = null,BattleActor? automaticActor = null,bool phaseEntry = false)
    {
        try
        {
            foreach (var (section,retiring) in game!.CheckEventsWithRetirements(cancelledCommand,automaticActor,phaseEntry))
            {
                if (section != null) await PlayScene(section);
                else
                {
                    await RetireBattleUnit(new(SceneOp.Retire,retiring!.Data.BattleId));
                    Refresh();
                }
                board.QueueRedraw();
            }
        }
        finally { board.EndEventPoses(); }
    }

    private async Task RetireBattleUnit(SceneStep step)
    {
        var departing = game!.Actor(step.Person);
        if (!SkipBattleScenePresentation())
        {
            if (step.Value != 1 && game.HasRetreatLine(departing))
            {
                string line = OfficerData.Text(650+departing.Data.PersonId).Replace("\\n","\n");
                if (line.Length != 0) await Speak(departing.Data.PersonId,line,retreat:true);
            }
            if (step.Value == 2 || step.Value == 0 && departing.Data.PersonId == 0) FocusCell(departing.Position);
            else if (!board.CellVisible(departing.Position)) BringCellIntoView(departing.Position);
            await board.Withdraw(departing,step.Value);
        }
        game.ApplyStep(step);
    }

    private async Task PlayScene(EexSection e)
    {
        int choice = 0;
        bool enteringBattle = ReferenceEquals(e,game!.Events.Introduction);
        foreach (var step in game!.Scene(e,() => choice))
        {
            if (enteringBattle && (SkipBattleScenePresentation() || step.Kind is not (SceneOp.BattleMapCard or SceneOp.Delay)))
            {
                if (currentView == GameView.BattleLoading) await ShowOpeningMap(game);
                enteringBattle = false;
                if (SkipBattleScenePresentation() || step.Kind != SceneOp.FadeFromBlack) board.SetBattleBlackout(false);
            }
            if (skipIntroduction && step.Kind is not (SceneOp.Move or SceneOp.Music or SceneOp.DuelClose or SceneOp.Choice
                or SceneOp.CellEffect or SceneOp.Reward or SceneOp.Spoils or SceneOp.Victory))
            {
                game.ApplyStep(step);
                continue;
            }
            switch (step.Kind)
            {
                case SceneOp.FinishAttack:
                    await FinishActionEffects(endingBattle:true);
                    break;
                case SceneOp.Sound:
                    board.ScriptSound(step.Person,step.Value);
                    break;
                case SceneOp.TerrainSound:
                    board.PlaySound(step.Person,restart:false);
                    break;
                case SceneOp.TerrainDelay:
                    await board.WaitForPresentation(step.Value/20.0);
                    break;
                case SceneOp.Reward:
                    if (!SkipBattleScenePresentation() && step.Person >= 0)
                    {
                        var recipient = game.Actor(step.Person);
                        FocusCell(recipient.Position);
                        await board.ShowReceivedItem(recipient,step.Value);
                    }
                    if (!SkipBattleScenePresentation())
                        await Dialog("获得道具",$"得到了{game.ItemName(step.Value)}！",dismissOnFastForward:true);
                    if (game.World.OfferGift(step.Value,step.ItemLevel) is {} incoming) await ShowOverflowShop(game.World,incoming);
                    else if (!skipIntroduction) await ShowStackLimit(game.World,step.Value);
                    game.World.RecordCollection(step.Value);
                    break;
                case SceneOp.Spoils:
                    var spoils = step.Spoils!;
                    if (!skipIntroduction) await board.ShowSpoils(spoils);
                    foreach (var piece in game.DistributeSpoils(spoils)) await ShowOverflowShop(game.World,piece);
                    break;
                case SceneOp.DuelSetup:
                    var left = game.Actor(step.Person);
                    var right = game.Actor(step.X);
                    await board.OpenDuel(left,right,SmallPortrait(left),SmallPortrait(right),step.Value);
                    break;
                case SceneOp.DuelEnter: case SceneOp.DuelStart: case SceneOp.DuelSpeech:
                case SceneOp.DuelAction: case SceneOp.DuelBlow: case SceneOp.DuelSpecial: case SceneOp.DuelWin:
                    await board.PlayDuel(step,() => skipIntroduction);
                    break;
                case SceneOp.DuelClose:
                    if (skipIntroduction) board.CloseDuel();
                    else await board.FinishDuel();
                    var winner = game.Actor(step.Person);
                    int previousLevel = winner.Level;
                    try
                    {
                        if (!skipIntroduction && !suppressCharacterExperience && step.Value > 0)
                            await board.ShowDuelExperience(winner,game.Actor(step.X),step.Value);
                    }
                    finally { game.ApplyStep(step); }
                    if (!skipIntroduction) await board.ShowLevelUps(winner,previousLevel,winner.Level);
                    break;
                case SceneOp.BattleMapCard:
                    bool loading = currentView == GameView.BattleLoading;
                    await board.ShowScriptScreen(4,step.Text,SkipBattleScenePresentation,compactBattleCard:loading);
                    if (loading) await ShowOpeningMap(game);
                    break;
                case SceneOp.BattleStart:
                    await board.ShowBattleAnnouncement();
                    break;
                case SceneOp.StageDamage:
                    var hurt = game.Actor(step.Person);
                    int before = hurt.HP;
                    if ((uint)step.Items![8] < 6 || step.X != 0xffff) FocusCell(hurt.Position);
                    await board.ShowScriptChanges(hurt,step);
                    game.ApplyStep(step);
                    await board.ShowScriptDamage(hurt,before);
                    break;
                case SceneOp.Face:
                    board.PresentTurn(game.Actor(step.Person));
                    game.ApplyStep(step);
                    break;
                case SceneOp.Say:
                    if (step.Person >= 0) await Speak(step.Person,step.Text,offMap:step.Value == 1);
                    else await ShowScript(step.Text);
                    break;
                case SceneOp.Notice:
                    await ShowNotice(step.Text);
                    break;
                case SceneOp.SoundDelay:
                    if (board.SoundEffectsEnabled) await board.WaitForPresentation(step.Value/10.0);
                    break;
                case SceneOp.Delay:
                    if (step.Value > 0) await board.WaitForPresentation(step.Value/10.0);
                    break;
                case SceneOp.Music:
                    game.ApplyStep(step);
                    board.PlayMusic(step.Value);
                    break;
                case SceneOp.Action:
                    var performer = game.Actor(step.Person);
                    if (performer.Presence == UnitPresence.OnMap)
                    {
                        FocusCell(performer.Position);
                        await board.ScriptAction(performer,step.Value,step.X != 0,step.Y != 0);
                    }
                    break;
                case SceneOp.Retire:
                    await RetireBattleUnit(step);
                    break;
                case SceneOp.CellEffect:
                    await board.ScriptCellEffect(step.Value,(step.X,step.Y),skipIntroduction);
                    break;
                case SceneOp.Focus:
                    FocusCell(step.Person >= 0 ? game!.Actor(step.Person).Position : (step.X,step.Y));
                    break;
                case SceneOp.Reveal:
                case SceneOp.Revive:
                    game!.ApplyStep(step);
                    FocusCell(step.Kind == SceneOp.Revive && step.X >= 0 ? (step.X,step.Y) : game.Actor(step.Person).Position);
                    await board.ShowEntry(step.Kind == SceneOp.Reveal);
                    break;
                case SceneOp.Move:
                    var actor = game!.Actor(step.Person);
                    var origin = actor.Position;
                    board.EndPose(actor);
                    var path = game.MoveForScene(actor,(step.X,step.Y));
                    if (!SkipBattleScenePresentation())
                    {
                        FocusCell((step.X,step.Y));
                        await board.Walk(actor,path,origin);
                    }
                    if (step.Value is >= 0 and < 4) actor.Facing = step.Value;
                    break;
                case SceneOp.Choice:
                    choice = await ScriptChoice(step.Person,step.Text);
                    break;
                case SceneOp.ResultBonus:
                    if (game!.ResultBonus() is string bonus) await Dialog("能力提升",bonus,dismissOnFastForward:true);
                    break;
                case SceneOp.FlashArea:
                    game!.ApplyStep(step);
                    await ShowGoalArea();
                    break;
                case SceneOp.FadeFromBlack: case SceneOp.FadeToBlack:
                    await board.FadeBattle(step.Kind == SceneOp.FadeToBlack);
                    break;
                case SceneOp.Victory:
                    game!.ApplyStep(step);
                    smallWindow.Hide();
                    officerWindow?.Hide();
                    ShowView(GameView.BattleClear);
                    if (await Dialog("瓦岗山异闻录","保存进度吗？",true)) await ChooseCampaignSave(true);
                    continueAfterBattle = true;
                    return;
                default:
                    game!.ApplyStep(step);
                    if (step.Kind == SceneOp.Goal) await board.ShowBattleAnnouncement(step.Text);
                    break;
            }
            board.QueueRedraw();
            Refresh();
        }
    }

    private Task ShowStackLimit(ScriptWorld world,int item) => world.Inventory.Stacks.GetValueOrDefault(item) >= 255
        ? Dialog("获得道具",$"注意！{game!.ItemName(item)}的数量已达到上限！",dismissOnFastForward:true) : Task.CompletedTask;

    private async Task<int> ScriptChoice(int person,string text,bool useMinimap = true)
    {
        bool openMinimap = useMinimap && !smallWindow.Visible;
        try
        {
            // Show the prompt first so its focus handler configures the minimap before Windows creates it.
            var answer = messages.Choose(text,PersonFace(person == 0xffff ? 0 : person));
            if (openMinimap) OpenMinimap();
            return await answer;
        }
        finally { if (openMinimap) smallWindow.Hide(); }
    }

    private readonly Dictionary<(int Face,bool KeyBlack),Texture2D> portraitTextures = new();
    private Texture2D? SmallPortrait(BattleActor actor)
    {
        int face = game!.World.Portrait(actor.Data.PersonId);
        return OriginalArt.Bitmap(chromeArt!.Portraits.Read(2301+face),keyBlack:true);
    }

    private Texture2D? PersonFace(int person)
    {
        if ((uint)person >= 1024) return null;
        return FaceTexture((storyScene?.World ?? game!.World).Portrait(person));
    }

    private Texture2D? FaceTexture(int face,bool keyBlack = true)
    {
        var key = (face,keyBlack);
        if (!portraitTextures.TryGetValue(key,out var image))
        {
            image = OriginalArt.Bitmap(chromeArt!.Portraits.Read(301+face),keyBlack:keyBlack);
            if (image != null) portraitTextures.Add(key,image);
        }
        return image;
    }

    private string SkipCaption => playingIntroduction ? "跳过开场" : "";

    private Task Speak(int person,string text,bool retreat = false,bool offMap = false)
    {
        if (SkipScriptDialogue) return Task.CompletedTask;
        var actor = game!.ScriptActor(person);
        if (person >= 0 && storyScene == null && !offMap)
        {
            if (actor == null || (!retreat && !board.OnPresentedMap(actor))) return Task.CompletedTask;
            viewport.FocusCellOnTileGrid(board.PresentedPosition(actor));
        }
        string name = person < 0 ? "" : (storyScene?.World ?? game.World).PersonDisplayName(person);
        double hold = waitForDialogue || messageSpeed == 3 ? -1 : messageSpeed switch { 0 => 1.5, 1 => 1, 2 => 2, _ => 0 };
        return messages.Talk(text,messageSpeed == 0,hold,SkipCaption,person:person,name:name,
            portrait:PersonFace(person),story:storyScene != null);
    }

    private Task ShowNotice(string text)
    {
        if (SkipScriptDialogue) return Task.CompletedTask;
        if (text.StartsWith('|'))
            return storyScene == null ? board.ShowTechniqueBanner(text[1..]) :
                messages.Talk(text[1..],true,1,SkipCaption,isNotice:true,story:true);
        return messages.Talk(text,true,-1,SkipCaption,isNotice:true,story:storyScene != null);
    }

    private async Task ShowScript(string text)
    {
        if (SkipScriptDialogue) return;
        var parts = text.Replace("\r","").Split('&');
        if (parts[0].Length != 0 || parts.Length == 1) await Speak(-1,parts[0]);
        foreach (var speech in parts.Skip(1))
        {
            if (SkipScriptDialogue) return;
            int line = speech.IndexOf('\n');
            if (line >= 0)
            {
                string speaker = speech[..line].Trim();
                await Speak((storyScene?.World ?? game!.World).Speaker(speaker),speech[(line + 1)..]);
            }
            else await Speak(-1,speech);
        }
    }
}
