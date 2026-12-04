using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Wagang.Original;

namespace Wagang.Rules;

internal sealed partial class BattleSession
{
    private byte[]? shopRecords;

    internal (int Merchant,int[] Items) ShopStock(int scenario)
    {
        shopRecords ??= StoredArchive.ReadEntry(Path.Combine(sourceDirectory,"data.wa"),2,128*36);
        if (shopRecords.Length < 58*36) throw new InvalidDataException("商店表不完整。");
        int index = (byte)scenario >> 1;
        var row = shopRecords.AsSpan(Math.Min(index,57)*36,36);
        int merchant = index < 58 ? BinaryPrimitives.ReadUInt16LittleEndian(row[2..]) : 0;
        return (merchant,row[20..].ToArray().Where(i => i is >= 87 and <= 103).Select(i => (int)i).Order().ToArray());
    }

    internal int StackPrice(ScriptWorld world,int item,bool buying)
    {
        int price = itemRecords[item*25+0x13];
        // 0x426FF4 checks person 20 directly, even before a script assigns EV[3978].
        if (buying) return price * (world.Field(20,16) == 255 ? 100 : 80);
        return price == 255 ? -1 : price*75;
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
        int slot = World.ItemSlot(piece.Id);
        var previous = World.WornItem(person,slot);
        bag.ClearSlot(index);
        if (previous.Id != 255) bag.Receive(previous);
        World.EquipSlot(person,slot,piece.Id,piece.Level,piece.Experience);
        InventoryChanged = true;
        return true;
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
        return new(this,buying,stock.Merchant,stock.Items);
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

internal sealed class TownShop(AftermathScene scene,bool buying,int merchant,int[] stock)
{
    internal int Merchant => merchant;
    internal bool Buying => buying;
    internal int Cash => scene.Gold;
    internal IEnumerable<int> Items => buying ? stock : scene.Items.Where(p => p.Key is >= 87 and <= 103 && p.Value > 0)
        .Select(p => p.Key).Order();
    internal int Held(int item) => scene.Items.GetValueOrDefault(item);
    internal int Price(int item) => scene.Owner.StackPrice(scene.World,item,buying);

    internal int Maximum(int item)
    {
        if (item is < 87 or > 103 || !scene.CanShop(buying)) return 0;
        int price = Price(item);
        if (!buying) return price < 0 ? 0 : Held(item);
        if (!stock.Contains(item)) return 0;
        int room = Math.Max(0,99-Held(item));
        return price == 0 ? room : Math.Min(room,Cash/price);
    }

    internal bool Trade(int item,int count)
    {
        if (count < 1 || count > Maximum(item)) return false;
        int quantity = buying ? count : -count;
        int remaining = Held(item)+quantity;
        if (remaining == 0) scene.Items.Remove(item); else scene.Items[item] = remaining;
        scene.World.Gold = (int)Math.Clamp(Cash-(long)quantity*Price(item),0,9999999);
        scene.InventoryChanged = true;
        return true;
    }
}
