using System;
using System.Collections.Generic;
using System.Linq;
using Wagang.Original;
using Cell = (int X, int Y);

namespace Wagang.Rules;

internal enum BattleCommandKind { Item, Strategy, Special, Handover }
internal sealed record BattleCommand(BattleCommandKind Kind, int Id = -1);
internal sealed record CommandResult(bool Completed, string Text, SpecialAttack? Special = null,
    StrategyCast? Cast = null, int? ItemId = null, string ItemOutcome = "",
    bool ReopenStrategies = false, int? HandoverItemId = null, Action? SettleItem = null, int? RefusalSound = null);

internal sealed partial class CampaignSession
{
    private BattleCommand? pendingCommand;
    public BattleCommandKind? TargetKind => pendingCommand?.Kind;
    public int StrategyCursorArea => Input == PlayerInput.CommandTarget &&
        Selected is {} actor && pendingCommand is { Kind: BattleCommandKind.Strategy } spell ? StrategyArea(actor,strategies[spell.Id]) : 0;

    public string ItemName(int id)
    {
        var bytes = Data.Items[id][..17];
        return OriginalText.ReadField(bytes);
    }

    public int ItemType(int id) => Data.Items[id][17];
    public int ItemIcon(int id) => Data.Items[id][20];
    internal int ItemValue(int id) => Data.Items[id][21];
    internal int EquipmentValue(int id,int level) => CombatGear.ValueAtLevel(Data.Items[id],level);
    public IEnumerable<int> Consumables() =>
        World.Inventory.Stacks.Where(p => p.Value > 0).Select(p => p.Key).Order();
    public string ItemEffect(int id) => ItemType(id) switch
    {
        63 => ItemValue(id) == 255 ? "恢复全部血量" : $"恢复血量 {ItemValue(id)}",
        64 => $"恢复策略值 {ItemValue(id)}",
        65 => "解除混乱、迷失", 66 => "解除中毒、麻痹", 67 => "解除异常状态", 68 => "解除穷计、怯力",
        69 => "五项基本能力提升", 70 => "提升武艺", 71 => "提升智谋", 72 => "提升统制", 73 => "提升感知",
        74 => "提升胆魄", 75 => "提升等级", 76 => "提升兵种", _ => ""
    };

    public static bool CanUseItemType(int id) => id is >= 87 and <= 103;

    // Cancelling the second list spends the action, including a flag inherited from an AI cast.
    public bool CancelStrategyList()
    {
        if (Input is not (PlayerInput.Command or PlayerInput.RepeatStrategy) || !World.Tables.SecondCast) return false;
        World.Tables.SecondCast = false;
        Input = PlayerInput.Command;
        return true;
    }

    public bool CanSelectSpecial() => Input == PlayerInput.Command && Selected is {} actor &&
        CanActManually(actor) && SpecialMoveFor(actor) is {} move && HasSpecialTarget(actor,move);

    private bool HasSpecialTarget(BattleActor actor,SpecialMove move) => move == SpecialMove.Intimidate
        ? NearbySpecialTargets(actor).Length != 0
        : Actors.Any(u => u.Active && u.Data.Slot >= 35 &&
            InSpecialRange(actor,u.Position.X-actor.Position.X,u.Position.Y-actor.Position.Y));

    private bool InSpecialRange(BattleActor actor,int x,int y) =>
        (actor.Status & 0x20) == 0 && CombatEngine.InRange(combat.SpecialRange(actor.Data.BattleId),x,y);

