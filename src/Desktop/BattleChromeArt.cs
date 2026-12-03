using System;
using System.IO;
using System.Collections.Generic;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Desktop;

// Sources are in the active battle palette (B,R,G), including Xixi's opaque index zero.
internal sealed class BattleChromeArt
{
    internal static int TextWidth(string text)
    {
        int width = 0;
        foreach (char ch in text) width += ch < 128 ? 8 : 16;
        return width;
    }

    internal void DrawCells(CanvasItem ink,Font font,ReadOnlySpan<char> text,Vector2 top,Color color,Color? outline = null)
    {
        var baseline = new Vector2(0,Mathf.Round(font.GetAscent(16)));
        foreach (char ch in text)
        {
            if (ch is >= '0' and <= '9')
            {
                var region = new Rect2((ch-'0')*8,0,8,16);
                var rect = new Rect2(top,new(8,16));
                if (outline is {} edge)
                    for (int y=-1;y<=1;y++)
                        for (int x=-1;x<=1;x++)
                            if (x != 0 || y != 0)
                                ink.DrawTextureRectRegion(DialogueDigits,new(rect.Position+new Vector2(x,y),rect.Size),region,edge);
                ink.DrawTextureRectRegion(DialogueDigits,rect,region,color);
            }
            else if (ch != ' ')
            {
                if (outline is {} edge)
                    ink.DrawCharOutline(font,top+baseline,ch.ToString(),16,2,edge);
                ink.DrawChar(font,top+baseline,ch.ToString(),16,color);
            }
            top.X += ch < 128 ? 8 : 16;
        }
    }

    public Texture2D? Toolbar { get; }
    public Texture2D? TownToolbar { get; }
    public Texture2D TitleBand { get; }
    public Texture2D ProgressBand { get; }
    public Texture2D Miniature { get; }
    public Texture2D LeftDialogueTail { get; }
    public Texture2D RightDialogueTail { get; }
    public Texture2D TownSpeakerLeft { get; }
    public Texture2D TownSpeakerRight { get; }
    public Texture2D DialogueDigits { get; }
    public Texture2D? ApplicationIcon { get; }
    public Texture2D UnitBackdrop { get; }
    public Texture2D ChoiceLeft { get; }
    public Texture2D ChoiceRight { get; }
    public Texture2D[] Bars { get; } = new Texture2D[6];
    public Texture2D[,] Elements { get; } = new Texture2D[4,2];
    public NativeResources Engine { get; }
    public byte[] Families { get; }
    private readonly string directory;
    private readonly byte[] palette;
    private readonly AtlasTexture[][] weather = new AtlasTexture[5][];

