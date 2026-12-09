using System;
using System.IO;
using System.Collections.Generic;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Game;

// Sources are in the active battle palette (B,R,G), including Xixi's opaque index zero.
internal sealed class BattleChromeArt
{
    // Godot's FreeType text renderer uses quarter-pixel units for outline radius.
    internal const int OnePixelOutline = 4;
    private const byte SceneWhiteChannel = 0xf0;
    internal static readonly Color SceneWhite = Color.Color8(SceneWhiteChannel,SceneWhiteChannel,SceneWhiteChannel);

    internal static int CellWidth(char ch) => ch < 128 ? 8 : 16;

    internal static int TextWidth(ReadOnlySpan<char> text)
    {
        int width = 0;
        foreach (char ch in text) width += CellWidth(ch);
        return width;
    }

    internal static ReadOnlySpan<char> FitText(ReadOnlySpan<char> text,int width)
    {
        for (int i=0;i<text.Length;i++)
        {
            width -= CellWidth(text[i]);
            if (width < 0) return text[..i];
        }
        return text;
    }

    private static void DrawCellLayer(CanvasItem ink,Font font,ReadOnlySpan<char> text,Vector2 top,Color color,bool outline,Texture2D? digits = null)
    {
        var baseline = new Vector2(0,Mathf.Round(font.GetAscent(16)));
        foreach (char ch in text)
        {
            if (digits != null && ch is >= '0' and <= '9')
            {
                var source = new Rect2((ch-'0')*8,0,8,16);
                void Digit(Vector2 offset) => ink.DrawTextureRectRegion(digits,new(top+offset,source.Size),source,color);
                if (outline)
                {
                    Digit(Vector2.Left); Digit(Vector2.Right); Digit(Vector2.Up); Digit(Vector2.Down);
                }
                else Digit(Vector2.Zero);
            }
            else if (ch != ' ')
            {
                string glyph = ch.ToString();
                Vector2 position = top+baseline;
                if (outline) ink.DrawCharOutline(font,position,glyph,16,OnePixelOutline,color);
                else ink.DrawChar(font,position,glyph,16,color);
            }
            top.X += CellWidth(ch);
        }
    }

    public Texture2D? RouteLeft { get; }
    public Texture2D? RouteRight { get; }
    public Texture2D TitleBand { get; }
    public Texture2D ProgressBand { get; }
    public Texture2D Miniature { get; }
    public Texture2D LeftDialogueTail { get; }
    public Texture2D RightDialogueTail { get; }
    public Texture2D TownSpeakerLeft { get; }
    public Texture2D TownSpeakerRight { get; }
    public Texture2D UnitBackdrop { get; }
    public Texture2D ChoiceLeft { get; }
    public Texture2D ChoiceRight { get; }
    private const int BarTileSize = 8;
    public Texture2D[] Bars { get; } = new Texture2D[6];
    private readonly byte[] barIndices;
    private readonly Dictionary<(int Tile,int Height),Texture2D> meterBars = [];
    public Texture2D[,] Elements { get; } = new Texture2D[4,2];
    private readonly Texture2D digits;
    private readonly InterfaceArt interfaceArt;
    public NativeResources Engine => interfaceArt.Engine;
    private readonly string directory;
    private readonly byte[] palette;
    private readonly AtlasTexture[][] weather = new AtlasTexture[5][];

    public BattleChromeArt(string directory, CampaignSession battle,InterfaceArt interfaceArt)
    {
        this.directory = directory;
        this.interfaceArt = interfaceArt;
        using (var masks = Image.CreateEmpty(80,16,false,Image.Format.Rgba8))
        {
            masks.Fill(Colors.Transparent);
            for (int digit=0; digit<10; digit++)
            for (int y=0; y<16; y++)
            {
                byte row = Engine.ByteAt(0x48b2a8+digit*16+y);
                for (int x=0; x<8; x++)
                    if ((row & (0x80>>x)) != 0) masks.SetPixel(digit*8+x,y,Colors.White);
            }
            digits = ImageTexture.CreateFromImage(masks);
        }
        int map = battle.Setup.MapId;
        palette = StoredArchive.ReadEntry(OriginalFiles.Resolve(directory,"Fei.WA"),map,768);
        if (palette.Length != 768) throw new InvalidDataException("战场色表尺寸有误。");
        RouteLeft = OriginalArt.Bitmap(Engine.Read(2,350),keyIndexZero:true);
        RouteRight = OriginalArt.Bitmap(Engine.Read(2,351),keyIndexZero:true);
        byte[] kao = File.ReadAllBytes(OriginalFiles.Resolve(directory,"Kao.wa"));
        if (kao.Length < 0x1b550 + 144) throw new InvalidDataException("战场状态栏底纹不完整。");
        // The original displays scene palette entry 0x12 at 4-bit channel precision.
        var dialoguePalette = (byte[])palette.Clone();
        dialoguePalette.AsSpan(0x12*3,3).Fill(SceneWhiteChannel);
        LeftDialogueTail = BattleBoard.AtlasTile(kao,dialoguePalette,0x198c0,16);
        RightDialogueTail = BattleBoard.AtlasTile(kao,dialoguePalette,0x199c0,16);
        TownSpeakerLeft = BattleBoard.AtlasTile(kao,palette,0xa80,24);
        TownSpeakerRight = BattleBoard.AtlasTile(kao,palette,0x840,24);
        UnitBackdrop = Indexed(kao.AsSpan(0x18dc0,48*48),48,48);
        ChoiceLeft = BattleBoard.AtlasTile(kao,dialoguePalette,0x19ac0,16,64);
        ChoiceRight = BattleBoard.AtlasTile(kao,dialoguePalette,0x19ec0,16,64);
        int barTileArea = BarTileSize*BarTileSize;
        barIndices = kao.AsSpan(0,Bars.Length*barTileArea).ToArray();
        for (int i=0;i<Bars.Length;i++)
            Bars[i] = Indexed(barIndices.AsSpan(i*barTileArea,barTileArea),BarTileSize,BarTileSize);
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
        byte[] small = StoredArchive.ReadEntry(OriginalFiles.Resolve(directory,"Xixi.wa"),map,width*height+2);
        // The shipped map zero is missing its final index.
        if (map == 0 && small.Length == width*height-1) Array.Resize(ref small,width*height);
        if (small.Length < width*height) throw new InvalidDataException("战场缩小图数据不完整。");
        Miniature = Indexed(small,width,height);
    }

