using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Desktop;

internal static class BattleDetail
{
    public static void Item(Window owner,OfficerRecords records,int id)
    {
        int price = records.Price(id);
        var dialog = Open(owner,"道具情报",out var body);
        var icon = OriginalArt.Bitmap(records.ItemIcons.Read(2,101 + records.ItemIcon(id)*2),keyIndexZero:true);
        NameRow(body,icon,records.ItemName(id));
        body.AddChild(new Label { Text = price < 0 ? "价格　---" : $"价格　{price}" });
        Description(body,records.Text(id));
        dialog.PopupCentered();
    }

    public static void Strategy(Window owner,OfficerRecords records,BattleStrategy spell, int map)
    {
        var dialog = Open(owner,"策略情报",out var body);
        var icon = OriginalArt.Bitmap(records.StrategyIcons.Read(2,101 + spell.Icon*2),keyIndexZero:true);
        NameRow(body,icon,spell.Name);
        body.AddChild(new Label { Text = $"{spell.EffectName}　　 MP 消耗　{spell.Mp}" });
        var ranges = new HBoxContainer();
        body.AddChild(ranges);
        Diagram(ranges,"可选范围",records,"Jiqi.wa",spell.Range,map);
        Diagram(ranges,"影响范围",records,"Drink.wa",spell.Area,map);
        Description(body,records.Text(150+spell.Id));
        dialog.PopupCentered();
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

    private static void Diagram(Control parent,string name,OfficerRecords records,string file,int index,int map)
    {
        var column = new VBoxContainer();
        parent.AddChild(column);
        column.AddChild(new Label { Text = name });
        column.AddChild(new TextureRect { Texture = DiagramTexture(records,file,index,map) });
    }

    private static void NameRow(Control parent,Texture2D? icon,string name)
    {
        var row = new HBoxContainer();
        parent.AddChild(row);
        if (icon != null) row.AddChild(new TextureRect {Texture = icon});
        row.AddChild(new Label {Text = name});
    }

    private static void Description(Control parent,string text) =>
        parent.AddChild(new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart });

    private static AcceptDialog Open(Window owner,string title,out VBoxContainer body)
    {
        var dialog = new AcceptDialog { Title = title, OkButtonText = "确定", Transient = true, Exclusive = true };
        body = new VBoxContainer { CustomMinimumSize = new Vector2(285,0) };
        dialog.AddChild(body);
        owner.AddChild(dialog);
        dialog.Confirmed += dialog.QueueFree;
        dialog.Canceled += dialog.QueueFree;
        return dialog;
    }
}