    public string? SelectCommand(BattleCommand command)
    {
        bool repeat = Input == PlayerInput.RepeatStrategy && command.Kind == BattleCommandKind.Strategy;
        if ((!repeat && Input != PlayerInput.Command) || Selected is not {} actor || !CanActManually(actor)) return "当前无法下达命令。";
        switch (command.Kind)
        {
            case BattleCommandKind.Handover:
                if (!CanHandover(actor) || !HandoverItems(actor).Contains(command.Id)) return "没有可交出的辅助装备。";
                break;
            case BattleCommandKind.Item:
                if (!CanUseItemType(command.Id) || World.Inventory.Stacks.GetValueOrDefault(command.Id) < 1) return "没有可使用的道具。";
                break;
            case BattleCommandKind.Strategy:
                if ((actor.Status & 4) != 0) return "正处于穷计状态。";
                var spell = strategies[command.Id];
                if (!KnowsCommandStrategy(actor,spell) || !SupportsStrategy(spell)) return "无法使用该策略。";
                if (actor.MP < StrategyCost(actor,spell,actor.Position)) return "ＭＰ不足。";
                if (spell.Id == 62 && actor.HP < 3) return "ＨＰ不足。";
                if (spell.Id == 57 && UsedReactivation(actor)) return "不能再用了！";
                if (spell.Effect == 0 && WeatherKind > 1 && combat.EquipmentEffect(actor.Data.BattleId,50) == null)
                    return "在恶劣天气时无法使用。";
                if (spell.Side == 0 && !SkipsStrategyPicker(spell.Id) &&
                    !Actors.Any(u => u.Active && (u.Data.Side >= 2) != (actor.Data.Side >= 2) && InCommandRange(actor,command,u.Position)))
                    return "范围内没有敌军部队。";
                break;
            case BattleCommandKind.Special:
                if (SpecialMoveFor(actor) is not {} move) return "无法施展绝招。";
                if (actor.MP != actor.MaxMP && actor.MaxMP != 1 && combat.EquipmentEffect(actor.Data.BattleId,58) == null)
                    return "MP未满";
                if (!HasSpecialTarget(actor,move)) return "范围内没有敌军部队。";
                break;
        }
        StartPlayerCommand();
        pendingCommand = command;
        Input = PlayerInput.CommandTarget;
        return null;
    }

    private bool InCommandRange(BattleActor actor,BattleCommand command,Cell dest)
    {
        int x = dest.X - actor.Position.X,y = dest.Y - actor.Position.Y;
        return command.Kind switch
        {
            BattleCommandKind.Handover => CombatEngine.InRange(1,x,y),
            BattleCommandKind.Item => CombatEngine.InRange(1,x,y,true),
            BattleCommandKind.Strategy when SkipsStrategyPicker(command.Id) => dest == actor.Position,
            BattleCommandKind.Strategy => CombatEngine.InRange(EffectiveCastRange(actor,strategies[command.Id]),x,y,strategies[command.Id].Side == 1),
            BattleCommandKind.Special when SpecialMoveFor(actor) == SpecialMove.Intimidate => dest == actor.Position,
            BattleCommandKind.Special => InSpecialRange(actor,x,y),
            _ => InRange(actor,dest)
        };
    }

    private IEnumerable<Cell> CommandTargetCells()
    {
        if (Selected == null || pendingCommand == null) yield break;
        for (int y = 0; y < Map.Rows; y++)
            for (int x = 0; x < Map.Columns; x++)
                if (InCommandRange(Selected,pendingCommand,(x,y))) yield return (x,y);
    }

