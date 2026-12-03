using System;

namespace Wagang.Rules;

internal sealed record BattleForecast(BattleActor Target, int HealthChange, int MagicChange, string Effect);

internal sealed partial class BattleSession
{
    public bool TerrainAllowsStrategy(int spell, byte terrain) => FitsTerrain(strategies[spell],terrain);

    // 0x4404BD previews the single intended target without consuming combat RNG.
    public BattleForecast? ForecastAt((int X, int Y) cell)
    {
        var source = Selected;
        var target = At(cell);
        if (source == null || target == null) return null;
        if (Input == PlayerInput.Target || (Input == PlayerInput.CommandTarget && pendingCommand?.Kind == BattleCommandKind.Special))
        {
            if (!CanAttack(source,target)) return null;
            int hp = combat.PreviewDamage(source.Data.PersonId,target.Data.PersonId,Terrain(source.Position),Terrain(cell));
            int chance = combat.PhysicalHitChance(source.Data.PersonId,target.Data.PersonId,(target.Status & 8) != 0);
            return new(target,-hp,0,$"损伤 {hp}　命中 {chance}%");
        }
        if (Input != PlayerInput.CommandTarget || pendingCommand == null || !InCommandRange(source,pendingCommand,cell))
            return null;
        if (pendingCommand.Kind == BattleCommandKind.Item)
        {
            if ((source.Data.Side == 2) != (target.Data.Side == 2)) return null;
            int id = pendingCommand.Id, value = ItemValue(id), type = ItemType(id);
            int hp = type == 63 ? Math.Min(target.MaxHP-target.HP,value == 255 ? target.MaxHP : value) : 0;
            int mp = type == 64 ? Math.Min(target.MaxMP-target.MP,value == 255 ? target.MaxMP : value) : 0;
            return new(target,hp,mp,ItemEffect(id));
        }
        var spell = strategies[pendingCommand.Id];
        if (!CanCastAt(source,source.Position,spell,target)) return null;
        int amount = PreviewStrategyAmount(source,spell,target);
        if (spell.Side == 1)
            return new(target,spell.Effect == 19 ? amount : 0,0,spell.EffectName + (amount > 0 ? $" {amount}" : ""));
        int hit = SpellHitChance(source,spell,target);
        return new(target,-amount,0,(amount > 0 ? $"损伤 {amount}" : spell.EffectName) + $"　命中 {hit}%");
    }
}
