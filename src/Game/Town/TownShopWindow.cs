using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private Task ShowOverflowShop(ScriptWorld world,StoredItem piece) => ShowTownShop(world.OpenOverflowShop(piece));

    private async Task ShowTownShop(TownShop shop)
    {
        var layout = chromeArt!.Layout(shop.Buying ? 327 : 329,decorate:false);
        var window = new Window { Visible = false,Exclusive = true };
        AddChild(window);
        layout.SetUpWindow(window,Theme);
        var done = new TaskCompletionSource();
        string? receipt = null;
        void Close()
        {
            shop.Close();
            done.TrySetResult();
        }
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
        string merchant = shop.Merchant < 1024 ? shop.World.PersonName(shop.Merchant) : "";
        heading.AddChild(new Label { Text = merchant,SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var cash = new Label();
        heading.AddChild(cash);
        if (shop.Incoming is {} piece)
            body.AddChild(new Label { Text = $"仓库已满。卖出一件武具可处理新到的{OfficerData.ItemName(piece.Id)}，直接关闭将放弃此件。",
                AutowrapMode = TextServer.AutowrapMode.WordSmart });
        var tabs = new TabContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        body.AddChild(tabs);
        var equipment = new VBoxContainer { Name = "武器店" };
        var items = new VBoxContainer { Name = "道具店" };
        tabs.AddChild(equipment);
        tabs.AddChild(items);
        void ShowCash() => cash.Text = $"现金　{shop.Cash}";
        var refreshEquipment = BuildWeaponShop(equipment,shop,ShowCash,message => { receipt = message; Close(); });
        var refreshItems = BuildItemShop(items,shop,ShowCash);
        tabs.TabChanged += tab => { if (tab == 0) refreshEquipment(); else refreshItems(); };
        var close = new Button { Text = shop.Incoming.HasValue ? "放弃新武具" : "结束",SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        DialogLayout.StyleButtonInk(close);
        body.AddChild(close);
        close.Pressed += Close;
        refreshEquipment();
        window.PopupCenteredOnOwner();
        try { await done.Task; }
        finally { window.Hide(); window.QueueFree(); }
        if (receipt != null) await Dialog("卖出",receipt);
    }

    private Action BuildItemShop(VBoxContainer body,TownShop shop,Action showCash)
    {
        var list = new Tree { Columns = 5,ColumnTitlesVisible = true,HideRoot = true,SelectMode = Tree.SelectModeEnum.Row,
            SizeFlagsVertical = SizeFlags.ExpandFill };
        string[] titles = ["名称","功效","效果","库存",shop.Buying ? "价格" : "卖价"];
        for (int i=0;i<titles.Length;i++)
        {
            list.SetColumnTitle(i,titles[i]);
            list.SetColumnExpandRatio(i,i < 2 ? 3 : 2);
        }
        StyleReport(list,trackPointer:false);
        body.AddChild(list);
        DialogLayout.BindReportRows(list,(row,button) =>
        {
            if (button == MouseButton.Right)
                BattleDetail.Item(list.GetWindow(),chromeArt!,OfficerData,row.GetMetadata(0).AsInt32());
        });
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
        DialogLayout.StyleButtonInk(confirm);
        footer.AddChild(confirm);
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
                var row = DialogLayout.AddReportRow(root);
                row.SetMetadata(0,id);
                row.SetText(0,OfficerData.ItemName(id));
                row.SetText(1,OfficerData.ItemUse(id));
                row.SetText(2,OfficerData.ItemMagnitude(id,null));
                row.SetText(3,shop.Held(id).ToString());
                int price = shop.Price(id);
                row.SetText(4,price < 0 ? "---" : price.ToString());
                if (selection == null || id == preferred) selection = row;
            }
            showCash();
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
        return () => RefreshList(selected);
    }

    private Action BuildWeaponShop(VBoxContainer body,TownShop shop,Action showCash,Action<string> finishSale)
    {
        var world = shop.World;
        var bag = world.Inventory;
        var people = new DialogComboBox { Visible = shop.Buying,SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
        if (shop.Buying)
        {
            foreach (int id in world.EquipmentParty())
            {
                var p = new OfficerReading(world,id);
                people.AddItem($"{p.Name}　{OfficerData.ClassName(p.ClassId)}　Lv {p.Level}",id);
            }
        }
        body.AddChild(people);
        int Person() => people.Selected < 0 ? -1 : people.GetSelectedId();
        string[] headers = shop.Buying ? ["名称","属性","装备","效果","库存","总数","价格"] : ["名称","属性","Lv","Exp","效果","卖价"];
        var list = new Tree { Columns = headers.Length,HideRoot = true,ColumnTitlesVisible = true,
            SelectMode = Tree.SelectModeEnum.Row,SizeFlagsVertical = SizeFlags.ExpandFill };
        for (int i=0;i<headers.Length;i++)
        {
            list.SetColumnTitle(i,headers[i]);
            list.SetColumnExpandRatio(i,i == 0 ? 3 : 2);
        }
        StyleReport(list,trackPointer:false);
        body.AddChild(list);
        DialogLayout.BindReportRows(list,(row,button) =>
        {
            if (button != MouseButton.Right) return;
            int id = row.GetMetadata(1).AsInt32();
            BattleDetail.Item(list.GetWindow(),chromeArt!,OfficerData,id,
                world.ItemSlot(id) < 2 ? row.GetMetadata(2).AsInt32() : null,row.GetMetadata(3).AsInt32());
        });
        var summary = new Label();
        var status = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        body.AddChild(summary);
        body.AddChild(status);
        var confirm = new Button { Text = shop.Buying ? "确认买进并装备" : "确认卖出",SizeFlagsHorizontal = SizeFlags.ShrinkEnd };
        DialogLayout.StyleButtonInk(confirm);
        body.AddChild(confirm);
        int selected = shop.Incoming.HasValue ? TownShop.IncomingSlot : -1;
        StoredItem piece = StoredItem.Empty;
        void Select()
        {
            var row = list.GetSelected();
            selected = row?.GetMetadata(0).AsInt32() ?? -1;
            piece = row == null ? StoredItem.Empty : new(row.GetMetadata(1).AsInt32(),row.GetMetadata(2).AsInt32(),row.GetMetadata(3).AsInt32());
            int person = Person();
            string? reason = row == null ? (shop.Buying ? "当前没有出售的武具。" : "仓库里没有武具。")
                : shop.Buying ? shop.PurchaseRefusal(person,piece.Id) : shop.Price(piece.Id,piece.Level) < 0 ? "此武具无法卖出。" : null;
            confirm.Disabled = reason != null;
            status.Text = reason ?? "";
            if (!shop.Buying || row == null || person < 0 || !shop.Fits(person,piece)) return;
            int slot = world.ItemSlot(piece.Id);
            var old = world.WornItem(person,slot);
            var p = new OfficerReading(world,person);
            string[] names = ["攻击","防御","精神","反应","士气","HP","MP","机动"];
            var changes = names.Select((name,stat) => (name,delta:p.EquipmentChange(slot,piece,stat)))
                .Where(x => x.delta != 0).Select(x => x.name+x.delta.ToString("+0;-0"));
            string worn = old.Id == 255 ? "空" : OfficerData.ItemName(old.Id);
            status.Text = $"{reason}　现装备　{worn}　{string.Join("　",changes)}".Trim();
        }
        void Refresh()
        {
            int preferred = selected;
            list.Clear();
            var root = list.CreateItem();
            TreeItem? selection = null;
            var counts = bag.Counts();
            var worn = shop.Buying ? Enumerable.Range(0,1024).Where(person => world.Field(person,16) == 0).SelectMany(person => Enumerable.Range(0,3)
                .Select(slot => world.Field(person,20+3*slot)!.Value)).CountBy(id => id).ToDictionary() : null;
            foreach (var (key,item) in shop.Equipment)
            {
                int id = item.Id, price = shop.Price(id,item.Level);
                bool grows = world.ItemSlot(id) < 2;
                int held = counts.GetValueOrDefault(id);
                bool fits = Person() >= 0 && shop.Fits(Person(),item);
                string name = OfficerData.ItemName(id), kind = OfficerData.ItemKind(id);
                if (key == TownShop.IncomingSlot) name += "（新到）";
                string magnitude = OfficerData.ItemMagnitude(id,grows ? item.Level : null);
                string cost = price < 0 ? "---" : price.ToString();
                string[] cells = shop.Buying ? [name,kind,fits ? "○" : "×",magnitude,held.ToString(),(held+worn!.GetValueOrDefault(id)).ToString(),cost]
                    : [name,kind,grows ? item.Level.ToString() : "--",grows ? item.Experience == 255 ? "MAX" : item.Experience.ToString() : "--",magnitude,cost];
                var row = DialogLayout.AddReportRow(root);
                row.SetMetadata(0,key);
                row.SetMetadata(1,id);
                row.SetMetadata(2,item.Level);
                row.SetMetadata(3,item.Experience);
                for (int i=0;i<cells.Length;i++)
                {
                    row.SetText(i,cells[i]);
                    if (price < 0 || shop.Buying && (!fits || shop.Cash < price)) row.SetCustomColor(i,Colors.Gray);
                    else if (key == TownShop.IncomingSlot) row.SetCustomColor(i,Colors.DarkBlue);
                }
                if (selection == null || key == preferred) selection = row;
            }
            selection?.Select(0);
            Select();
            showCash();
            summary.Text = $"仓库装备现存量　{bag.Equipment.Count()}/{PartyInventory.Capacity}";
        }
        people.ItemSelected += _ => Refresh();
        list.ItemSelected += Select;
        confirm.Pressed += () =>
        {
            string message;
            if (shop.Buying)
            {
                int person = Person();
                if (!shop.BuyEquipment(person,piece.Id)) return;
                message = $"{world.PersonName(person)}装备了{OfficerData.ItemName(piece.Id)}。";
            }
            else
            {
                if (shop.SellEquipment(selected,piece) is not {} sale) return;
                message = $"售出{OfficerData.ItemName(piece.Id)}，卖价 {sale.Price}。";
                if (sale.Fruit is int fruit)
                    message += sale.FruitCredit > 0 ? $"{OfficerData.ItemName(fruit)}已满，折价 {sale.FruitCredit}。"
                        : $"获赠{OfficerData.ItemName(fruit)}。";
                if (shop.Incoming is {} incoming && selected != TownShop.IncomingSlot)
                    message += $"{OfficerData.ItemName(incoming.Id)}已入库。";
            }
            board.PlaySound(shop.Buying ? 9 : 10);
            if (shop.Closed) { finishSale(message); return; }
            Refresh();
            status.Text = message;
        };
        return Refresh;
    }
}
