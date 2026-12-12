using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

internal static class BattleDetail
{
    public static void Item(Window owner,BattleChromeArt art,OfficerRecords records,int id,int? level = null,int experience = 0)
    {
        var layout = art.Layout(167);
        var dialog = Open(owner,layout,"道具情报");
        int price = records.Price(id);
        layout.Text(1016,records.ItemName(id));
        layout.Picture(1045,art.EquipmentIcon(records,id));
        layout.Text(1023,records.ItemKind(id));
        layout.Text(1018,price < 0 ? "---" : price.ToString());
        layout.Text(1025,records.ItemPrimaryEffect(id,level ?? 1));
        layout.Text(1455,records.ItemSecondaryEffect(id,level ?? 1));
        if (level is int rank)
        {
            if (rank != 255)
            {
                layout.Text(1451,"Lv");
                layout.Text(1452,rank.ToString());
            }
            layout.Text(1453,"Exp");
            int maximum = 100+(records.IsTreasure(id) ? 50 : 0)+(rank == 9 ? 100 : 0);
            layout.Meter(art,1381,experience,maximum,5);
        }
        layout.Frame(layout.Bounds(1070));
        layout.Text(1070,records.Text(id),true);
        // Each column of static family names is enabled by its class equipment permission.
        for (int family=0;family<26;family++)
        {
            var item = layout.Item(1472+family);
            var label = layout.Text(item.Id,item.Caption,align:HorizontalAlignment.Center);
            if (!records.FamilyCanEquip(id,family))
                label.AddThemeColorOverride("font_color",Colors.Gray);
        }
        dialog.PopupCenteredOnOwner();
    }

    public static void Strategy(Window owner,BattleChromeArt art,OfficerRecords records,BattleStrategy spell,CampaignSession battle,
        int? requiredLevel = null)
    {
        var layout = art.Layout(285);
        var dialog = Open(owner,layout,requiredLevel is int level ? $"策略情报（未习得，需 {level} 级）" : "策略情报");
        layout.Picture(1318,OriginalArt.Bitmap(art.StrategyIcons.Read(2,101+spell.Icon*2),keyIndexZero:true));
        layout.Text(1314,spell.Name);
        layout.Text(1023,spell.EffectName);
        layout.Text(1010,battle.BaseStrategyCost(spell).ToString(),align:HorizontalAlignment.Right);
        layout.Picture(1319,art.DiagramTexture(records,"Jiqi.wa",spell.Range));
        layout.Picture(1320,art.DiagramTexture(records,"Drink.wa",spell.Area));
        layout.Frame(layout.Bounds(1317));
        layout.Text(1317,records.Text(150+spell.Id),true);
        dialog.PopupCenteredOnOwner();
    }

    private static Window Open(Window owner,DialogLayout layout,string title)
    {
        var dialog = new Window { Visible = false,Exclusive = true };
        owner.AddChild(dialog);
        layout.SetUpWindow(dialog,owner.Theme,title);
        void Close() { dialog.Hide(); dialog.QueueFree(); }
        layout.Button(2,Close);
        dialog.CloseRequested += Close;
        dialog.WindowInput += input => { if (input.IsActionPressed("ui_cancel")) { dialog.SetInputAsHandled(); Close(); } };
        return dialog;
    }
}
