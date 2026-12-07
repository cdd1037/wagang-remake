using System;
using System.Collections.Generic;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal sealed record BattleForecast(int HealthChange, int MagicChange, string Effect,
    int? Amount = null, int? HitChance = null, bool Support = false, PhysicalForecastDetails? PhysicalDetails = null);

internal sealed partial class CampaignSession
{
    public bool TerrainAllowsStrategy(int spell, byte terrain) => FitsTerrain(strategies[spell],terrain);

    // 0x4404BD previews the single intended target without consuming combat RNG.
    public BattleForecast? ForecastAt((int X, int Y) cell,bool includePhysicalDetails = false)
    {
        var source = Selected;
        var target = At(cell);
        if (source == null || target == null) return null;
        if (ShowsMovementRange || Input is PlayerInput.Command or PlayerInput.Target or PlayerInput.RepeatAttack)
            return (source.Data.Side >= 2) != (target.Data.Side >= 2)
                ? ForecastPhysicalAttack(source,target,false,includePhysicalDetails) : null;
        if (Input != PlayerInput.CommandTarget || pendingCommand == null || !InCommandRange(source,pendingCommand,cell))
            return null;
        if (pendingCommand.Kind == BattleCommandKind.Special)
            return target.Data.Side >= 2 ? ForecastPhysicalAttack(source,target,true,includePhysicalDetails) : null;
        if (pendingCommand.Kind == BattleCommandKind.Handover)
            return target.Data.Side < 2 ? new(0,0,World.ItemTypeName(ItemType(pendingCommand.Id)),Support:true) : null;
        if (pendingCommand.Kind == BattleCommandKind.Item)
        {
            if ((source.Data.Side >= 2) != (target.Data.Side >= 2)) return null;
            int id = pendingCommand.Id, value = ItemValue(id), type = ItemType(id);
            if (ItemGrowthRefusal(type,target) != null) return null;
            if (type == 75) return new(0,0,"等级上升",value/100,Support:true);
            if (type == 63)
            {
                int hp = Math.Min(target.MaxHP-target.HP,value == 255 ? target.MaxHP : value);
                return new(hp,0,World.ItemTypeName(type),hp,Support:true);
            }
            int mp = type == 64 ? Math.Min(target.MaxMP-target.MP,value == 255 ? target.MaxMP : value) : 0;
            return new(0,mp,ItemEffect(id),Support:true);
        }
        var spell = strategies[pendingCommand.Id];
        if (spell.Id == 14) return null; // 飓风 scans opposing slots without selecting an individual enemy.
        return ForecastStrategy(source,spell,target);
    }

    public IEnumerable<Cell> AiPreviewRange(BattleActor actor)
    {
        if (PlannedStrategy is not int id) return PhysicalRangeCells(actor);
        // The AI overlay uses the strategy record, before any cast-time range override.
        return StrategyPreviewRange(actor.Position,strategies[id].Range);
    }

    private IEnumerable<Cell> StrategyPreviewRange(Cell center,int range)
    {
        if (range == 0xff) yield break;
        for (int y = 0; y < Map.Rows; y++)
            for (int x = 0; x < Map.Columns; x++)
                if (CombatEngine.InRange(range,x-center.X,y-center.Y)) yield return (x,y);
    }

    public BattleForecast? ForecastAiAction(BattleActor source,BattleActor target,bool includePhysicalDetails = false) => PlannedStrategy is int id
        ? ForecastStrategy(source,strategies[id],target)
        : CanAttack(source,target) ? ForecastPhysicalAttack(source,target,false,includePhysicalDetails) : null;

    private BattleForecast ForecastPhysicalAttack(BattleActor source,BattleActor target,bool special,bool includePhysicalDetails)
    {
        int attacker = source.Data.BattleId, defender = target.Data.BattleId;
        int hp = combat.PreviewDamage(attacker,defender,Terrain(source.Position),Terrain(target.Position),special);
        int chance = combat.PhysicalHitChance(attacker,defender,(target.Status & 8) != 0,special);
        return new(-hp,0,"损伤",hp,chance,
            PhysicalDetails:includePhysicalDetails ? combat.PreviewPhysicalDetails(attacker,defender,special) : null);
    }

    private BattleForecast? ForecastStrategy(BattleActor source,BattleStrategy spell,BattleActor target)
    {
        if (!CanCastAt(source,source.Position,spell,target)) return null;
        int amount = PreviewStrategyAmount(source,spell,target);
        int hit = SpellHitChance(source,spell,target,forecast:true);
        if (spell.Id == 22) return new(0,-amount,"损伤",amount,hit);
        if (spell.Id == 62) return new(-MeditationHealth(source),amount,spell.EffectName,amount,Support:true);
        if (spell.Side == 1)
            return new(spell.Effect == 19 ? amount : 0,spell.Effect == 20 ? amount : 0,spell.EffectName,
                spell.Effect is 19 or 20 ? amount : null,hit,true);
        return amount > 0 ? new(-amount,0,"损伤",amount,hit) : new(0,0,spell.EffectName,HitChance:hit);
    }

    public int TerrainPercent(BattleActor unit) => TerrainPercent(unit,unit.Position);

    private int TerrainPercent(BattleActor unit,Cell cell) =>
        combat.TerrainPercent(unit.Data.BattleId,Terrain(cell));
}
