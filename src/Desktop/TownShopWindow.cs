using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Desktop;

public partial class Battlefield
{
    private async Task ShowTownShop(AftermathScene scene,TownShop shop)
    {
        var layout = chromeArt!.Layout(shop.Buying ? 327 : 329,decorate:false);
        var window = new Window { Visible = false,Exclusive = true };
        AddChild(window);
        layout.SetUpWindow(window,Theme);
        var done = new TaskCompletionSource();
        void Close() => done.TrySetResult();
        window.CloseRequested += Close;
        window.WindowInput += input =>
        {
            if (!input.IsActionPressed("ui_cancel")) return;
            window.SetInputAsHandled();
            Close();
        };

        var body = new VBoxContainer { Position = new(10,8), Size = layout.Size-new Vector2(20,16) };
        layout.AddChild(body);
        var heading = new HBoxContainer();
        body.AddChild(heading);
        string merchant = shop.Merchant < 1024 ? scene.World.PersonName(shop.Merchant) : "";
        heading.AddChild(new Label { Text = $"道具店　{merchant}",SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var cash = new Label();
        heading.AddChild(cash);
        var list = new Tree { Columns = 5,ColumnTitlesVisible = true,HideRoot = true,SelectMode = Tree.SelectModeEnum.Row,
            SizeFlagsVertical = SizeFlags.ExpandFill };
        string[] titles = ["名称","功效","效果","库存",shop.Buying ? "价格" : "卖价"];
        for (int i=0;i<titles.Length;i++)
        {
            list.SetColumnTitle(i,titles[i]);
            list.SetColumnExpandRatio(i,i < 2 ? 3 : 2);
        }
        StyleReport(list);
        body.AddChild(list);
        var status = new Label();
        body.AddChild(status);
        var footer = new HBoxContainer();
        body.AddChild(footer);
        footer.AddChild(new Label { Text = "数量" });
        var count = new SpinBox { Step = 1,MinValue = 0,MaxValue = 0,AllowGreater = false,CustomMinimumSize = new(84,0) };
        footer.AddChild(count);
        var total = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        footer.AddChild(total);
        var confirm = new Button { Text = shop.Buying ? "确认买进" : "确认卖出" };
        footer.AddChild(confirm);
        var close = new Button { Text = "结束" };
        footer.AddChild(close);
        close.Pressed += Close;
        int selected = -1;
        void UpdateTotal()
        {
            int quantity = (int)count.Value;
            confirm.Disabled = selected < 0 || quantity < 1 || quantity > shop.Maximum(selected);
            total.Text = confirm.Disabled ? "" : $"合计　{(long)shop.Price(selected)*quantity}";
        }
        void SelectItem(int id)
        {
            selected = id;
            int maximum = shop.Maximum(id);
            count.MinValue = maximum > 0 ? 1 : 0;
            count.MaxValue = maximum;
            count.Value = maximum > 0 ? 1 : 0;
            count.Editable = maximum > 0;
            status.Text = id < 0 ? (shop.Buying ? "当前没有出售的道具。" : "仓库里没有可出售的道具。")
                : maximum > 0 ? "" : !shop.Buying ? "此道具无法卖出。"
                : shop.Held(id) >= 99 ? "库存已达采购上限。" : "现金不足。";
            UpdateTotal();
        }
        void RefreshList(int preferred)
        {
            list.Clear();
            var root = list.CreateItem();
            TreeItem? selection = null;
            foreach (int id in shop.Items)
            {
                var row = list.CreateItem(root);
                StripeRow(list,row,row.GetIndex());
                row.SetMetadata(0,id);
                row.SetText(0,OfficerData.ItemName(id));
                row.SetText(1,OfficerData.ItemUse(id));
                row.SetText(2,OfficerData.ItemMagnitude(id,null));
                row.SetText(3,shop.Held(id).ToString());
                int price = shop.Price(id);
                row.SetText(4,price < 0 ? "---" : price.ToString());
                if (selection == null || id == preferred) selection = row;
            }
            cash.Text = $"现金　{shop.Cash}";
            selection?.Select(0);
            SelectItem(selection?.GetMetadata(0).AsInt32() ?? -1);
        }
        list.ItemSelected += () => SelectItem(list.GetSelected()?.GetMetadata(0).AsInt32() ?? -1);
        count.ValueChanged += _ => UpdateTotal();
        confirm.Pressed += () =>
        {
            count.Apply();
            int quantity = (int)count.Value, id = selected;
            if (!shop.Trade(id,quantity)) return;
            board.PlaySound(shop.Buying ? 9 : 10);
            RefreshList(id);
            status.Text = $"{(shop.Buying ? "买进" : "卖出")}{OfficerData.ItemName(id)} × {quantity}";
        };
        RefreshList(-1);
        window.PopupCentered();
        try { await done.Task; }
        finally { window.Hide(); window.QueueFree(); }
    }
}