    internal Texture2D MeterBarTexture(int tile,int height)
    {
        if (height == BarTileSize) return Bars[tile];
        var key = (tile,height);
        if (meterBars.TryGetValue(key,out var texture)) return texture;

        // Sample source rows at each logical pixel center with an explicit tie rule.
        // A 17-pixel meter lands exactly between the middle rows of the 8-pixel tile.
        var pixels = new byte[BarTileSize*height];
        int start = tile*BarTileSize*BarTileSize;
        for (int y=0;y<height;y++)
        {
            int row = (2*y+1)*BarTileSize/(2*height);
            barIndices.AsSpan(start+row*BarTileSize,BarTileSize).CopyTo(pixels.AsSpan(y*BarTileSize));
        }
        return meterBars[key] = Indexed(pixels,BarTileSize,height);
    }

    public DialogLayout Layout(int id,bool decorate = true) => interfaceArt.Layout(id,decorate);

    private readonly Dictionary<int,Texture2D?> equipmentIcons = [];
    internal Texture2D? EquipmentIcon(OfficerRecords records,int item)
    {
        int icon = records.ItemIcon(item);
        if (!equipmentIcons.TryGetValue(icon,out var texture))
            equipmentIcons[icon] = texture = OriginalArt.Bitmap(records.ItemIcons.Read(2,101+icon*2),keyIndexZero:true);
        return texture;
    }

    private readonly Dictionary<int,Texture2D> sortieArt = [];
    public Texture2D SortieArt(OfficerRecords records,int id,int width,int height)
    {
        if (!sortieArt.TryGetValue(id,out var texture))
            sortieArt[id] = texture = Indexed(records.Indexed("Qusi.wa",id,width*height+2),width,height,keyIndexZero:id is >= 0 and <= 2);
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
        Span<uint> positions = stackalloc uint[15];
        bool initialized = false;
        for (int i=0;i<positions.Length;i++)
        {
            // Byte 4 is the next record's X, including the FF terminator written by opcode 0x4B.
            positions[i] = world.Memory.Read(0x55e9d8+i*3);
            initialized |= positions[i] != 0;
        }
        for (int i=0;initialized && i<positions.Length;i++)
        {
            uint position = positions[i];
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
            using var stream = File.OpenRead(OriginalFiles.Resolve(directory,"Xthree.wa"));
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

    public void DrawFieldBorder(CanvasItem ink,Vector2 size)
    {
        for (int i=0;i<3;i++)
        {
            var edge = PaletteColor(0x1d+i);
            ink.DrawRect(new(0,size.Y-3+i,size.X,1),edge);
            ink.DrawRect(new(size.X-3+i,0,1,size.Y),edge);
        }
        ink.DrawRect(new(0,0,size.X-1,1),PaletteColor(0x18));
        ink.DrawRect(new(0,0,1,size.Y-1),PaletteColor(0x18));
    }

    internal Font SceneFont { get; } = new FontVariation
    {
        BaseFont = new SystemFont
        {
            FontNames = ["SimSun","宋体","Noto Serif CJK SC"],
            DisableEmbeddedBitmaps = true
        },
        VariationEmbolden = 0.8f
    };

    internal void DrawSceneText(CanvasItem ink,ReadOnlySpan<char> text,Vector2 top,Color color,Color? outline = null)
    {
        if (outline is {} edge) DrawCellLayer(ink,SceneFont,text,top,edge,outline:true);
        DrawCellLayer(ink,SceneFont,text,top,color,outline:false);
    }

    public void DrawBattleText(CanvasItem ink,string text,Vector2 top,int color = 0x12,int? edge = null)
    {
        if (edge.HasValue) DrawCellLayer(ink,SceneFont,text,top,PaletteColor(edge.Value),true,digits);
        DrawCellLayer(ink,SceneFont,text,top,PaletteColor(color),false,digits);
    }

    public Color PaletteColor(int index)
    {
        int p=index*3;
        return Color.Color8(palette[p+1],palette[p+2],palette[p]);
    }

    internal static int FactionColorIndex(int side) => side switch { 0 => 0x2a, 1 => 0xad, _ => 0xac };

    private Texture2D Indexed(ReadOnlySpan<byte> source,int width,int height,bool keyIndexZero = false)
    {
        int channels = keyIndexZero ? 4 : 3;
        var pixels = new byte[width*height*channels];
        for (int i=0;i<width*height;i++)
        {
            int index = source[i];
            if (keyIndexZero && index == 0) continue;
            int src = index*3, dst = i*channels;
            pixels[dst] = palette[src+1];
            pixels[dst+1] = palette[src+2];
            pixels[dst+2] = palette[src];
            if (keyIndexZero) pixels[dst+3] = 255;
        }
        using var image = Image.CreateFromData(width,height,false,keyIndexZero ? Image.Format.Rgba8 : Image.Format.Rgb8,pixels);
        return ImageTexture.CreateFromImage(image);
    }
}
