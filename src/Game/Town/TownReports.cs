using System;
using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private Task ShowHoldings()
    {
        var battle = game!;
        var world = storyScene?.World ?? battle.World;
        var bag = world.Inventory;
        var records = OfficerData;
        var tabs = new TabContainer();

        Tree List(string name,string[] headers,int[] widths)
        {
            var list = new Tree { Name = name,Columns = headers.Length,ColumnTitlesVisible = true,HideRoot = true,
                SelectMode = Tree.SelectModeEnum.Row };
            StyleReport(list);
            for (int i=0;i<headers.Length;i++)
            {
                list.SetColumnTitle(i,headers[i]);
                list.SetColumnTitleAlignment(i,TownColumnAlignment(headers[i]));
                list.SetColumnCustomMinimumWidth(i,widths[i]);
            }
            tabs.AddChild(list);
            list.CreateItem();
            DialogLayout.BindReportSort(list);
            DialogLayout.BindReportRows(list,(item,_) =>
                BattleDetail.Item(list.GetWindow(),chromeArt!,records,item.GetMetadata(0).AsInt32(),
                    item.GetMetadata(1).VariantType == Variant.Type.Int ? item.GetMetadata(1).AsInt32() : null,
                    item.GetMetadata(2).AsInt32()));
            return list;
        }

        var gear = List("武具一览",["名称","持有者","属性","效果","Lv","Exp","特殊效果"],[104,76,48,56,36,44,66]);
        var items = List("道具一览",["名称","库存","功效","效果"],[108,44,120,56]);
        tabs.SetTabIcon(0,interfaceArt!.InventoryTabIcon(0));
        tabs.SetTabIcon(1,interfaceArt.InventoryTabIcon(1));

        void Gear(int id,int owner,int? level,int? exp)
        {
            var effect = records.ItemListEffect(id,level);
            bool treasure = records.IsTreasure(id);
            var row = AddTownGoodsRow(gear.GetRoot(),id,
                [records.ItemName(id),owner < 0 ? "仓库" : world.PersonName(owner),records.ItemKind(id),effect.Text,
                 level?.ToString() ?? "--",exp is int experience ? TownExperience(experience) : "--",treasure ? "有" : "无"],
                null,id,owner,effect.Type,-effect.Value,-(level ?? -1),-(exp ?? -1),treasure ? -1 : 0);
            row.SetMetadata(0,id);
            if (owner < 0) DialogLayout.StyleListCellInk(gear,row,1,unselectedInk:DialogLayout.ReportDarkRed);
            if (treasure) DialogLayout.StyleListCellInk(gear,row,6,unselectedInk:DialogLayout.ReportDarkRed);
            if (level is int rank) row.SetMetadata(1,rank);
            row.SetMetadata(2,exp ?? 0);
        }
        foreach (var (id,count) in bag.Stacks.Where(pair => pair.Value > 0).OrderBy(pair => pair.Key))
        {
            var effect = records.ItemListEffect(id,null);
            var row = AddTownGoodsRow(items.GetRoot(),id,
                [records.ItemName(id),count.ToString(),records.ItemUse(id),effect.Text],null,id,-count,effect.Type,-effect.Value);
            row.SetMetadata(0,id);
        }
        // The native default sorts only the warehouse block, then appends worn items by slot and officer ID.
        foreach (var piece in bag.Equipment.OrderBy(piece => piece.Id))
        {
            bool grows = battle.ItemType(piece.Id) < 18;
            Gear(piece.Id,-1,grows ? piece.Level : null,grows ? piece.Experience : null);
        }
        var party = world.PartyMembers().ToArray();
        for (int slot=0;slot<3;slot++)
        foreach (int person in party)
        {
            int field = 20+3*slot;
            if (world.Field(person,field) is not int id || (uint)id >= 104) continue;
            Gear(id,person,slot < 2 ? world.Field(person,field+1) : null,
                slot < 2 ? world.Field(person,field+2) : null);
        }
        var layout = chromeArt!.Layout(325);
        layout.Place(layout.Bounds(1029),tabs);
        layout.Text(2000,TownWarehouseCapacity(bag),align:HorizontalAlignment.Center);
        layout.TextAt(new(108,197,84,10),$"现金  {world.Gold}");
        return ShowReport(layout);
    }

    private async Task ShowChronicle()
    {
        var entries = game!.Chronicle.ToList();
        if (storyScene != null)
            foreach (var entry in storyScene.History) entry.ApplyTo(entries);
        if (entries.Count == 0) { await Dialog("历史情报","目前无记录"); return; }
        if (interfaceArt!.Graphics.DialogPattern(dialogSkin) is not {} pattern)
        {
            await Dialog("历史情报","需要设置对话框花色");
            return;
        }
        var memory = (storyScene?.World ?? game.World).Memory;
        var layout = chromeArt!.Layout(341);
        var text = new RichTextLabel { SizeFlagsVertical = SizeFlags.ExpandFill,SelectionEnabled = true };
        using var image = Image.CreateFromData(48,48,false,Image.Format.L8,pattern);
        var paper = new StyleBoxTexture { Texture = ImageTexture.CreateFromImage(image),
            AxisStretchHorizontal = StyleBoxTexture.AxisStretchMode.Tile,AxisStretchVertical = StyleBoxTexture.AxisStretchMode.Tile };
        foreach (Side side in Enum.GetValues<Side>()) paper.SetContentMargin(side,4);
        text.AddThemeStyleboxOverride("normal",paper);
        text.AddThemeFontOverride("normal_font",new SystemFont
        {
            FontNames = ["SimSun","宋体","Noto Serif CJK SC"],
            FontWeight = 600
        });
        text.AddThemeFontSizeOverride("normal_font_size",14);
        layout.Place(new(5,4,191,179),text);
        var order = layout.Place(layout.Bounds(1031),new CheckBox { Text = layout.Item(1031).Caption,
            ButtonPressed = memory.Variable(4093) != 0 });
        void Fill(bool chronological)
        {
            text.Clear();
            var rows = chronological ? entries.AsEnumerable() : entries.OrderBy(e => e.Category);
            int previous = -1;
            foreach (var entry in rows)
            {
                if (!chronological && previous >= 0 && previous != entry.Category) text.Newline();
                previous = entry.Category;
                text.PushColor(entry.Category switch { 1 => Colors.Black, 2 => Colors.Red, 3 => Colors.Blue, _ => Colors.Magenta });
                if (entry.Id >= 0 && memory.Variable(4092) != 0) text.AddText(entry.Id.ToString());
                text.AddText(entry.Text.Replace("\r",""));
                text.Pop();
                text.Newline();
            }
            text.ScrollToLine(0);
        }
        order.Toggled += value =>
        {
            game.World.Memory.Set(4093,value ? 1 : 0);
            memory.Set(4093,value ? 1 : 0);
            Fill(value);
        };
        Fill(order.ButtonPressed);
        await ShowReport(layout,false);
    }
}
