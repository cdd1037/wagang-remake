using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Wagang.Original;
using Wagang.Rules;
using Cell = (int X, int Y);

namespace Wagang.Game;

public partial class GameShell
{
    private Button skillButton = null!;
    private Button siegeButton = null!;
    private Button strategyButton = null!;
    private Button giveButton = null!;
    private Button itemButton = null!;
    private PanelContainer commandPanel = null!;
    private VBoxContainer commandRows = null!;
    private NativeResources? itemIcons;
    private NativeResources? spellIcons;
    private readonly (Texture2D? Icon, Texture2D? Mask)[] commandIcons = new (Texture2D?,Texture2D?)[5];
    private readonly SystemFont commandFont = new() { FontNames = ["Microsoft YaHei","微软雅黑","Noto Sans CJK SC"], FontWeight = 400 };

    private void InitCommandButtons()
    {
        commandPanel = GetNode<PanelContainer>("%Commands");
        commandRows = GetNode<VBoxContainer>("%CommandRows");
        var bar = commandRows;
        var frame = new StyleBoxFlat { BgColor = new Color("c0c0c0"), BorderColor = new Color("686868") };
        frame.SetBorderWidthAll(1);
        foreach (var side in new[]{Side.Left,Side.Right,Side.Top,Side.Bottom}) frame.SetContentMargin(side,1);
        commandPanel.AddThemeStyleboxOverride("panel",frame);
        Button Insert(string name,string caption,int index,Func<Task> action)
        {
            var button = new Button { Name = name, Text = caption };
            button.Pressed += () => Run(action);
            bar.AddChild(button);
            bar.MoveChild(button,index);
            return button;
        }
        skillButton = Insert("Special","绝招",1,() => BeginCommand(new(BattleCommandKind.Special)));
        siegeButton = Insert("Siege","围攻",2,StartSiege);
        strategyButton = Insert("Strategy","策略",3,() => PickCommand(BattleCommandKind.Strategy));
        giveButton = Insert("Give","交给",4,() => PickCommand(BattleCommandKind.Handover));
        itemButton = Insert("Item","道具",5,() => PickCommand(BattleCommandKind.Item));
        int[] iconByRow = [0,0,0,1,4,2,3];
        var normal = CommandButtonStyle(new("efefef"),new("9c9c9c"));
        var hover = CommandButtonStyle(new("b8d5f3"),new("3e73a9"));
        var pressed = CommandButtonStyle(new("d5d5d5"),new("676767"));
        var focus = new StyleBoxFlat { DrawCenter = false, BorderColor = new Color("245b95") };
        focus.SetBorderWidthAll(1);
        foreach (var button in bar.GetChildren().OfType<Button>().Where(b => b.Visible))
        {
            string caption = button.Text;
            int iconIndex = iconByRow[button.GetIndex()];
            button.AccessibilityName = caption;
            button.Text = "";
            button.CustomMinimumSize = new Vector2(96,30);
            button.TextureFilter = CanvasItem.TextureFilterEnum.Nearest;
            button.AddThemeStyleboxOverride("normal",normal);
            button.AddThemeStyleboxOverride("hover",hover);
            button.AddThemeStyleboxOverride("pressed",pressed);
            button.AddThemeStyleboxOverride("hover_pressed",pressed);
            button.AddThemeStyleboxOverride("disabled",normal);
            button.AddThemeStyleboxOverride("focus",focus);
            button.Draw += () => DrawCommandContent(button,caption,iconIndex);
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
                    commandRows.GetChildren().OfType<Button>().FirstOrDefault(b => b.Visible && !b.Disabled)?.GrabFocus(hideFocus:true);
            }).CallDeferred();
        };
    }

    private void DrawCommandContent(Button button,string caption,int iconIndex)
    {
        var ink = button.Disabled ? DialogLayout.DisabledText : Colors.Black;
        var offset = button.GetDrawMode() is BaseButton.DrawMode.Pressed or BaseButton.DrawMode.HoverPressed
            ? Vector2.One : Vector2.Zero;
        var (icon,mask) = commandIcons[iconIndex];
        var texture = button.Disabled ? mask : icon;
        if (texture != null)
        {
            // 0x472403 insets both icons by the vertical gap plus one pixel.
            float gap = MathF.Floor((button.Size.Y-texture.GetHeight())/2);
            var left = offset + new Vector2(gap+1,gap);
            var right = offset + new Vector2(button.Size.X-gap-1-texture.GetWidth(),gap);
            if (button.Disabled)
            {
                button.DrawTexture(texture,left+Vector2.One,Colors.White);
                button.DrawTexture(texture,right+Vector2.One,Colors.White);
            }
            var tint = button.Disabled ? ink : Colors.White;
            button.DrawTexture(texture,left,tint);
            button.DrawTexture(texture,right,tint);
        }
        // 0x471411 uses 9 pt at 96 DPI and centers in the full client rectangle.
        const int size = 12;
        var baseline = offset + new Vector2(0,MathF.Floor((button.Size.Y-commandFont.GetHeight(size))/2 + commandFont.GetAscent(size)));
        if (button.Disabled || dialogSkin == 1)
            button.DrawString(commandFont,baseline+Vector2.One,caption,HorizontalAlignment.Center,button.Size.X,size,Colors.White);
        button.DrawString(commandFont,baseline,caption,HorizontalAlignment.Center,button.Size.X,size,ink);
    }

    private static StyleBoxFlat CommandButtonStyle(Color fill,Color border)
    {
        var style = new StyleBoxFlat { BgColor = fill, BorderColor = border };
        style.SetBorderWidthAll(1);
        style.SetContentMargin(Side.Left,4);
        style.SetContentMargin(Side.Right,4);
        return style;
    }

    private void PositionCommandPanel()
    {
        if (!commandPanel.Visible || game?.Selected is not {} actor) return;
        var bounds = viewport.DrawableBounds;
        var size = bounds.Size;
        var tile = board.GetGlobalTransform()*new Vector2(actor.Position.X*48,actor.Position.Y*48) - bounds.Position;
        var panel = commandPanel.Size;
        float tileSize = 48*board.Scale.X;
        float x = tile.X < MathF.Floor(size.X/2) ? tile.X + tileSize + 16 : tile.X - panel.X - 16;
        float y = tile.Y - MathF.Truncate((panel.Y-tileSize)/2);
        commandPanel.GlobalPosition = bounds.Position + new Vector2(
            Math.Clamp(x,0,Math.Max(0,size.X-panel.X)), Math.Clamp(y,0,Math.Max(0,size.Y-panel.Y)));
    }

    private void BindCommandArt(string path)
    {
        var icons = new NativeResources(OriginalFiles.Resolve(path,"Cmdicon.dll"));
        itemIcons = new NativeResources(OriginalFiles.Resolve(path,"Itemicon.dll"));
        spellIcons = new NativeResources(OriginalFiles.Resolve(path,"Mgcicon.dll"));
        for (int i=0;i<commandIcons.Length;i++)
        {
            var icon = OriginalArt.Bitmap(icons.Read(2,100+i),keyIndexZero:true);
            if (icon == null)
            {
                commandIcons[i] = default;
                continue;
            }
            using var mask = icon.GetImage();
            for (int y=0;y<mask.GetHeight();y++)
            for (int x=0;x<mask.GetWidth();x++)
                mask.SetPixel(x,y,new Color(1,1,1,mask.GetPixel(x,y).A));
            commandIcons[i] = (icon,ImageTexture.CreateFromImage(mask));
        }
        foreach (var button in commandRows.GetChildren().OfType<Button>()) button.QueueRedraw();
    }

    private void RefreshCommandButtons()
    {
        if (skillButton == null || game?.Selected is not {} unit) return;
        skillButton.Disabled = game.SpecialMoveFor(unit) == null;
        siegeButton.Disabled = !game.CanSelectSiege();
        // wagan.wa 0x43E0DE and 0x43E0F5 set these before the command window opens.
        strategyButton.Disabled = game.CommandStrategies(unit).Count == 0;
        giveButton.Disabled = !game.CanHandover(unit);
        itemButton.Disabled = !game.Consumables().Any();
        PositionCommandPanel();
    }

    private async Task<bool> BeginCommand(BattleCommand choice)
    {
        if (game!.SelectCommand(choice) is string error)
        {
            await Dialog("部队命令",error);
            return false;
        }
        if (choice.Kind == BattleCommandKind.Strategy && CampaignSession.SkipsStrategyPicker(choice.Id) ||
            choice.Kind == BattleCommandKind.Special && game.SpecialMoveFor(game.Selected!) == SpecialMove.Intimidate)
            await ResolveCommandTarget(game.Selected!.Position);
        return true;
    }

    private async Task PickCommand(BattleCommandKind kind)
    {
        if (game?.Selected is not {} actor) return;
        if (game.Input == PlayerInput.Command) game.StartPlayerCommand();
        bool handover = kind == BattleCommandKind.Handover;
        if (handover && !CampaignSession.UsesHandoverBag(actor))
        {
            await BeginCommand(new(kind,actor.Equipment(2)));
            return;
        }
        if (kind == BattleCommandKind.Strategy && (actor.Status & 4) != 0)
        {
            await Dialog("策略","正处于穷计状态。");
            return;
        }
        while (await ChooseCommandEntry(kind,actor) is int id)
            if (await BeginCommand(new(kind,id)) || kind != BattleCommandKind.Strategy) return;
        if (kind == BattleCommandKind.Strategy && game.CancelStrategyList())
            await CompleteAction();
    }

    private async Task<int?> ChooseCommandEntry(BattleCommandKind kind,BattleActor actor)
    {
        var game = this.game!;
        bool handover = kind == BattleCommandKind.Handover, isItem = kind != BattleCommandKind.Strategy;
        var rows = new List<(int Id,string Name,string Effect,int Number,bool Enabled,int Icon)>();
        if (handover)
        {
            var counts = game.Rewards;
            foreach (int id in game.HandoverItems(actor))
                rows.Add((id,game.ItemName(id),OfficerData.ItemUse(id),counts[id],true,game.ItemIcon(id)));
        }
        else if (isItem)
        {
            foreach (int id in game.Consumables())
            {
                string effect = game.ItemType(id) == 63 ? OfficerData.ItemUse(id) : game.ItemEffect(id);
                rows.Add((id,game.ItemName(id),effect,game.World.Inventory.Stacks[id],CampaignSession.CanUseItemType(id),game.ItemIcon(id)));
            }
        }
        else
        {
            foreach (var s in game.CommandStrategies(actor))
                rows.Add((s.Id,s.Name,s.EffectName,game.BaseStrategyCost(s),game.StrategyCost(actor,s,actor.Position) <= actor.MP && CampaignSession.SupportsStrategy(s),s.Icon));
        }
        var picker = new Window { Visible = false, Exclusive = true };
        AddChild(picker);
        var layout = chromeArt!.Layout(isItem ? 242 : 282);
        layout.SetUpWindow(picker,Theme,handover ? "交给" : isItem ? "道具" : "策略");
        var answer = new TaskCompletionSource<int?>();
        layout.Button(2,() => answer.TrySetResult(null));
        picker.CloseRequested += () => answer.TrySetResult(null);
        picker.WindowInput += input =>
        {
            if (input.IsActionPressed("ui_cancel")) { picker.SetInputAsHandled(); answer.TrySetResult(null); }
        };
        var list = layout.Place(layout.Bounds(1313),new Tree {
            Columns = 3, ColumnTitlesVisible = true, HideRoot = true, SelectMode = Tree.SelectModeEnum.Row });
        StyleReport(list);
        if (!isItem)
        {
            layout.Text(1002,actor.Data.Name);
            layout.Text(1485,"MP");
            int remaining = actor.MP;
            var meter = layout.MeterBar(chromeArt,1380,actor.MaxMP,1,() => remaining,actor.MP);
            var label = layout.Text(1380,$"{remaining}/{actor.MaxMP}",align:HorizontalAlignment.Right);
            void PreviewCost(TreeItem? row)
            {
                remaining = actor.MP;
                if (row != null && row.GetMetadata(1).AsBool())
                    remaining -= game.StrategyCost(actor,game.strategies[row.GetMetadata(0).AsInt32()],actor.Position);
                label.Text = $"{remaining}/{actor.MaxMP}";
                meter.QueueRedraw();
            }
            list.ItemSelected += () => PreviewCost(list.GetSelected());
            list.GuiInput += ev =>
            {
                if (ev is InputEventMouseMotion motion) PreviewCost(list.GetItemAtPosition(motion.Position));
            };
            list.MouseExited += () => PreviewCost(null);
        }
        string[] columns = isItem ? ["名称","功效","库存"] : ["策略名","效果","MP"];
        for (int i=0;i<3;i++)
        {
            list.SetColumnTitle(i,columns[i]);
            list.SetColumnTitleAlignment(i,i == 0 ? HorizontalAlignment.Left : i == 1 ? HorizontalAlignment.Center : HorizontalAlignment.Right);
            list.SetColumnExpand(i,true);
            list.SetColumnExpandRatio(i,i == 2 ? 1 : 2);
        }
        var root = list.CreateItem();
        // The native item picker marks the name column as sorted when opened.
        DialogLayout.BindReportSort(list,lastColumn:isItem ? 0 : -1);
        foreach (var row in rows)
        {
            var item = DialogLayout.AddReportRow(root);
            item.SetText(0,row.Name);
            if ((isItem ? itemIcons : spellIcons) is {} resources)
                item.SetIcon(0,OriginalArt.Bitmap(resources.Read(2,100+row.Icon*2),keyIndexZero:isItem));
            item.SetText(1,row.Effect);
            item.SetText(2,row.Number.ToString());
            item.SetTextAlignment(1,HorizontalAlignment.Center);
            item.SetTextAlignment(2,HorizontalAlignment.Right);
            item.SetMetadata(0,row.Id);
            item.SetMetadata(1,row.Enabled);
            DialogLayout.SetReportSortKeys(item,row.Id,isItem ? game.ItemType(row.Id) : game.strategies[row.Id].Effect,
                isItem ? -row.Number : row.Number);
            if (!row.Enabled)
                for (int i = 0; i < 3; i++) item.SetCustomColor(i,Colors.Gray);
            if (!isItem && game.StrategyCost(actor,game.strategies[row.Id],actor.Position) > actor.MP)
                item.SetCustomColor(2,DialogLayout.ReportDarkRed);
        }
        DialogLayout.BindReportRows(list,(item,button) =>
        {
            int id = item.GetMetadata(0).AsInt32();
            if (button == MouseButton.Right)
            {
                if (isItem) BattleDetail.Item(picker,chromeArt!,OfficerData,id);
                else BattleDetail.Strategy(picker,chromeArt!,OfficerData,game.strategies[id],game);
            }
            else if (item.GetMetadata(1).AsBool()) answer.TrySetResult(id);
        });
        picker.PopupCenteredOnOwner();
        list.GrabFocus();
        int? picked = await answer.Task;
        picker.Hide();
        picker.QueueFree();
        return picked;
    }

    private async Task<bool> CancelCommandTarget()
    {
        if (game?.TargetKind is not {} kind) return false;
        game.Cancel();
        if (kind == BattleCommandKind.Handover) board.PlaySound(1);
        if (kind is BattleCommandKind.Strategy or BattleCommandKind.Item ||
            (kind == BattleCommandKind.Handover && CampaignSession.UsesHandoverBag(game.Selected!)))
            await PickCommand(kind);
        return true;
    }

    private async Task<bool> ResolveCommandTarget(Cell pos)
    {
        if (game?.Input != PlayerInput.CommandTarget) return false;
        var actor = game.Selected!;
        var target = game.At(pos);
        if (game.TargetKind == BattleCommandKind.Handover)
        {
            bool inRange = game.AttackCells.Contains(pos);
            if (target == actor || (target == null && inRange)) return true;
            if (!inRange || target?.Data.Side >= 2) board.PlaySound(2);
        }
        if (game.TargetKind == BattleCommandKind.Strategy && target == null && game.AttackCells.Contains(pos)) return true;
        var before = (HP:target?.HP ?? 0, MP:target?.MP ?? 0, Level:target?.Level ?? 0, Sprite:target?.Data.Sprite ?? 0);
        var result = game.UseCommand(pos,deferItem:true);
        if (!result.Completed)
        {
            if (result.RefusalSound is int sound) board.PlaySound(sound);
            await Dialog("命令",result.Text);
            if (result.ReopenStrategies) await PickCommand(BattleCommandKind.Strategy);
            return true;
        }
        if (result.Special is {} special)
            await PresentStrikes([new(special.Hits)],special);
        else if (result.Cast is {} cast)
        {
            await PresentCast(actor,target!,cast);
            if (game.Input == PlayerInput.RepeatStrategy && game.CanActManually(actor) && (actor.Status & 4) == 0)
            {
                await PickCommand(BattleCommandKind.Strategy);
                return true;
            }
        }
        else if (result.HandoverItemId is {} accessory)
        {
            FocusCell(actor.Position);
            await board.ShowHandover(actor,target!,accessory,() => FocusCell(pos));
            await messages.Talk(result.Text,true,1,isNotice:true);
        }
        else if (result.ItemId is {} item)
        {
            FocusCell(actor.Position);
            var recipient = target!;
            int type = game.ItemType(item);
            await board.ShowItem(actor,recipient,item,type,result.ItemOutcome,before,() => FocusCell(pos),result.SettleItem);
            if (type == 76)
            {
                int cls = recipient.Data.ClassId;
                await messages.Talk($"{recipient.Data.Name}的兵种提升为{OfficerData.ClassName(cls)}！",true,1,isNotice:true);
                foreach (var spell in game.LearnedStrategies(cls,recipient.Level))
                    if (spell.LearningLevels[cls-1] == 0)
                        await messages.Talk($"学会了「{spell.Name}」策略！",true,1,isNotice:true);
            }
        }
        await CompleteAction();
        return true;
    }
}