    public CommandResult UseCommand(Cell dest,bool deferItem = false)
    {
        if (Selected is not {} actor || !CanActManually(actor) || pendingCommand is not {} action || Input != PlayerInput.CommandTarget)
            return new(false,"当前无法下达命令。");
        if (!InCommandRange(actor,action,dest)) return new(false,"不在范围之内。");
        if (At(dest) is not {} target) return new(false,"请选择部队。");
        bool friendly = target.Data.Side < 2;
        string result;
        SpecialAttack? special = null;
        StrategyCast? cast = null;
        Action? settleItem = null;
        string itemOutcome = "";
        switch (action.Kind)
        {
            case BattleCommandKind.Handover:
                if (!friendly) return new(false,"这是敌军部队。");
                if (TryHandover(actor,target,action.Id) is {} handoverError) return new(false,handoverError);
                result = $"交出{ItemName(action.Id)}";
                break;
            case BattleCommandKind.Item:
                if (!friendly) return new(false,"这是敌军部队。");
                if (World.Inventory.Stacks.GetValueOrDefault(action.Id) < 1) return new(false,"没有可使用的道具。");
                int type = ItemType(action.Id);
                if (ItemGrowthRefusal(type,target) is {} refusal) return new(false,refusal);
                string? effect;
                if (deferItem && type is >= 63 and <= 68)
                {
                    effect = ItemEffect(action.Id);
                    settleItem = () => ApplyItem(action.Id,target);
                }
                else effect = ApplyItem(action.Id,target);
                if (effect == null) return new(false,"该项能力已经达到100，不能再提升了。");
                itemOutcome = effect;
                World.Inventory.RemoveFirst(action.Id);
                actor.Face(actor.Position,dest);
                result = $"{actor.Data.Name}使用{ItemName(action.Id)}\n{target.Data.Name}　{effect}";
                break;
            case BattleCommandKind.Strategy:
                var spell = strategies[action.Id];
                if (!SkipsStrategyPicker(spell.Id) && friendly != (spell.Side == 1)) return new(false,"不能对这支部队使用。");
                if (spell.Id is 44 or 45 or 57 && actor == target)
                {
                    Cancel();
                    return new(false,"不能对自己使用。",ReopenStrategies:true,RefusalSound:2);
                }
                if (!SkipsStrategyPicker(spell.Id) && !SuitableStrategyTerrain(actor,spell,target))
                {
                    Cancel();
                    return new(false,"不能在这里使用。",ReopenStrategies:true);
                }
                if (!CanCastAt(actor,actor.Position,spell,target)) return new(false,"不能在这里使用。");
                cast = CastStrategy(actor,spell,target);
                result = $"{actor.Data.Name}施展{spell.Name}";
                break;
            default:
                if (SpecialMoveFor(actor) is not {} move) return new(false,"无法施展绝招。");
                if (move == SpecialMove.Intimidate && NearbySpecialTargets(actor).Length == 0) return new(false,"范围内没有敌军部队。");
                if (friendly && move != SpecialMove.Intimidate) return new(false,"请选择敌军部队。");
                special = UseSpecialMove(actor,target,move);
                result = special.Name;
                break;
        }
        pendingCommand = null;
        Input = PlayerInput.Command;
        return new(true,result,special,cast,action.Kind == BattleCommandKind.Item ? action.Id : null,itemOutcome,
            HandoverItemId:action.Kind == BattleCommandKind.Handover ? action.Id : null,SettleItem:settleItem);
    }

    private static string? ItemGrowthRefusal(int type,BattleActor target)
    {
        if (type == 75 && target.Level >= 70) return "不能再升级了。";
        if (type != 76) return null;
        int cls = target.Data.ClassId;
        if (cls > 38) return "这是不能提升兵种的部队。";
        if (cls%3 == 2) return "不能再提升兵种了。";
        int required = (cls%3+1)*20;
        return target.Level < required ? $"下一个兵种需要等级{required}以上。" : null;
    }

    private string? ApplyItem(int id,BattleActor target)
    {
        int pid = target.Data.BattleId, value = ItemValue(id), type = ItemType(id);
        if (type == 63) return $"血量 +{combat.ChangeHealth(pid,value == 255 ? target.MaxHP : value)}";
        if (type == 64) return $"策略值 +{combat.ChangeMagic(pid,value == 255 ? target.MaxMP : value)}";
        if (type is >= 65 and <= 68)
        {
            target.Status &= ~(type switch { 65 => 0x48, 66 => 0x12, 67 => 0x7e, _ => 0x24 });
            return ItemEffect(id);
        }
        if (type == 69)
        {
            for (int i = 0; i < 5; i++)
            {
                combat.AddStat(pid,i,2);
                WriteLiveField(target,9+i,Math.Min(100,combat.RawStat(pid,i)+2));
            }
            return ItemEffect(id);
        }
        if (type == 75)
        {
            int fruitCount = 0x55a400+target.Data.PersonId;
            World.Memory.Write(fruitCount,World.Memory.Read(fruitCount)+1,1);
            combat.AwardLevelFruit(pid,value);
            return ItemEffect(id);
        }
        if (type == 76)
        {
            combat.ApplyPromotionVitals(pid);
            World.SetField(target.Data.PersonId,17,target.Data.ClassId+1);
            return ItemEffect(id);
        }
        int stat = type switch { 70 => 0, 71 => 2, 72 => 1, 73 => 3, 74 => 4, _ => throw new InvalidOperationException() };
        return combat.TryUseFruit(pid,stat,value) ? ItemEffect(id) + $" +{value}" : null;
    }
}
