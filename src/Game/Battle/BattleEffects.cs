using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using Godot;
using Wagang.Original;

namespace Wagang.Game;

internal sealed class BattleEffects(string directory, byte[] palette)
{
    internal sealed record Frame(Texture2D Image, Texture2D? Mask, byte P2, byte P3, byte Control,bool OwnPalette);
    internal sealed record Animation(double Delay, int Sound, Frame[] Frames);
    private readonly Dictionary<int, Animation> animations = [];
    private readonly Dictionary<int, Texture2D> items = [];
    public readonly NativeResources Engine = new(OriginalFiles.Resolve(directory, "wagan.wa"));
    private readonly byte[] lookupRgb = MakeLookup(palette);
    public Texture2D Lookup => field ??= LookupTexture(lookupRgb);

    private byte[] Entry(string name, int id, int limit)
    {
        using var file = File.OpenRead(OriginalFiles.Resolve(directory, name));
        return StoredArchive.ReadEntry(file, name, id, limit, true);
    }

    public Texture2D DuelBackdrop(int id) => Picture(Entry("GHAI.WA",id,624*384+2),624,384);

    public Texture2D Item(int id)
    {
        if (!items.TryGetValue(id, out var texture))
            items[id] = texture = Picture(Entry("Yoyo.wa", id, 1026),32,32);
        return texture;
    }

    private Texture2D Picture(ReadOnlySpan<byte> indices, int width, int height,byte[]? colors = null)
    {
        colors ??= palette;
        int count = width * height;
        if (indices.Length < count) throw new InvalidDataException("原版索引图像长度不足。");
        byte[] pixels = new byte[count * 4];
        for (int i = 0; i < count; i++)
        {
            int p = indices[i] * 3;
            if (p == 0) continue;
            pixels[4*i] = colors[p+1];
            pixels[4*i+1] = colors[p+2];
            pixels[4*i+2] = colors[p];
            pixels[4*i+3] = 255;
        }
        using var img = Image.CreateFromData(width,height,false,Image.Format.Rgba8,pixels);
        return ImageTexture.CreateFromImage(img);
    }

    public Animation Get(int id)
    {
        if (animations.TryGetValue(id, out var cached)) return cached;
        string name = id >= 100 ? $"Mcall{id-100:D2}.wa" : $"Xben[{id}]";
        byte[] raw = id >= 100 ? File.ReadAllBytes(OriginalFiles.Resolve(directory,name)) : Entry("Xben.wa",id,4*1024*1024);
        int Word(int at) => BinaryPrimitives.ReadInt32LittleEndian(raw.AsSpan(at));
        if (raw.Length < 20) throw new InvalidDataException("Xben 演出头不完整。");
        int width = Word(8), height = Word(12), delay = Word(4);
        int records = raw[0], imageCount = raw[1], maskCount = raw[2];
        int offset = 20 + 20 * records;
        if (width <= 0 || height <= 0 || delay <= 0 || records == 0 || imageCount == 0 || raw[3] > 1 ||
            offset + (long)width * height * (imageCount + maskCount) + raw[3]*768L > raw.Length)
            throw new InvalidDataException($"{name} 的画面范围或调色板无效。");
        int count = width * height;
        var images = new Texture2D[imageCount];
        var masks = new Texture2D[maskCount];
        Texture2D[]? alternate = null;
        byte[]? ownPalette = null;
        if (raw[3] == 1)
        {
            ownPalette = raw.AsSpan(offset+count*(imageCount+maskCount),768).ToArray();
            for (int i = 0; i < ownPalette.Length; i++) ownPalette[i] = (byte)(ownPalette[i]*17);
            alternate = new Texture2D[imageCount];
        }
        for (int i=0; i<imageCount; i++, offset+=count)
        {
            images[i] = Picture(raw.AsSpan(offset,count),width,height);
            alternate?[i] = Picture(raw.AsSpan(offset,count),width,height,ownPalette);
        }
        for (int i=0; i<maskCount; i++, offset+=count)
        {
            using var img = Image.CreateFromData(width,height,false,Image.Format.L8,raw.AsSpan(offset,count).ToArray());
            masks[i] = ImageTexture.CreateFromImage(img);
        }
        var frames = new Frame[records];
        for (int i=0; i<records; i++)
        {
            int at = 20+i*20;
            bool masked = Word(at+4) != 0;
            byte image = raw[at], p2 = raw[at+2];
            if (image >= images.Length || (masked && p2 >= masks.Length))
                throw new InvalidDataException($"Xben 条目 {id} 引用的图层不存在。");
            bool own = alternate != null && raw[at+1] < 40;
            frames[i] = new(own ? alternate![image] : images[image],masked ? masks[p2] : null,p2,raw[at+3],raw[at+16],own);
        }
        return animations[id] = new(delay/1000.0,100+raw[16],frames);
    }

    // 0x42FB10 searches palette indices 10..245. Equal candidates replace the previous match.
    private static byte[] MakeLookup(byte[] palette)
    {
        byte[] pixels = new byte[256*16*3];
        for (int b=0; b<16; b++)
        for (int r=0; r<16; r++)
        for (int g=0; g<16; g++)
        {
            int best = MatchPalette(palette,b,r,g);
            int p=3*(b*256+r*16+g);
            if (best == 0) continue;
            pixels[p]=palette[3*best+1];
            pixels[p+1]=palette[3*best+2];
            pixels[p+2]=palette[3*best];
        }
        return pixels;
    }

    internal static int MatchPalette(byte[] palette,int b,int r,int g)
    {
        static int Dominant(int b, int r, int g) => b >= r && b >= g ? 0 : r >= g ? 1 : 2;
        int best = 0, bestMax = 16, bestSum = 46;
        for (int i=10; i<=245; i++)
        {
            int cb=palette[3*i]>>4, cr=palette[3*i+1]>>4, cg=palette[3*i+2]>>4;
            if (Dominant(cb,cr,cg) != Dominant(b,r,g)) continue;
            int db=Math.Abs(cb-b), dr=Math.Abs(cr-r), dg=Math.Abs(cg-g);
            int max=Math.Max(db,Math.Max(dr,dg)), sum=db+dr+dg;
            if (max > bestMax || sum > bestSum) continue;
            best=i;
            bestMax=max;
            bestSum=sum;
        }
        return best;
    }

    public void TintSprite(byte[] rgba, int tone)
    {
        // 0x43053E uses (15,15,4) for the critical flash; both first channels saturate.
        if (tone < 0)
        {
            ShiftSpritePalette(rgba,12,12,12);
            ShiftSpritePalette(rgba,15,15,-6);
        }
        else ShiftSpritePalette(rgba,tone,tone,tone);
    }

    public void ShiftSpritePalette(byte[] rgba, int red, int green, int blue)
    {
        for (int i=0; i<rgba.Length; i+=4)
        {
            if (rgba[i+3] == 0) continue;
            int r=Math.Clamp((rgba[i]>>4)+red,0,15);
            int g=Math.Clamp((rgba[i+1]>>4)+green,0,15);
            int b=Math.Clamp((rgba[i+2]>>4)+blue,0,15);
            int p=3*(b*256+r*16+g);
            rgba[i]=lookupRgb[p];
            rgba[i+1]=lookupRgb[p+1];
            rgba[i+2]=lookupRgb[p+2];
        }
    }

    private static Texture2D LookupTexture(byte[] pixels)
    {
        using var img = Image.CreateFromData(256,16,false,Image.Format.Rgb8,pixels);
        return ImageTexture.CreateFromImage(img);
    }
}
