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
        var world = shop.World;
        var bag = world.Inventory;
        var layout = chromeArt!.Layout(shop.Buying ? 327 : 329,decorate:false);
        var body = TownDialogBody(layout);
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation",14);
        body.AddChild(columns);
        var goods = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(goods);
        var group = TownListGroup(goods,shop.Buying ? "商品列表" : "仓库列表");
        var tabs = new TabBar();
        foreach (string state in new[]{"tab_unselected","tab_hovered","tab_disabled"})
            tabs.AddThemeStyleboxOverride(state,Theme.GetStylebox(state,"TabContainer"));
        tabs.AddThemeStyleboxOverride("tab_selected",new StyleBoxFlat { BgColor = new Color("e4e9ef"),
            BorderColor = new Color("627c98"),BorderWidthBottom = 2,
            ContentMarginLeft = 8,ContentMarginRight = 8,ContentMarginTop = 3,ContentMarginBottom = 3 });
        tabs.AddTab("武器店",chromeArt.EquipmentIcon(OfficerData,0));
        tabs.AddTab("道具店",chromeArt.EquipmentIcon(OfficerData,87));
        tabs.AddThemeConstantOverride("icon_max_width",15);
        group.AddChild(tabs);
        string[] weaponColumns = shop.Buying ? ["名称","属性","装备","效果","库存","总数","价格"]
            : ["名称","属性","Lv","Exp","效果","卖价"];
        var weaponList = TownGoodsList(group,weaponColumns,out var sortWeapons);
        var itemList = TownGoodsList(group,["名称","功效","效果","库存",shop.Buying ? "价格" : "卖价"],out var sortItems);
        var status = new Label { Visible = false,AutowrapMode = TextServer.AutowrapMode.WordSmart };
        goods.AddChild(status);
        void ShowStatus(string message)
        {
            status.Text = message;
            status.Visible = message.Length > 0;
        }
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation",8);
        goods.AddChild(footer);
        Label? capacity = shop.Buying ? null : TownFooterNumber(footer,"仓库装备现存量",56);
        if (shop.Buying) footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var balance = TownFooterNumber(footer,"现金",64);
        if (!shop.Buying) footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var close = TownDialogButton(footer,shop.Incoming.HasValue ? "放弃来物" : "结束");
        var panel = shop.Buying ? new TownOfficerPanel(this,columns,world,layout) : null;
        string action = shop.Buying ? "买进" : "卖出";
        bool trading = false;
        string? receipt = null;

        void RefreshEquipment()
        {
            var counts = shop.Buying ? bag.Counts() : null;
            var worn = shop.Buying ? Enumerable.Range(0,1024).Where(id => world.Field(id,16) == 0)
                .SelectMany(id => Enumerable.Range(0,3).Select(slot => world.WornItem(id,slot).Id))
                .CountBy(id => id).ToDictionary() : null;
            weaponList.Clear();
            var weapons = weaponList.CreateItem();
            foreach (var (key,piece) in shop.Equipment)
            {
                int id = piece.Id, price = shop.Price(id,piece.Level);
                bool grows = world.ItemSlot(id) < 2;
                bool fits = panel?.Officer is {} p && shop.Fits(p.Id,piece);
                bool incoming = key == TownShop.IncomingSlot;
                bool unavailable = price < 0 || shop.Buying && shop.Cash < price;
                string name = OfficerData.ItemName(id)+(incoming ? "（新到）" : "");
                string kind = OfficerData.ItemKind(id);
                var effect = OfficerData.ItemListEffect(id,grows ? piece.Level : null);
                string cost = price < 0 ? "---" : price.ToString();
                int held = counts?.GetValueOrDefault(id) ?? 0;
                int total = held+(worn?.GetValueOrDefault(id) ?? 0);
                string[] cells = shop.Buying
                    ? [name,kind,fits ? "○" : "×",effect.Text,held.ToString(),total.ToString(),cost]
                    : [name,kind,grows ? piece.Level.ToString() : "--",grows ? TownExperience(piece.Experience) : "--",effect.Text,cost];
                int[] sort = shop.Buying ? [id,effect.Type,fits ? 1 : 0,effect.Value,held,total,price]
                    : [id,effect.Type,grows ? piece.Level : -1,grows ? piece.Experience : -1,effect.Value,price < 0 ? 65535 : price];
                var row = AddTownGoodsRow(weapons,id,cells,
                    unavailable || shop.Buying && !fits ? Colors.DimGray :
                    incoming ? new Color("174891") : null,sort);
                row.SetMetadata(0,key);
                row.SetMetadata(1,id);
                row.SetMetadata(2,piece.Level);
                row.SetMetadata(3,piece.Experience);
                if (shop.Buying && !fits) row.SetCustomColor(2,TownUnavailableInk);
                if (unavailable) row.SetCustomColor(cells.Length-1,TownUnavailableInk);
            }
            sortWeapons();
        }

        void RefreshItems()
        {
            itemList.Clear();
            var items = itemList.CreateItem();
            foreach (int id in shop.Items)
            {
                int price = shop.Price(id), held = shop.Held(id);
                bool unavailable = price < 0 || shop.Buying && shop.Cash < price;
                var effect = OfficerData.ItemListEffect(id,null);
                var row = AddTownGoodsRow(items,id,[OfficerData.ItemName(id),OfficerData.ItemUse(id),
                    effect.Text,held.ToString(),price < 0 ? "---" : price.ToString()],
                    unavailable ? Colors.DimGray : null,[id,effect.Type,effect.Value,held,price < 0 ? 65535 : price]);
                row.SetMetadata(0,id);
                if (unavailable) row.SetCustomColor(4,TownUnavailableInk);
            }
            sortItems();
        }

        void Refresh()
        {
            panel?.Refresh();
            RefreshEquipment();
            RefreshItems();
            balance.Text = shop.Cash.ToString();
            if (capacity != null) capacity.Text = $"{bag.Equipment.Count()}/{PartyInventory.Capacity}";
        }

        void ChangeTab()
        {
            weaponList.Visible = tabs.CurrentTab == 0;
            itemList.Visible = !weaponList.Visible;
            panel?.SetEnabled(weaponList.Visible);
            ShowStatus(shop.Incoming is {} piece
                ? $"仓库已满。出售一件武具即可收下{OfficerData.ItemName(piece.Id)}。"
                : "");
        }

        static StoredItem ReadPiece(TreeItem row) =>
            new(row.GetMetadata(1).AsInt32(),row.GetMetadata(2).AsInt32(),row.GetMetadata(3).AsInt32());

        async void TradeEquipment(TreeItem row,MouseButton button)
        {
            if (trading || shop.Closed) return;
            var piece = ReadPiece(row);
            var owner = weaponList.GetWindow();
            if (button == MouseButton.Right) { TownItemDetails(owner,world,piece); return; }
            int key = row.GetMetadata(0).AsInt32();
            int person = panel?.Officer?.Id ?? -1;
            int price = shop.Price(piece.Id,piece.Level);
            if (price < 0 || shop.Buying && (person < 0 || !shop.Fits(person,piece) || price > shop.Cash)) return;
            if (shop.Buying && shop.PurchaseRefusal(person,piece.Id) is {} reason)
            {
                ShowStatus(reason);
                return;
            }
            trading = true;
            try
            {
                string name = OfficerData.ItemName(piece.Id);
                if (await AskTownTrade(owner,shop,piece,price) == 0) return;
                if (shop.Buying)
                {
                    if (!shop.BuyEquipment(person,piece.Id)) return;
                    ShowStatus($"{world.PersonDisplayName(person)}装备了{name}。");
                }
                else
                {
                    if (shop.SellEquipment(key,piece) is not {} sale) return;
                    string message = $"售出{name}，获得 {sale.Price} 金。";
                    if (sale.Fruit is int fruit)
                        message += sale.FruitCredit > 0 ? $"{OfficerData.ItemName(fruit)}已满，折价 {sale.FruitCredit} 金。"
                            : $"获赠{OfficerData.ItemName(fruit)}。";
                    if (shop.Incoming is {} incoming && key != TownShop.IncomingSlot)
                        message += $"{OfficerData.ItemName(incoming.Id)}已入库。";
                    if (shop.Closed) receipt = message;
                    else ShowStatus(message);
                }
                board.PlaySound(shop.Buying ? 9 : 10);
                if (shop.Closed) owner.EmitSignal(Window.SignalName.CloseRequested);
                else Refresh();
            }
            finally { trading = false; }
        }

        async void TradeItems(TreeItem row,MouseButton button)
        {
            if (trading || shop.Closed) return;
            int id = row.GetMetadata(0).AsInt32();
            var owner = itemList.GetWindow();
            if (button == MouseButton.Right) { TownItemDetails(owner,world,new(id,0,0)); return; }
            int price = shop.Price(id);
            if (price < 0 || shop.Buying && price > shop.Cash) return;
            trading = true;
            try
            {
                int quantity = await AskTownTrade(owner,shop,new(id,0,0),price,shop.Maximum(id));
                if (!shop.Trade(id,quantity)) return;
                board.PlaySound(shop.Buying ? 9 : 10);
                Refresh();
                ShowStatus($"{action}{OfficerData.ItemName(id)} × {quantity}");
            }
            finally { trading = false; }
        }

        if (panel != null)
        {
            panel.PersonChanged += () =>
            {
                panel.Refresh();
                RefreshEquipment();
            };
            panel.BindListPreview(weaponList,ReadPiece,shop.Fits);
        }
        DialogLayout.BindReportRows(weaponList,TradeEquipment);
        DialogLayout.BindReportRows(itemList,TradeItems);
        tabs.TabChanged += _ => { board.PlaySound(0); ChangeTab(); };
        Refresh();
        ChangeTab();
        try { await ShowReport(layout,closeButton:close); }
        finally { shop.Close(); }
        if (receipt != null) await Dialog("卖出",receipt);
    }
}
