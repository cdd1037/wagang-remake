using System;
using System.Collections.Generic;
using System.IO;

namespace Wagang.Original;

internal sealed class StoryGraphics(string directory)
{
    internal const int Width = 640, Height = 400;

    private byte[] Entry(string name,int id,int limit,int offset = 0)
    {
        using var file = File.OpenRead(OriginalFiles.Resolve(directory,name));
        return StoredArchive.ReadEntry(file,name,id,limit,true,offset);
    }

    // The original installs colours 10..245 and uses the Windows static colours at both ends.
    private static byte[] DisplayPalette(byte[] palette)
    {
        if (palette.Length < 246*3) throw new InvalidDataException("剧情色表不完整。");
        Array.Resize(ref palette,768);
        int[] system = [0x000000,0x800000,0x008000,0x808000,0x000080,0x800080,0x008080,0xc0c0c0,0xc0dcc0,0xa6caf0,
            0xfffbf0,0xa0a0a4,0x808080,0xff0000,0x00ff00,0xffff00,0x0000ff,0xff00ff,0x00ffff,0xffffff];
        for (int i = 0; i < system.Length; i++)
        {
            int p = (i < 10 ? i : i+236)*3, rgb = system[i];
            palette[p] = (byte)rgb;
            palette[p+1] = (byte)(rgb>>16);
            palette[p+2] = (byte)(rgb>>8);
        }
        return palette;
    }

    public byte[] FigurePalette() => DisplayPalette(Entry("Fei.WA",0,768));
    public byte[] Title(int variant) =>
        ScreenPixels(Entry("GHAI.WA",variant == 0 ? 0 : variant+12,256002),DisplayPalette(Entry("DeDe.WA",0,768)),false);

    public byte[] Screen(int id)
    {
        int palette = id switch { 4 => 0, 6 => 1, 7 => 2, _ => throw new ArgumentOutOfRangeException(nameof(id)) };
        return ScreenPixels(Entry("GHAI.WA",id,256002),DisplayPalette(Entry("DeDe.WA",palette,768)),false);
    }

    public byte[] Background(int id)
    {
        byte[] map = Entry("Giji.WA",id,256002);
        var palette = DisplayPalette(Entry("Niuqun.wa",id,768));
        return ScreenPixels(map,palette,id >= 40 && id != 114);
    }

    private static byte[] ScreenPixels(byte[] map,byte[] palette,bool tiled)
    {
        if (map.Length < Width*Height) throw new InvalidDataException("剧情底图不完整。");
        byte[] rgb = new byte[Width*Height*3];
        for (int y = 0; y < Height; y++)
        for (int x = 0; x < Width; x++)
        {
            int tile = (y/8*(Width/8)+x/8)*64+(y%8)*8+x%8;
            int source = map[tiled ? tile : y*Width+x]*3, dest = (y*Width+x)*3;
            rgb[dest] = palette[source+1];
            rgb[dest+1] = palette[source+2];
            rgb[dest+2] = palette[source];
        }
        return rgb;
    }

    public byte[]? DialogPattern(int skin) => DialogPattern(skin,[240]);

    public byte[]? DialogPattern(int skin,ReadOnlySpan<byte> channels)
    {
        if (skin >= 4) return null;
        byte[] pixels = Entry("GHAI.WA", 8 + skin, 48 * 48);
        byte[] palette = Entry("DeDe.WA", 0, 768);
        int Sum(int i) => palette[3*i] + palette[3*i+1] + palette[3*i+2];
        int reference = Sum(22);
        if (reference == 0) return null;
        var result = new byte[pixels.Length*channels.Length];
        for (int i=0;i<pixels.Length;i++)
        {
            int shade = Sum(pixels[i]);
            for (int c=0;c<channels.Length;c++)
                result[i*channels.Length+c] = (byte)Math.Min(255,channels[c]*shade/reference);
        }
        return result;
    }

    private byte[]? portraitPalette;

    public byte[] Portrait(int face)
    {
        portraitPalette ??= DisplayPalette(Entry("DeDe.WA",0,768));
        var indices = Entry("Nao.wa",face,64*80+2);
        if (indices.Length < 64*80) throw new InvalidDataException("剧情头像不完整。");
        var rgb = new byte[64*80*3];
        for (int i = 0; i < 64*80; i++)
        {
            int color = indices[i]*3;
            rgb[i*3] = portraitPalette[color+1];
            rgb[i*3+1] = portraitPalette[color+2];
            rgb[i*3+2] = portraitPalette[color];
        }
        return rgb;
    }

    public byte[] Figure(int id,bool back) => Entry("yueyue.wa",2*id+(back ? 1 : 0),48*64*20+2,0x500);

    public StoryGrid Grid(int id) => new(Entry("Buha.wa",id,20016));
}

internal sealed class StoryGrid
{
    private readonly bool[] fits = new bool[100*100];
    private static readonly (int X,int Y)[] Directions = [(0,-1),(1,0),(0,1),(-1,0)];

    public StoryGrid(byte[] mask)
    {
        if (mask.Length != 20016) throw new InvalidDataException("剧情地图通行表不完整。");
        for (int y = 2; y < 100; y++)
        for (int x = 0; x <= 97; x++)
        {
            bool clear = true;
            for (int row = y-2; row <= y && clear; row++)
            for (int col = x; col < x+3; col++)
                if (mask[17+2*(row*100+col)] == 0xf0) { clear = false; break; }
            fits[y*100+x] = clear;
        }
    }

    public List<int>? Route(int x,int y,int tx,int ty)
    {
        if (x == tx && y == ty) return [];
        bool Inside(int cx,int cy) => cx is >= 0 and <= 97 && cy is >= 4 and < 100;
        if (!Inside(x,y) || (uint)tx >= 100 || (uint)ty >= 100) return null;
        int start = y*100+x, goal = ty*100+tx;
        int[] dist = new int[fits.Length];
        Array.Fill(dist,-1);
        var queue = new Queue<int>();
        // The scripted goal seeds the field even when the actor cannot stand on it.
        queue.Enqueue(goal);
        dist[goal] = 0;
        while (dist[start] < 0 && queue.TryDequeue(out int cell))
        {
            foreach (var (dx,dy) in Directions)
            {
                int nx = cell%100+dx, ny = cell/100+dy, index = ny*100+nx;
                if (!Inside(nx,ny) || dist[index] >= 0 || (index != start && !fits[index])) continue;
                dist[index] = dist[cell]+1;
                queue.Enqueue(index);
            }
        }
        if (dist[start] < 0) return null;
        int distance = dist[start];
        var path = new List<int>(distance);
        int facing = Math.Abs(tx-x) >= Math.Abs(ty-y) ? (tx > x ? 1 : 3) : (ty > y ? 2 : 0);
        for (int remaining = distance; remaining > 0; remaining--)
        {
            int direction = -1;
            for (int i = 0; i < 4; i++)
            {
                int dir = (facing+i)&3;
                var (dx,dy) = Directions[dir];
                int nx = x+dx, ny = y+dy, index = ny*100+nx;
                if (!Inside(nx,ny) || !fits[index] || dist[index] != remaining-1) continue;
                x = nx;
                y = ny;
                direction = dir;
                break;
            }
            if (direction < 0) break;
            facing = direction;
            path.Add(direction);
        }
        return path;
    }
}
