using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private async Task FinishActionEffects(bool endingBattle = false)
    {
        foreach (var effect in game!.FinishPlayerAction(endingBattle))
        {
            if (!board.CellVisible(effect.Unit.Position)) FocusCell(effect.Unit.Position);
            await board.ShowPathSkill(effect);
        }
    }

    private async Task CompleteAction()
    {
        await FinishActionEffects();
        if (game!.Input == PlayerInput.RepeatMove)
        {
            FocusCell(game.Selected!.Position);
            return;
        }
        await ResolveEvents();
        if (game.Stopped) return;
        if (!game.UnitsAwaitingOrders.Any() && await Dialog("结束回合", "结束所有部队的命令吗？", true))
            await PlayPhases();
    }

    private async Task EndOrRestart()
    {
        if (game == null) return;
        if (game.CanEnterBattle) { await LoadBattle(directory,entering:true); return; }
        if (game.CanContinueStory)
        {
            if (await ContinueStory() == StoryExit.Title) await OpenTitle(directory);
            return;
        }
        if (game.Stopped) { await OpenTitle(directory); return; }
        if (game.Input != PlayerInput.SelectUnit) return;
        if (await Dialog("结束回合", "结束所有部队的命令吗？", true)) await PlayPhases();
    }

    private async Task StartActionPhase(CampaignSession battle,bool skipBanner = false)
    {
        if (!battle.StartsActionPhase) return;
        void ResetActions()
        {
            battle.World.ResetPhaseActionFlags();
            miniature.QueueRedraw();
        }
        if (skipBanner || board.SkipPresentation) ResetActions();
        else await board.ShowPhaseBanner(battle.Phase,ResetActions);
    }

    private async Task PlayPhases()
    {
        officerWindow?.Hide();
        do
        {
            if (board.SkipPresentation) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            if (game!.Phase == BattlePhase.Player)
            {
                try { autosave.SavePlayerPhase(game,ProjectSettings.GlobalizePath(AutosaveFolder)); }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    await Dialog("自动存档失败",e.Message);
                }
            }
            game.AdvancePhase(deferActionReset:true);
            if (game.Phase == BattlePhase.Player) game.SetAllyControl(controlAllies);
            Refresh();
            await StartActionPhase(game);
            await ResolveEvents(phaseEntry:true);
            foreach (var change in game.StartPhaseEffects())
            {
                if (change.Effect == PhaseEffect.Assassination)
                    await messages.Talk($"{change.Actor.Data.Name}被暗杀了！！",true,1,SkipCaption,isNotice:true);
                else
                {
                    if (change.AuraImpacts is { Count: > 0 } impacts && change.Effect != PhaseEffect.PoisonAura)
                        FocusCell(impacts[0].Target.Position);
                    else if (change.Effect is PhaseEffect.StatusRecovery or PhaseEffect.Mingjing or PhaseEffect.BuffExpired ||
                        !board.CellVisible(change.Actor.Position)) FocusCell(change.Actor.Position);
                    await board.ShowPhaseChange(change);
                }
            }
            if (game.Stopped) break;
            if (game.Phase == BattlePhase.Player)
            {
                if (game.UnitsAwaitingOrders.Any()) break;
                continue;
            }
            foreach (var actor in game.AutomaticOrder())
            {
                var battle = game;
                if (battle.PlanAiMovement(actor) is {} move)
                {
                    var origin = actor.Position;
                    bool moved = move.Path.Count > 0;
                    if (moved)
                    {
                        FocusCell(origin);
                        if (move.MovementCells is {} cells) await ShowActionPreview(battle,actor,movement:cells);
                    }
                    var target = battle.CommitAiMovement(actor,move);
                    if (moved) await board.Walk(actor,move.Path,origin,followPath:true);
                    if (target != null)
                    {
                        FocusCell(actor.Position);
                        await ShowActionPreview(battle,actor,target:target,moved:moved);
                        if (battle.PlannedStrategy != null)
                        {
                            if (battle.ExecutePlannedStrategy(actor,target) is { } cast)
                                await PresentCast(actor,target,cast);
                        }
                        else await Fight(actor,target,battle.CanAiSiege(actor,target));
                    }
                }
                await ResolveEvents(automaticActor:actor);
                if (game.Stopped) return;
                if (board.SkipPresentation) await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
        } while (!game!.Stopped);
        if (!game!.Stopped) FocusAvailableUnit(game);
    }

    private async Task Fight(BattleActor source, BattleActor target, bool siege = false)
    {
        if (siege)
        {
            var hits = game!.Siege(source,target);
            await PresentStrikes([new(hits)],showSiege: hits.Count > 0 && hits[0].Attacker == source.Data.BattleId,
                siegeSound: hits.Count > 0);
            return;
        }
        await PresentStrikes(game!.ResolveAttack(source,target));
    }

    private async Task PresentCast(BattleActor caster, BattleActor target, StrategyCast cast)
    {
        FocusCell(caster.Position);
        CombatReading beforeAward;
        async Task ChangeWeather(int kind)
        {
            await board.ShowWeatherTransition(GetNode<TextureRect>("%Weather"),kind);
            castingWeather = kind;
            UpdateWeather();
        }
        try { await board.ShowCast(caster,cast,target,actor => FocusCell(actor.Position),ChangeWeather); }
        finally
        {
            castingWeather = null;
            beforeAward = caster.Reading;
            game!.FinishCast(cast);
            if (cast.Weather.HasValue) UpdateWeather();
        }
        await board.ShowGrowthReports(caster,beforeAward,caster.Reading);
    }

    private async Task PresentStrikes(IReadOnlyList<AttackRound> rounds,SpecialAttack? special = null,
        bool showSiege = false,bool siegeSound = false)
    {
        board.BeginStrikeFacings(rounds.SelectMany(round => round.Hits));
        try
        {
            if (siegeSound) board.PlaySound(5);
            if (showSiege) await messages.Talk("围攻",true,1,SkipCaption,isNotice:true);
            foreach (var round in rounds)
                await board.ShowStrikes(round.Hits,actor => FocusCell(board.PresentedPosition(actor)),special,async hit =>
                {
                    if (hit.CriticalText is int text)
                        await Speak(game!.Actor(hit.Attacker).Data.PersonId,OfficerData.Text(text).Replace("\\n","\n"));
                },(actor,line) => Speak(actor.Data.PersonId,line),round.Barrage);
        }
        finally { board.EndStrikeFacings(); }
    }

    private async Task ShowLevelGain(BattleActor actor,int level)
    {
        if (board.SkipPresentation) return;
        string report = $"{actor.Data.Name}升为{level}级。";
        if (levelDetail && actor.LevelChanges(level) is {} gains)
        {
            string[] names = ["攻击","防御","精神","反应","士气","HP MAX","MP MAX"];
            report += "\n";
            for (int i=0;i<names.Length;i++)
                report += $"\n{names[i]}{(gains[i] < 0 ? "减少" : "增加")}了 {Math.Abs(gains[i])}。";
            await Dialog("等级上升",report,dismissOnFastForward:true);
        }
        else await messages.Talk(report,true,1,SkipCaption,isNotice:true);
        foreach (var spell in game!.LearnedStrategies(actor.Data.ClassId,level))
            if (spell.LearningLevels[actor.Data.ClassId] == level)
                await messages.Talk($"学会了策略「{spell.Name}」！",true,1,SkipCaption,isNotice:true);
    }
}
