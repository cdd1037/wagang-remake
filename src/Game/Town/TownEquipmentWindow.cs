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
        var layout = chromeArt!.Layout(328,decorate:false);
        var body = TownDialogBody(layout);
        var columns = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        columns.AddThemeConstantOverride("separation",14);
        body.AddChild(columns);
        var warehouse = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        columns.AddChild(warehouse);
        var list = TownGoodsList(TownListGroup(warehouse,"仓库列表"),["名称","属性","Lv","Exp","效果","装备"],out var sortRows);
        var footer = new HBoxContainer();
        footer.AddThemeConstantOverride("separation",8);
        warehouse.AddChild(footer);
        var count = TownFooterNumber(footer,"仓库装备现存量",56);
        footer.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var close = TownDialogButton(footer,"结束");
        var panel = new TownOfficerPanel(this,columns,world,layout,scene.HasSortie ? world.SortiePlan() : null);

        void Refresh()
        {
            panel.Refresh();
            list.Clear();
            var root = list.CreateItem();
            foreach (var (index,piece) in bag.OccupiedSlots.OrderBy(row => row.Piece.Id))
            {
                int id = piece.Id;
                bool grows = world.ItemSlot(id) < 2;
                bool wearable = panel.Officer is {} officer && scene.CanWear(officer.Id,piece);
                var effect = OfficerData.ItemListEffect(id,grows ? piece.Level : null);
                var row = AddTownGoodsRow(root,id,[OfficerData.ItemName(id),OfficerData.ItemKind(id),
                    grows ? piece.Level.ToString() : "--",grows ? TownExperience(piece.Experience) : "--",
                    effect.Text,wearable ? "○" : "×"],
                    wearable ? null : Colors.DimGray,
                    [id,effect.Type,grows ? piece.Level : -1,grows ? piece.Experience : -1,effect.Value,wearable ? 1 : 0]);
                row.SetMetadata(0,index);
                if (!wearable) row.SetCustomColor(5,TownUnavailableInk);
            }
            sortRows();
            count.Text = $"{bag.Equipment.Count()}/{PartyInventory.Capacity}";
        }

        void TakeOff(int slot)
        {
            if (panel.Officer is not {} officer || !scene.TakeOff(officer.Id,slot)) return;
            board.PlaySoundIfIdle(1);
            Refresh();
        }

        panel.PersonChanged += Refresh;
        panel.TakeOff = TakeOff;
        panel.BindListPreview(list,row => bag.At(row.GetMetadata(0).AsInt32()),scene.CanWear);
        DialogLayout.BindReportRows(list,(row,button) =>
        {
            int index = row.GetMetadata(0).AsInt32();
            var piece = bag.At(index);
            if (button == MouseButton.Right)
                TownItemDetails(list.GetWindow(),world,piece);
            else if (panel.Officer is {} officer && scene.Wear(officer.Id,index))
            {
                board.PlaySound(9);
                Refresh();
            }
        });

        Refresh();
        return ShowReport(layout,closeButton:close);
    }

    private static string TownExperience(int experience) => experience == 255 ? "MAX" : experience.ToString();
}
