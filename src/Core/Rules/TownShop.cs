using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed record MerchantStock(int Merchant,int[] Equipment,int[] Items);
internal readonly record struct EquipmentSale(int Price,int? Fruit,int FruitCredit);

internal sealed partial class BattleSession
{
    private byte[]? shopRecords;

    internal MerchantStock ShopStock(int scenario)
    {
        shopRecords ??= StoredArchive.ReadEntry(Path.Combine(sourceDirectory,"data.wa"),2,128*36);
        if (shopRecords.Length < 58*36) throw new InvalidDataException("商店表不完整。");
        int index = (byte)scenario >> 1;
        var row = shopRecords.AsSpan(Math.Min(index,57)*36,36);
        int merchant = index < 58 ? BinaryPrimitives.ReadUInt16LittleEndian(row[2..]) : 0;
        return new(merchant,row[4..20].ToArray().Where(i => i < 104).Select(i => (int)i).Order().ToArray(),
            row[20..].ToArray().Where(i => i is >= 87 and <= 103).Select(i => (int)i).Order().ToArray());
    }
}

internal sealed partial class ScriptWorld
{
    internal TownShop OpenOverflowShop(StoredItem piece) =>
        new(this,battle.ShopStock(values.GetValueOrDefault(ScenarioCounter,battle.BattleNumber)),piece);

    // 0x426FF4 checks person 20 directly, even before a script assigns EV[3978].
    internal int BuyPrice(int item) => items[item*25+0x13] * (Field(20,16) == 255 ? 100 : 80);

    internal int SaleValue(int item,int level)
    {
        int price = items[item*25+0x13];
        if (price == 255) return 65535;
        return ItemSlot(item) < 2 ? price*75*(level+1)/2 : price*75;
    }

    internal EquipmentSale? SellStored(int index,StoredItem expected)
    {
        if ((uint)expected.Id >= 87 || Inventory.At(index) != expected) return null;
        int price = SaleValue(expected.Id,expected.Level);
        if (price == 65535) return null;
        int? fruit = expected.Level != 3 ? null : items[expected.Id*25+17] switch
        {
            0 => 103,2 or 8 => 98,4 or 6 => 102,10 or 12 => 99,14 => 100,16 => 101,_ => null
        };
        Inventory.ClearSlot(index);
        int credit = 0;
        if (fruit is int id)
        {
            // 0x40DA45 passes even the unsellable sentinel to AddGold at the stack cap.
            if (Inventory.Stacks.GetValueOrDefault(id) >= 255) credit = SaleValue(id,0);
            else Inventory.Receive(new(id,255,255));
        }
        Gold += price+credit;
        return new(price,fruit,credit);
    }
}

internal sealed partial class AftermathScene
{
    internal bool TownToolbar => World.Field(0xc02,27) != 0;
    internal bool InventoryChanged { get; set; }
    internal bool CanChangeEquipment => !started && WaitsForInput && TownToolbar && !Flags.Contains(0xf1);

    internal bool CanWear(int person,StoredItem piece) => piece.Id is >= 0 and < 87 &&
        World.CanEquip(person,World.Field(person,17)!.Value,piece.Id,World.ItemSlot(piece.Id));

    internal bool Wear(int person,int index)
    {
        if (!CanChangeEquipment || !World.EquipmentParty().Contains(person)) return false;
        var bag = World.Inventory;
        var piece = bag.At(index);
        if (!CanWear(person,piece)) return false;
        bag.ClearSlot(index);
        PutOn(person,piece);
        return true;
    }

    internal void PutOn(int person,StoredItem piece)
    {
        int slot = World.ItemSlot(piece.Id);
        var previous = World.WornItem(person,slot);
        if (previous.Id != 255) World.Inventory.Receive(previous);
        World.EquipSlot(person,slot,piece.Id,piece.Level,piece.Experience);
        InventoryChanged = true;
    }

    internal bool TakeOff(int person,int slot)
    {
        if (!CanChangeEquipment || (uint)slot > 2 || !World.EquipmentParty().Contains(person)) return false;
        var piece = World.WornItem(person,slot);
        if (piece.Id == 255 || World.Inventory.Equipment.Count() >= PartyInventory.Capacity) return false;
        World.Inventory.Receive(piece);
        World.EquipSlot(person,slot,255,0,0);
        InventoryChanged = true;
        return true;
    }
    internal bool CanShop(bool buying) => !started && WaitsForInput && TownToolbar &&
        !Flags.Contains(buying ? 0xf2 : 0xf3);

