using System.Linq;
using System.Threading.Tasks;
using Godot;
using Wagang.Rules;

namespace Wagang.Game;

public partial class GameShell
{
    private Task ShowTownEquipment(StoryScene scene)
    {
        var world = scene.World;
        var bag = world.Inventory;
        var chrome = chromeArt!;
        var layout = chrome.Layout(328);
        var people = world.EquipmentParty().Select(id => new OfficerReading(world,id)).ToArray();
        OfficerReading? officer = null;
        (int Slot,StoredItem Piece)? preview = null;
        var selector = layout.Place(layout.Bounds(1098) with { Height = 15 },new DialogComboBox());
        foreach (var p in people) selector.AddItem($"{p.Name}　{OfficerData.ClassName(p.ClassId)}",p.Id);
        var tree = layout.Place(layout.Bounds(1457),new Tree { Columns = 6,HideRoot = true,ColumnTitlesVisible = true,
            SelectMode = Tree.SelectModeEnum.Row });
        string[] headers = ["名称","属性","Lv","Exp","效果","装备"];
        int[] widths = [95,48,29,37,64,42];
        for (int i=0;i<headers.Length;i++)
        {
            tree.SetColumnTitle(i,headers[i]);
            tree.SetColumnExpandRatio(i,widths[i]);
        }
        StyleReport(tree);
        var count = layout.Text(2000,"",align:HorizontalAlignment.Center);
        var previous = layout.Place(layout.Bounds(1027),new Button { Text = layout.Item(1027).Caption });
        var next = layout.Place(layout.Bounds(1028),new Button { Text = layout.Item(1028).Caption });
        int[] names = [1459,1460,1461,1462,1463,1464,1465,1466];
        int[] values = [1173,1174,1179,1180,1181,1159,1182,1183];
        int[] differences = [1016,1017,1178,1177,1176,1019,1015,1018];
        var stats = values.Select(id => layout.Text(id,"")).ToArray();
        var changes = differences.Select(id => layout.Text(id,"")).ToArray();
        foreach (int id in names) layout.Text(id,layout.Item(id).Caption);
        layout.Text(1458,"Lv");
        var level = layout.Text(1137,"");
        var portrait = layout.Place(layout.Bounds(1076),new TextureRect { ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered });
        var buttons = new Button[3];
        for (int slot=0;slot<3;slot++)
        {
            int s = slot;
            buttons[s] = layout.Place(layout.Bounds(1424+s),new Button { AutowrapMode = TextServer.AutowrapMode.WordSmart });
            buttons[s].Pressed += () =>
            {
                if (officer == null || !scene.TakeOff(officer.Id,s)) return;
                board.PlaySound(1);
                Refresh();
            };
            buttons[s].MouseEntered += () => Preview(s,StoredItem.Empty);
            buttons[s].MouseExited += () => Preview(-1,StoredItem.Empty);
        }
        void Choose(int index)
        {
            if ((uint)index >= people.Length) return;
            selector.Select(index);
            Refresh();
        }
        void Preview(int slot,StoredItem piece)
        {
            if (officer == null || preview == (slot,piece)) return;
            preview = (slot,piece);
            int[] current = [officer.MaxHP,officer.MaxMP,officer.Stat(0),officer.Stat(1),officer.Stat(2),officer.Stat(3),officer.Stat(4),officer.BaseMovement];
            int[] kinds = [5,6,0,1,2,3,4,7];
            for (int i=0;i<current.Length;i++)
            {
                stats[i].Text = current[i].ToString();
                int delta = slot < 0 ? 0 : officer.EquipmentChange(slot,piece,kinds[i]);
                changes[i].Text = delta == 0 ? "" : delta.ToString("+0;-0");
            }
        }
        void Refresh()
        {
            tree.Clear();
            var root = tree.CreateItem();
            officer = selector.Selected >= 0 ? new OfficerReading(world,people[selector.Selected].Id) : null;
            preview = null;
            int stored = bag.Equipment.Count();
            count.Text = $"{stored}/{PartyInventory.Capacity}";
            previous.Disabled = selector.Selected <= 0;
            next.Disabled = selector.Selected+1 >= people.Length;
            level.Text = officer?.Level.ToString() ?? "";
            portrait.Texture = officer == null ? null : FaceTexture(world.Portrait(officer.Id),keyBlack:false);
            for (int s=0;s<3;s++)
            {
                var piece = officer == null ? StoredItem.Empty : world.WornItem(officer.Id,s);
                bool empty = piece.Id == 255;
                string name = s switch { 0 => "武器",1 => "护具",_ => "辅助" };
                buttons[s].Text = name+"\n"+(empty ? "无" : OfficerData.ItemName(piece.Id));
                if (!empty && s < 2) buttons[s].Text += $"\nLv {piece.Level}　Exp {Experience(piece)}";
                buttons[s].Disabled = empty || stored >= PartyInventory.Capacity;
                buttons[s].TooltipText = empty ? "" : stored >= PartyInventory.Capacity ? "仓库已满" : "卸下装备";
            }
            foreach (var (index,piece) in bag.OccupiedSlots.OrderBy(row => row.Piece.Id))
            {
                var row = tree.CreateItem(root);
                row.SetMetadata(0,index);
                StripeRow(tree,row,row.GetIndex());
                bool wearable = officer != null && scene.CanWear(officer.Id,piece);
                bool grows = world.ItemSlot(piece.Id) < 2;
                string[] cells = [OfficerData.ItemName(piece.Id),OfficerData.ItemKind(piece.Id),grows ? piece.Level.ToString() : "--",
                    grows ? Experience(piece) : "--",OfficerData.ItemMagnitude(piece.Id,grows ? piece.Level : null),wearable ? "○" : "×"];
                for (int i=0;i<cells.Length;i++)
                {
                    row.SetText(i,cells[i]);
                    if (!wearable) row.SetCustomColor(i,Colors.Gray);
                }
            }
            Preview(-1,StoredItem.Empty);
        }
        static string Experience(StoredItem piece) => piece.Experience == 255 ? "MAX" : piece.Experience.ToString();
        previous.Pressed += () => Choose(selector.Selected-1);
        next.Pressed += () => Choose(selector.Selected+1);
        selector.ItemSelected += _ => Refresh();
        tree.GuiInput += input =>
        {
            if (input is not InputEventMouseMotion motion) return;
            var row = tree.GetItemAtPosition(motion.Position);
            var piece = bag.At(row?.GetMetadata(0).AsInt32() ?? -1);
            Preview(officer != null && scene.CanWear(officer.Id,piece) ? world.ItemSlot(piece.Id) : -1,piece);
        };
        tree.MouseExited += () => Preview(-1,StoredItem.Empty);
        DialogLayout.BindReportRows(tree,(row,button) =>
        {
            int index = row.GetMetadata(0).AsInt32();
            var piece = bag.At(index);
            if (button == MouseButton.Right)
                BattleDetail.Item(tree.GetWindow(),chrome,OfficerData,piece.Id,world.ItemSlot(piece.Id) < 2 ? piece.Level : null,piece.Experience);
            else if (officer != null && scene.Wear(officer.Id,index))
            {
                board.PlaySound(9);
                Refresh();
            }
        });
        Refresh();
        return ShowReport(layout);
    }
}
