using System;
using System.Collections.Generic;
using System.Linq;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal sealed partial class CampaignSession
{
    private bool IsAutomaticUnit(BattleActor actor) => actor.Presence == UnitPresence.OnMap &&
        Map.Contains(actor.Position) && actor.AiMode != 7 && !AcceptsPlayerOrders(actor);

    private static bool CanExecuteAutomaticAction(BattleActor actor) => actor.HP > 0 && (actor.Status & (8|0x40)) == 0;

    private bool CanTakeAutomaticTurn(BattleActor actor) => IsAutomaticUnit(actor) && CanExecuteAutomaticAction(actor);

    private bool CanDispatchAutomatically(BattleActor actor) =>
        IsAutomaticUnit(actor) && (LiveField(actor,31).GetValueOrDefault() & 6) == 0;

    public IEnumerable<BattleActor> AutomaticOrder()
    {
        if (Phase == BattlePhase.Player) yield break;
        bool friends = Phase == BattlePhase.Friend;
        do
        {
            var units = Actors.Where(a => a.Presence == UnitPresence.OnMap && Map.Contains(a.Position) && (a.Data.Slot < 35) == friends)
                .OrderBy(a => a.Data.Slot).Select(a => a.Ai);
            var order = BattleAi.ActionOrder(units,pos => Terrain(pos)).ToArray();
            variables.Remove(ScriptWorld.ReorderAi);
            foreach (var unit in order)
            {
                if (Stopped) yield break;
                var actor = Actor(unit.Id);
                if (CanDispatchAutomatically(actor)) yield return actor;
                if (variables.GetValueOrDefault(ScriptWorld.ReorderAi) != 0) break;
            }
        } while (!Stopped && variables.GetValueOrDefault(ScriptWorld.ReorderAi) != 0);
    }

    public int? PlannedStrategy { get; private set; }

    public StrategyCast? ExecutePlannedStrategy(BattleActor caster, BattleActor target)
    {
        var spell = LearnedStrategies(caster).FirstOrDefault(s => s.Id == PlannedStrategy);
        PlannedStrategy = null;
        if (spell == null || !CanCastAt(caster,caster.Position,spell,target)) return null;
        if (spell.Id == 57) variables[ScriptWorld.ReorderAi] = 1;
        return CastStrategy(caster,spell,target);
    }

    private IEnumerable<BattleActor> StrategyCandidates(BattleActor caster,Cell from,BattleStrategy spell)
    {
        int range = EffectiveCastRange(caster,spell);
        // 0x439468 scores targets in range order, assigning random draws in that order.
        return Actors.Where(target => target.Active && CanCastAt(caster,from,spell,target))
            .OrderBy(target => CombatEngine.RangeTargetOrder(range,from,target == caster ? from : target.Position));
    }

    private AiCast? ChooseSpell(BattleActor caster, Cell from, IReadOnlyList<BattleStrategy> spells)
    {
        AiCast? best = null;
        foreach (var spell in spells)
        foreach (var target in StrategyCandidates(caster,from,spell))
        {
            int score;
            if (spell.Id is 39 or 40 or 41 or 42 or 43)
            {
                score = !BattleAi.IsWounded(target.Ai) ? 0 : spell.Id switch
                {
                    40 => 55,
                    43 => 60,
                    _ => 50
                };
                if (StrategyArea(caster,spell) != 0)
                {
                    var nearby = ExtraStrategyTargets(caster,from,spell,target).ToArray();
                    score += nearby.Length == 0 ? -4 : 5 * nearby.Count(unit =>
                        SuitableStrategyTerrain(caster,spell,unit) && EligibleStrategyTarget(caster,spell,unit) &&
                        unit.HP*100/unit.MaxHP < 60);
                }
            }
            else if (spell.Id == 22)
                score = caster.MP <= caster.MaxMP/5 && target.MP >= 30 ? 20 : 0;
            else if (spell.Id is 44 or 45 or 62)
            {
                // 0x4395AE uses the undiscounted MP cost again when scoring these spells.
                if (target.MP > target.MaxMP/5 || caster.MP < BaseStrategyCost(spell)) continue;
                if (target.Data.Family == 9) score = 1;
                else if (OffensiveStat(target) == 2 || combat.EquipmentEffect(target.Data.BattleId,64).HasValue) score = 12;
                else score = target.Data.Family == 0 ? 6 : 0;
            }
            else if (spell.Id is 46 or 47)
            {
                score = target.Status switch
                {
                    2 when target.AiMode is not (2 or 3) => 30,
                    4 when OffensiveStat(target) == 2 => 35,
                    8 => 40,
                    _ => 5
                };
                if (StrategyArea(caster,spell) != 0)
                {
                    var nearby = ExtraStrategyTargets(caster,from,spell,target).ToArray();
                    score += nearby.Length == 0 ? -4 : 3 * nearby.Count(unit => unit.Status != 0);
                }
            }
            else if (spell.Id is >= 0 and <= 8 or >= 10 and <= 13 or >= 15 and <= 20 or >= 33 and <= 36)
            {
                int damage = RolledStrategyDamage(caster,spell,target,from);
                // 0x4398A4 starts missed forecasts at 1 before strategy and area modifiers.
                score = damage >= target.HP ? 76 : damage*10 >= target.MaxHP*3 ? 30 : damage*10 >= target.MaxHP ? 10 : 1;
                if (damage < target.HP && spell.Id == 20 && caster.HP < caster.MaxHP)
                    score += BattleAi.IsWounded(caster.Ai) ? 15 : 5;
                if (damage < target.HP && spell.Id is 33 or 34 && target.HP*100/target.MaxHP >= 40) score += 8;
                if (damage < target.HP && spell.Id is 35 or 36 &&
                    Math.Max(Math.Abs(target.Position.X-from.X),Math.Abs(target.Position.Y-from.Y)) > 1) score += 10;
                score = ScoreOffensiveArea(caster,from,spell,target,score);
            }
            else if (spell.Id is 21 or 31 or 32)
            {
                if (SpellHitChance(caster,spell,target) < 35) continue;
                score = ScoreOffensiveArea(caster,from,spell,target,target.HP*5 >= target.MaxHP*4 ? 30 : 15);
            }
            else if (spell.Id == 37)
            {
                if (target.Data.Family is not (8 or 9 or 10 or 11 or 18 or 19 or 20) || SpellHitChance(caster,spell,target) < 60) continue;
                score = target.HP*5 >= target.MaxHP*4 ? 22 : 15;
            }
            else if (spell.Id == 57)
            {
                if (target.AiMode is 2 or 3) continue;
                score = target.Data.Family switch { 9 => 0, 0 or 19 => 15, 5 => 10+combat.Roll(4), 8 => 10, _ => combat.Roll(5) };
            }
            else continue; // 说词 and 聚气 are outside the native AI's scored strategy set.
            if (score <= 0) continue;
            if (World.AiTarget(caster) == target) score += 10;
            if (best is not {} previous || score > previous.Score)
                best = new(target.Data.BattleId,spell.Id,score);
        }
        return best;
    }
}
