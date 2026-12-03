using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Wagang.Original;
using Wagang.Rules;
using Cell = (int X, int Y);

namespace Wagang.Desktop;

public partial class Battlefield
{
    private Button skillButton = null!;
    private Button siegeButton = null!;
    private Button strategyButton = null!;
    private Button itemButton = null!;
    private PanelContainer commandPanel = null!;
    private VBoxContainer commandRows = null!;
    private NativeResources? itemIcons;
    private NativeResources? spellIcons;

    private void InitCommandButtons()
    {
        commandPanel = GetNode<PanelContainer>("%Commands");
        commandRows = GetNode<VBoxContainer>("%CommandRows");
        var bar = commandRows;
        var frame = new StyleBoxFlat { BgColor = new Color("c0c0c0"), BorderColor = new Color("686868") };
        frame.SetBorderWidthAll(1);
        foreach (var side in new[]{Side.Left,Side.Right,Side.Top,Side.Bottom}) frame.SetContentMargin(side,3);
        commandPanel.AddThemeStyleboxOverride("panel",frame);
        Button Insert(string name,string caption,int index,Func<Task>? action)
        {
            var button = new Button { Name = name, Text = caption, Disabled = action == null };
            if (action != null) button.Pressed += () => Run(action);
            bar.AddChild(button);
            bar.MoveChild(button,index);
            return button;
        }
        skillButton = Insert("Special","绝招",1,() => BeginCommand(new(BattleCommandKind.Special)));
        siegeButton = Insert("Siege","围攻",2,StartSiege);
        strategyButton = Insert("Strategy","策略",3,() => PickCommand(BattleCommandKind.Strategy));
        Insert("Give","交给",4,null); // 管毅在首战没有可交给的辅助装备。
        itemButton = Insert("Item","道具",5,() => PickCommand(BattleCommandKind.Item));
        foreach (var button in bar.GetChildren().OfType<Button>().Where(b => b.Visible))
        {
            button.CustomMinimumSize = new Vector2(96,30);
            button.AddThemeFontSizeOverride("font_size",14);
            button.AddThemeConstantOverride("h_separation",6);
            button.AddThemeStyleboxOverride("normal",CommandButtonStyle(false));
            button.AddThemeStyleboxOverride("hover",CommandButtonStyle(false));
            button.AddThemeStyleboxOverride("pressed",CommandButtonStyle(true));
            button.AddThemeStyleboxOverride("disabled",CommandButtonStyle(false));
            button.AddThemeColorOverride("font_color",Colors.Black);
            button.AddThemeColorOverride("font_hover_color",Colors.Black);
            button.AddThemeColorOverride("font_pressed_color",Colors.Black);
            button.AddThemeColorOverride("font_focus_color",Colors.Black);
            button.AddThemeColorOverride("font_disabled_color",new Color("777777"));
            button.AddThemeColorOverride("icon_disabled_color",new Color(0.55f,0.55f,0.55f,0.55f));
            button.GuiInput += ev =>
            {
                if (ev is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
                {
                    button.AcceptEvent();
                    Run(Cancel);
                }
            };
        }
        commandPanel.VisibilityChanged += () =>
        {
            if (!commandPanel.Visible) return;
            PositionCommandPanel();
            Callable.From(() =>
            {
                if (commandPanel.Visible)
                    commandRows.GetChildren().OfType<Button>().FirstOrDefault(b => b.Visible && !b.Disabled)?.GrabFocus();
            }).CallDeferred();
        };
        scroll.GetHScrollBar().ValueChanged += _ => PositionCommandPanel();
        scroll.GetVScrollBar().ValueChanged += _ => PositionCommandPanel();
        scroll.Resized += PositionCommandPanel;
    }

    private static StyleBoxFlat CommandButtonStyle(bool pressed)
    {
        var style = new StyleBoxFlat
        {
            BgColor = new Color(pressed ? "d5d5d5" : "efefef"),
            BorderColor = new Color(pressed ? "676767" : "9c9c9c")
        };
        style.SetBorderWidthAll(1);
        style.SetContentMargin(Side.Left,4);
        style.SetContentMargin(Side.Right,4);
        return style;
    }

    private void PositionCommandPanel()
    {
        if (!commandPanel.Visible || game?.Selected is not {} actor) return;
        var bounds = scroll.GetGlobalRect();
        var size = bounds.Size;
        if (scroll.GetVScrollBar().Visible) size.X -= scroll.GetVScrollBar().Size.X;
        if (scroll.GetHScrollBar().Visible) size.Y -= scroll.GetHScrollBar().Size.Y;
        var tile = board.GlobalPosition + new Vector2(actor.Position.X*48,actor.Position.Y*48) - bounds.Position;
        var panel = commandPanel.Size;
        float x = tile.X < MathF.Floor(size.X/2) ? tile.X + 64 : tile.X - panel.X - 16;
        float y = tile.Y - MathF.Truncate((panel.Y-48)/2);
        commandPanel.GlobalPosition = bounds.Position + new Vector2(
            Math.Clamp(x,0,Math.Max(0,size.X-panel.X)), Math.Clamp(y,0,Math.Max(0,size.Y-panel.Y)));
    }

    private void BindCommandArt(string path)
    {
        var icons = new NativeResources(Path.Combine(path,"CmdIcon.dll"));
        itemIcons = new NativeResources(Path.Combine(path,"ItemIcon.dll"));
        spellIcons = new NativeResources(Path.Combine(path,"MgcIcon.dll"));
        var atlas = Enumerable.Range(100,5).Select(id => OriginalArt.Bitmap(icons.Read(2,id),keyIndexZero:true)).ToArray();
        int[] indices = [0,0,0,1,4,2,3];
        for (int i=0;i<indices.Length;i++)
            commandRows.GetChild<Button>(i).Icon = atlas[indices[i]];
    }

    private void RefreshCommandButtons()
    {
        if (skillButton == null || game?.Selected is not {} unit) return;
        skillButton.Disabled = game.SpecialMoveName(unit) == null;
        siegeButton.Disabled = !game.CanSelectSiege();
        // wagan.wa 0x43E0DE and 0x43E0F5 set these before the command window opens.
        strategyButton.Disabled = game.LearnedStrategies(unit).Count == 0;
        itemButton.Disabled = !game.Consumables().Any();
        PositionCommandPanel();
    }

    private async Task BeginCommand(BattleCommand choice)
    {
        if (game!.SelectCommand(choice) is string error) await Dialog("部队命令",error);
        else if (choice.Kind == BattleCommandKind.Strategy && choice.Id is 61 or 63)
        {
            // 0x423CC0 self-targets 聚气 and 豪气 and bypasses the map picker.
            await ResolveCommandTarget(game.Selected!.Position);
            return;
        }
    }

    private async Task PickCommand(BattleCommandKind kind)
    {
        if (game?.Selected is not {} actor) return;
        bool isItem = kind == BattleCommandKind.Item;
        if (!isItem && (actor.Status & 4) != 0)
        {
            await Dialog("策略","正处于穷计状态。");
            return;
        }
        var rows = new List<(int Id,string Name,string Effect,int Number,bool Enabled,int Icon)>();
        if (isItem)
        {
            foreach (int id in game.Consumables())
                rows.Add((id,game.ItemName(id),game.ItemEffect(id),game.Rewards[id],BattleSession.CanUseItemType(id),game.ItemIcon(id)));
        }
        else
        {
            foreach (var s in game.LearnedStrategies(actor))
                rows.Add((s.Id,s.Name,s.EffectName,s.Mp,s.Mp <= actor.MP && BattleSession.SupportsStrategy(s),s.Icon));
        }
        var picker = new ConfirmationDialog
        {
            Title = isItem ? "道具" : $"策略　MP {actor.MP}/{actor.MaxMP}", OkButtonText = "确定", CancelButtonText = "取消",
            Exclusive = true, Transient = true
        };
        var list = new Tree
        {
            Columns = 3, ColumnTitlesVisible = true, HideRoot = true,
            SelectMode = Tree.SelectModeEnum.Row, CustomMinimumSize = new Vector2(325,175)
        };
        string[] columns = isItem ? ["名称","功效","库存"] : ["策略名","效果","MP"];
        for (int i = 0; i < columns.Length; i++) list.SetColumnTitle(i,columns[i]);
        picker.AddChild(list);
        var root = list.CreateItem();
        foreach (var row in rows)
        {
            var item = list.CreateItem(root);
            item.SetText(0,row.Name);
            if ((isItem ? itemIcons : spellIcons) is {} resources)
                item.SetIcon(0,OriginalArt.Bitmap(resources.Read(2,100+row.Icon*2),keyIndexZero:isItem));
            item.SetText(1,row.Effect);
            item.SetText(2,row.Number.ToString());
            item.SetMetadata(0,row.Id);
            item.SetMetadata(1,row.Enabled);
            if (!row.Enabled)
                for (int i = 0; i < 3; i++) item.SetCustomColor(i,Colors.Gray);
        }
        int? Current() => list.GetSelected() is {} selected && selected.GetMetadata(1).AsBool()
            ? selected.GetMetadata(0).AsInt32() : null;
        list.GuiInput += ev =>
        {
            if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right } click ||
                list.GetItemAtPosition(click.Position) is not {} selected) return;
            list.AcceptEvent();
            int id = selected.GetMetadata(0).AsInt32();
            officerRecords ??= new OfficerRecords(directory,chromeArt!.Engine);
            if (isItem) BattleDetail.Item(picker,officerRecords,id);
            else BattleDetail.Strategy(picker,officerRecords,game.LearnedStrategies(actor).First(s => s.Id == id),game.Opening.MapId);
        };
        var answer = new TaskCompletionSource<int?>();
        picker.GetOkButton().Disabled = true;
        list.ItemSelected += () => picker.GetOkButton().Disabled = !Current().HasValue;
        list.ItemActivated += () => { if (Current() is int id) answer.TrySetResult(id); };
        picker.Confirmed += () => { if (Current() is int id) answer.TrySetResult(id); };
        picker.Canceled += () => answer.TrySetResult(null);
        AddChild(picker);
        picker.PopupCentered();
        root.GetFirstChild()?.Select(0);
        list.GrabFocus();
        int? picked = await answer.Task;
        picker.Hide();
        picker.QueueFree();
        if (picked is int idPicked) await BeginCommand(new(kind,idPicked));
    }

    private async Task<bool> CancelCommandTarget()
    {
        if (game?.TargetKind is not {} kind) return false;
        game.Cancel();
        if (kind != BattleCommandKind.Special) await PickCommand(kind);
        return true;
    }

    private async Task<bool> ResolveCommandTarget(Cell pos)
    {
        if (game?.Input != PlayerInput.CommandTarget) return false;
        var actor = game.Selected!;
        var target = game.At(pos);
        var before = (HP:target?.HP ?? 0, MP:target?.MP ?? 0);
        var result = game.UseCommand(pos);
        if (!result.Completed)
        {
            await Dialog("命令",result.Text);
            if (result.ReopenStrategies) await PickCommand(BattleCommandKind.Strategy);
            return true;
        }
        if (result.Hit is {} hit)
        {
            await PresentStrikes([hit],game.SpecialMoveName(actor)!);
            if (result.RaiseAttack)
            {
                FocusCell(actor.Position);
                await board.ShowAttackChange(actor,true);
            }
            if (result.LowerAttack)
            {
                FocusCell(pos);
                await board.ShowAttackChange(target!,false);
            }
        }
        else if (result.Cast is {} cast)
            await PresentCast(actor,target!,cast);
        else if (result.ItemId is {} item)
        {
            FocusCell(actor.Position);
            await board.ShowItem(actor,target!,item,game.ItemType(item),result.ItemOutcome,before,() => FocusCell(pos));
        }
        await CompleteAction();
        return true;
    }
}