    internal TownShop OpenShop(bool buying)
    {
        if (!CanShop(buying)) throw new InvalidOperationException("当前商店未开放。");
        int scenario = Variables.GetValueOrDefault(ScriptWorld.ScenarioCounter,Progress.ScriptNumber);
        var stock = battle.ShopStock(scenario);
        return new(this,buying,stock);
    }

    // Town inventory changes commit at the same checkpoint without consuming a scripted event.
    internal void FinishInventoryChanges(TownView? view)
    {
        if (!InventoryChanged || started) return;
        Progress.View = view;
        started = true;
        Finished = true;
        battle.FinishStory(this);
    }
}

internal sealed class TownShop
{
    internal const int IncomingSlot = -2;
    private readonly AftermathScene? scene;
    private readonly MerchantStock stock;
    private readonly bool buying;
    internal ScriptWorld World { get; }
    internal StoredItem? Incoming { get; }
    internal bool Closed { get; private set; }
    private bool Open => !Closed && (Incoming.HasValue || scene!.CanShop(buying));

    internal TownShop(AftermathScene scene,bool buying,MerchantStock stock) =>
        (this.scene,World,this.buying,this.stock) = (scene,scene.World,buying,stock);

    internal TownShop(ScriptWorld world,MerchantStock stock,StoredItem incoming) =>
        (World,this.stock,Incoming) = (world,stock,incoming);

    internal void Close() => Closed = true;
    internal bool Fits(int person,StoredItem piece) => buying && scene!.CanWear(person,piece);
    internal int Merchant => stock.Merchant;
    internal bool Buying => buying;
    internal int Cash => World.Gold;
    internal IEnumerable<int> Items => buying ? stock.Items : World.Inventory.Stacks.Where(p => p.Key is >= 87 and <= 103 && p.Value > 0)
        .Select(p => p.Key).Order();
    internal int Held(int item) => World.Inventory.Stacks.GetValueOrDefault(item);
    internal int Price(int item,int level = 0)
    {
        if (buying) return World.BuyPrice(item);
        int sale = World.SaleValue(item,level);
        return sale == 65535 ? -1 : sale;
    }

    internal IEnumerable<(int Slot,StoredItem Piece)> Equipment => buying
        ? stock.Equipment.Select(id => (id,new StoredItem(id,1,0)))
        : (Incoming is {} piece ? World.Inventory.OccupiedSlots.Append((Slot:IncomingSlot,Piece:piece)) :
            World.Inventory.OccupiedSlots).OrderBy(row => row.Piece.Id);

    internal string? PurchaseRefusal(int person,int item)
    {
        if (!buying || !Open || !stock.Equipment.Contains(item)) return "当前没有出售这件武具。";
        if (!World.EquipmentParty().Contains(person) || !Fits(person,new(item,1,0)))
            return "该武将无法装备。";
        if (Cash < Price(item)) return "现金不足。";
        if (World.WornItem(person,World.ItemSlot(item)).Id != 255 &&
            World.Inventory.Equipment.Count() >= PartyInventory.Capacity) return "仓库已满，旧装备无法入库。";
        return null;
    }

    internal bool BuyEquipment(int person,int item)
    {
        if (PurchaseRefusal(person,item) != null) return false;
        scene!.PutOn(person,new(item,1,0));
        World.Gold -= Price(item);
        return true;
    }

    internal EquipmentSale? SellEquipment(int index,StoredItem expected)
    {
        if (buying || !Open) return null;
        if (index == IncomingSlot && Incoming == expected)
        {
            int price = Price(expected.Id,expected.Level);
            if (price < 0) return null;
            World.Gold += price;
            Close();
            return new(price,null,0);
        }
        var sale = World.SellStored(index,expected);
        if (!sale.HasValue) return null;
        if (Incoming is {} piece)
        {
            World.Inventory.ReplaceSlot(index,piece);
            Close();
        }
        else scene!.InventoryChanged = true;
        return sale;
    }

    internal int Maximum(int item)
    {
        if (item is < 87 or > 103 || !Open) return 0;
        int price = Price(item);
        if (!buying) return price < 0 ? 0 : Held(item);
        if (!stock.Items.Contains(item)) return 0;
        int room = Math.Max(0,99-Held(item));
        return price == 0 ? room : Math.Min(room,Cash/price);
    }

    internal bool Trade(int item,int count)
    {
        if (count < 1 || count > Maximum(item)) return false;
        int quantity = buying ? count : -count;
        int remaining = Held(item)+quantity;
        if (remaining == 0) World.Inventory.Stacks.Remove(item); else World.Inventory.Stacks[item] = remaining;
        World.Gold = (int)Math.Clamp(Cash-(long)quantity*Price(item),0,9999999);
        if (scene != null) scene.InventoryChanged = true;
        return true;
    }
}
