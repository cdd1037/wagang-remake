using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class Battlefield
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
        if (!game.Actors.Any(a => a.Available) && await Dialog("结束回合", "结束所有部队的命令吗？", true))
            await PlayPhases();
    }

    private async Task EndOrRestart()
    {
        if (game == null) return;
        if (game.CanEnterBattle) { await Load(directory,false,entering:true); return; }
        if (game.CanContinueStory) { await ContinueStory(); return; }
        if (game.Stopped) { await OpenTitle(directory); return; }
        if (game.Input != PlayerInput.SelectUnit) return;
        if (await Dialog("结束回合", "结束所有部队的命令吗？", true)) await PlayPhases();
    }

    private async Task PlayPhases()
    {
        officerWindow?.Hide();
        do
        {
            if (game!.Phase == OpeningPhase.Player)
            {
                try { autosave.SavePlayerPhase(game,ProjectSettings.GlobalizePath(AutosaveFolder)); }
                catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    await Dialog("自动存档失败",e.Message);
                }
            }
            game.AdvancePhase();
            Refresh();
            await board.ShowPhaseBanner(game.Phase);
            await ResolveEvents();
            foreach (var change in game.StartPhaseEffects())
            {
                if (!board.CellVisible(change.Actor.Position)) FocusCell(change.Actor.Position);
                if (change.Effect == PhaseEffect.Assassination)
                {
                    await board.ShowScriptDamage(change.Actor,change.Value);
                    await messages.Talk($"{change.Actor.Data.Name}被暗杀了！！",true,1,SkipCaption,isNotice:true);
                }
                else await board.ShowPhaseChange(change);
            }
            if (game.Stopped) break;
            if (game.Phase == OpeningPhase.Player)
            {
                if (game.Actors.Any(actor => actor.Available)) break;
                continue;
            }
            foreach (var actor in game.AutomaticOrder())
            {
                var origin = actor.Position;
                var (path,target) = game.PlanAndMove(actor);
                if (path.Count > 0 || target != null)
                {
                    FocusCell(actor.Position);
                    await board.Walk(actor,path,origin);
                    if (target != null && game.PlannedStrategy != null)
                    {
                        if (game.ExecutePlannedStrategy(actor,target) is { } cast)
                            await PresentCast(actor,target,cast);
                    }
                    else if (target != null)
                        await Fight(actor,target,game.CanAiSiege(actor,target));
                }
                if (actor.Acted) await ResolveEvents();
                if (game.Stopped) return;
            }
        } while (!game!.Stopped);
        if (!game!.Stopped) FocusAvailableUnit(game);
    }

    private async Task Fight(BattleActor source, BattleActor target, bool siege = false)
    {
        if (siege)
        {
            var hits = game!.Siege(source,target);
            if (hits.Count > 0)
            {
                board.PlaySound(5);
                if (hits[0].Attacker == source.Data.BattleId)
                    await messages.Talk("围攻",true,1,SkipCaption,isNotice:true);
            }
            await PresentStrikes(hits);
            return;
        }
        foreach (var round in game!.ResolveAttack(source,target))
            await PresentStrikes(round.Hits,barrage:round.Barrage);
    }

    private async Task PresentCast(BattleActor caster, BattleActor target, StrategyCast cast)
    {
        FocusCell(caster.Position);
        IReadOnlyList<GrowthChange> growth;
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
            growth = game!.FinishCast(cast);
            if (cast.Weather.HasValue) UpdateWeather();
        }
        await board.ShowGrowth(cast.Second != null ? growth.Skip(cast.First.ArmorGrowth.Count).ToArray() : growth,target);
    }

    private Task PresentStrikes(IReadOnlyList<CombatHit> hits, SpecialAttack? special = null,HammerBarrage? barrage = null)
    {
        return board.ShowStrikes(hits,actor => FocusCell(board.PresentedPosition(actor)),special,async hit =>
        {
            if (hit.CriticalText is int text)
                await Speak(game!.Actor(hit.Attacker).Data.PersonId,OfficerData.Text(text).Replace("\\n","\n"));
        },(actor,line) => Speak(actor.Data.PersonId,line),barrage);
    }

    private async Task ShowLevelGain(BattleActor actor,int level)
    {
        string report = $"{actor.Data.Name}升为{level}级。";
        if (levelDetail && actor.LevelChanges(level) is {} gains)
        {
            string[] names = ["攻击","防御","精神","反应","士气","HP MAX","MP MAX"];
            report += "\n";
            for (int i=0;i<names.Length;i++)
                report += $"\n{names[i]}{(gains[i] < 0 ? "减少" : "增加")}了 {Math.Abs(gains[i])}。";
            await Dialog("等级上升",report);
        }
        else await messages.Talk(report,true,1,SkipCaption,isNotice:true);
        foreach (var spell in game!.LearnedStrategies(actor.Data.ClassId,level))
            if (spell.LearningLevels[actor.Data.ClassId] == level)
                await messages.Talk($"学会了策略「{spell.Name}」！",true,1,SkipCaption,isNotice:true);
    }
}
