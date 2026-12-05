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
        layout.Picture(1045,OriginalArt.Bitmap(records.ItemIcons.Read(2,101+records.ItemIcon(id)*2),keyIndexZero:true));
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

    public static void Strategy(Window owner,BattleChromeArt art,OfficerRecords records,BattleStrategy spell,CampaignSession battle)
    {
        var layout = art.Layout(285);
        var dialog = Open(owner,layout,"策略情报");
        layout.Picture(1318,OriginalArt.Bitmap(records.StrategyIcons.Read(2,101+spell.Icon*2),keyIndexZero:true));
        layout.Text(1314,spell.Name);
        layout.Text(1023,spell.EffectName);
        layout.Text(1010,battle.BaseStrategyCost(spell).ToString(),align:HorizontalAlignment.Right);
        int map = battle.Setup.MapId;
        layout.Picture(1319,DiagramTexture(records,"Jiqi.wa",spell.Range,map));
        layout.Picture(1320,DiagramTexture(records,"Drink.wa",spell.Area,map));
        layout.Frame(layout.Bounds(1317));
        layout.Text(1317,records.Text(150+spell.Id),true);
        dialog.PopupCenteredOnOwner();
    }

    internal static Texture2D DiagramTexture(OfficerRecords records,string file,int index,int map)
    {
        var pixels = records.Indexed(file,index,64*64+2);
        var palette = records.Indexed("Fei.WA",map,768);
        var rgb = new byte[64*64*3];
        for (int i = 0; i < rgb.Length / 3; i++)
        {
            int p = pixels[i]*3;
            rgb[3*i]=palette[p+1]; rgb[3*i+1]=palette[p+2]; rgb[3*i+2]=palette[p];
        }
        using var image = Image.CreateFromData(64,64,false,Image.Format.Rgb8,rgb);
        return ImageTexture.CreateFromImage(image);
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