    public BattleChromeArt(string directory, BattleSession battle)
    {
        this.directory = directory;
        int map = battle.Opening.MapId;
        palette = StoredArchive.ReadEntry(Path.Combine(directory,"Fei.WA"),map,768);
        if (palette.Length != 768) throw new InvalidDataException("战场色表尺寸有误。");
        Engine = new NativeResources(Path.Combine(directory, "wagan.wa"));
        // The main and SmallMap window classes both register RT_GROUP_ICON 137.
        var iconGroup = Engine.Read(14,137);
        if (iconGroup is { Length: >= 20 })
        {
            int icon = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(iconGroup.AsSpan(18));
            ApplicationIcon = OriginalArt.Bitmap(Engine.Read(3,icon),icon:true);
        }
        DialogueDigits = ReadDialogueDigits(Engine);
        Toolbar = OriginalArt.Bitmap(Engine.Read(2,302));
        TownToolbar = OriginalArt.Bitmap(Engine.Read(2,106));
        Families = StoredArchive.ReadEntry(Path.Combine(directory,"data.wa"),4,27*60);
        if (Families.Length != 27*60) throw new InvalidDataException("兵种地形表尺寸有误。");
        byte[] kao = File.ReadAllBytes(Path.Combine(directory,"Kao.wa"));
        if (kao.Length < 0x1b550 + 144) throw new InvalidDataException("战场状态栏底纹不完整。");
        LeftDialogueTail = BattleBoard.AtlasTile(kao,palette,0x198c0,16);
        RightDialogueTail = BattleBoard.AtlasTile(kao,palette,0x199c0,16);
        TownSpeakerLeft = BattleBoard.AtlasTile(kao,palette,0xa80,24);
        TownSpeakerRight = BattleBoard.AtlasTile(kao,palette,0x840,24);
        UnitBackdrop = Indexed(kao.AsSpan(0x18dc0,48*48),48,48);
        ChoiceLeft = BattleBoard.AtlasTile(kao,palette,0x19ac0,16,64);
        ChoiceRight = BattleBoard.AtlasTile(kao,palette,0x19ec0,16,64);
        for (int i=0;i<Bars.Length;i++) Bars[i] = Indexed(kao.AsSpan(i*64,64),8,8);
        var gray = (byte[])palette.Clone();
        for (int i=0;i<256;i++)
        {
            int p = i*3;
            int tone = ((palette[p]>>4)+(palette[p+1]>>4)+(palette[p+2]>>4))/3;
            int match = BattleEffects.MatchPalette(palette,tone,tone,tone);
            Array.Copy(palette,match*3,gray,p,3);
        }
        for (int i=0;i<4;i++)
        {
            Elements[i,0] = BattleBoard.AtlasTile(kao,gray,0x1a5c0+i*256,16);
            Elements[i,1] = BattleBoard.AtlasTile(kao,palette,0x1a5c0+i*256,16);
        }
        TitleBand = Indexed(kao.AsSpan(0x1b4c0,144),8,18);
        ProgressBand = Indexed(kao.AsSpan(0x1b550,144),8,18);
        int width = battle.Map.Columns * 6, height = battle.Map.Rows * 6;
        byte[] small = StoredArchive.ReadEntry(Path.Combine(directory,"Xixi.wa"),map,width*height+2);
        // The shipped map zero is missing its final index.
        if (map == 0 && small.Length == width*height-1) Array.Resize(ref small,width*height);
        if (small.Length < width*height) throw new InvalidDataException("战场缩小图数据不完整。");
        Miniature = Indexed(small,width,height);
    }

    private readonly Dictionary<int,DialogTemplate> templates = [];
    public DialogLayout Layout(int id,bool decorate = true)
    {
        if (!templates.TryGetValue(id,out var template))
            templates[id] = template = new DialogTemplate(Engine.Read(5,id) ??
                throw new InvalidDataException($"原版缺少对话框 {id}。"));
        var layout = new DialogLayout(template,decorate);
        if (decorate)
        foreach (var item in template.Items)
        {
            if (item.Class != "#130" || item.Caption != "#137") continue;
            layout.Place(item.Rect,new TextureRect { Texture = ApplicationIcon,MouseFilter = Control.MouseFilterEnum.Ignore,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,StretchMode = TextureRect.StretchModeEnum.KeepCentered });
        }
        return layout;
    }

    private readonly Dictionary<int,Texture2D> sortieArt = [];
    public Texture2D SortieArt(OfficerRecords records,int id,int width,int height)
    {
        if (!sortieArt.TryGetValue(id,out var texture))
            sortieArt[id] = texture = Indexed(records.Indexed("Qusi.wa",id,width*height+2),width,height);
        return texture;
    }

