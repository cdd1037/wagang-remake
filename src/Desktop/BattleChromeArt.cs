using System;
using System.IO;
using Godot;
using Wagang.Original;
using Wagang.Rules;

namespace Wagang.Desktop;

// Sources are in the active battle palette (B,R,G), including Xixi's opaque index zero.
internal sealed class BattleChromeArt
{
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
        TitleBand = Indexed(kao.AsSpan(0x1b4c0,144),8,18);
        ProgressBand = Indexed(kao.AsSpan(0x1b550,144),8,18);
        int width = battle.Map.Columns * 6, height = battle.Map.Rows * 6;
        byte[] small = StoredArchive.ReadEntry(Path.Combine(directory,"Xixi.wa"),map,width*height+2);
        // The shipped map zero is missing its final index.
        if (map == 0 && small.Length == width*height-1) Array.Resize(ref small,width*height);
        if (small.Length < width*height) throw new InvalidDataException("战场缩小图数据不完整。");
        Miniature = Indexed(small,width,height);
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