    public Texture2D SortieMap(OfficerRecords records,ScriptWorld world,int mapId)
    {
        byte[] grid = records.Indexed("Yun.wa",mapId,85*85+2);
        int w = grid[0]/3,h = grid[1]/3;
        if (w == 0 || h == 0 || grid.Length < 2+w*h) throw new InvalidDataException("出战位置地图尺寸有误。");
        byte[] terrain = records.Indexed("Qusi.wa",14,4322);
        byte[][] digits = [records.Indexed("Qusi.wa",12,2306),records.Indexed("Qusi.wa",13,2306)];
        byte[] output = new byte[w*h*144];
        void Tile(byte[] source,int tile,int x,int y,bool transparent)
        {
            int offset = tile*144;
            if (x >= w || y >= h || offset+144 > source.Length) return;
            for (int row=0;row<12;row++)
            for (int col=0;col<12;col++)
            {
                byte index = source[offset+12*row+col];
                if (!transparent || index != 0) output[(y*12+row)*w*12+x*12+col] = index;
            }
        }
        for (int y=0;y<h;y++)
        for (int x=0;x<w;x++) Tile(terrain,grid[2+y*w+x],x,y,false);
        for (int i=0;i<15;i++)
        {
            int at = 0x55e9d8+i*3;
            uint position = world.Memory.Read(at);
            int x = (byte)position;
            if (x == 255) break;
            Tile(digits[(byte)(position>>16) == 0 ? 0 : 1],i,x,(byte)(position>>8),true);
        }
        return Indexed(output,w*12,h*12);
    }

    public Texture2D WeatherFrame(int kind, int frame)
    {
        if (weather[kind] == null)
        {
            using var stream = File.OpenRead(Path.Combine(directory,"Xthree.wa"));
            var indices = StoredArchive.ReadEntry(stream,"Xthree.wa",kind,216*200,true);
            if (indices.Length != 216*200) throw new InvalidDataException("天气面板图像尺寸有误。");
            var sheet = Indexed(indices,216,200);
            var frames = new AtlasTexture[4];
            for (int i=0; i<4; i++)
                frames[i] = new AtlasTexture { Atlas = sheet, Region = new Rect2(0,i*50,216,50) };
            weather[kind] = frames;
        }
        return weather[kind][frame];
    }

    private readonly Dictionary<int,Texture2D> masks = [];
    public Texture2D Dither(int index)
    {
        if (masks.TryGetValue(index,out var mask)) return mask;
        using var tile = Image.CreateEmpty(2,2,false,Image.Format.Rgba8);
        tile.Fill(Colors.Transparent);
        tile.SetPixel(0,0,PaletteColor(index));
        tile.SetPixel(1,1,PaletteColor(index));
        return masks[index] = ImageTexture.CreateFromImage(tile);
    }

    public void DrawTiledPanel(CanvasItem canvas,Rect2 box)
    {
        canvas.DrawTextureRect(UnitBackdrop,box,true);
        for (int i=0;i<3;i++)
        {
            var shade = PaletteColor(0x83+i*2);
            canvas.DrawLine(new(box.Position.X+i,box.End.Y+i),new(box.End.X,box.End.Y+i),shade);
            canvas.DrawLine(new(box.End.X+i,box.Position.Y+i),box.End+new Vector2(i,2),shade);
        }
        canvas.DrawPolyline([box.Position+new Vector2(-1,box.Size.Y),box.Position-Vector2.One,
            box.Position+new Vector2(box.Size.X,-1)],PaletteColor(0x80));
    }

    public Color PaletteColor(int index)
    {
        int p=index*3;
        return Color.Color8(palette[p+1],palette[p+2],palette[p]);
    }

    private static Texture2D ReadDialogueDigits(NativeResources engine)
    {
        using var image = Image.CreateEmpty(80,16,false,Image.Format.Rgba8);
        image.Fill(Colors.Transparent);
        for (int digit=0;digit<10;digit++)
        for (int y=0;y<16;y++)
        {
            int row = engine.ByteAt(0x48b2a8+digit*16+y);
            for (int x=0;x<8;x++)
                if ((row & (0x80 >> x)) != 0) image.SetPixel(digit*8+x,y,Colors.White);
        }
        return ImageTexture.CreateFromImage(image);
    }

    private Texture2D Indexed(ReadOnlySpan<byte> source, int width, int height)
    {
        var rgb = new byte[width*height*3];
        for(int i=0; i<width*height; i++)
        {
            int p=source[i]*3;
            rgb[i*3] = palette[p+1];
            rgb[i*3+1] = palette[p+2];
            rgb[i*3+2] = palette[p];
        }
        using var image = Image.CreateFromData(width,height,false,Image.Format.Rgb8,rgb);
        return ImageTexture.CreateFromImage(image);
    }
}
