using System;
using System.Buffers.Binary;
using System.IO;
using Godot;
using Wagang.Original;

namespace Wagang.Game;

internal static class OriginalArt
{
    internal static Texture2D Indexed(ReadOnlySpan<byte> source,ReadOnlySpan<byte> palette,int width,int height,bool keyIndexZero)
    {
        int count = checked(width * height);
        if (source.Length < count) throw new InvalidDataException("原版索引图像长度不足。");
        byte[] pixels = IndexedPixels.Decode(source[..count],palette,keyIndexZero);
        var format = keyIndexZero ? Image.Format.Rgba8 : Image.Format.Rgb8;
        using var image = Image.CreateFromData(width,height,false,format,pixels);
        return ImageTexture.CreateFromImage(image);
    }

    internal static Texture2D AtlasTile(ReadOnlyMemory<byte> atlas,ReadOnlyMemory<byte> palette,int offset,
        int size = BattleMap.TileSize,int? height = null) =>
        Indexed(atlas.Span[offset..],palette.Span,size,height ?? size,keyIndexZero:true);

    // These RT_CURSOR images have a (0,0) hotspot and two bottom-up 32x32 monochrome masks.
    internal static Image MouseCursor(byte[]? data)
    {
        if (data is not { Length:308 } || BinaryPrimitives.ReadUInt32LittleEndian(data) != 0 ||
            BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(4)) != 40 ||
            BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(8)) != 32 ||
            BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(12)) != 64 ||
            BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(18)) != 1)
            throw new InvalidDataException("原版鼠标指针格式异常。");
        var image = Image.CreateEmpty(32,32,false,Image.Format.Rgba8);
        for (int y=0;y<32;y++)
        for (int x=0;x<32;x++)
        {
            int offset = (31-y)*4+x/8, bit = 0x80 >> (x%8);
            bool clear = (data[180+offset] & bit) != 0;
            bool white = (data[52+offset] & bit) != 0;
            image.SetPixel(x,y,clear ? Colors.Transparent : white ? Colors.White : Colors.Black);
        }
        return image;
    }

    // Win32 RT_BITMAP contains a DIB without a BMP file header.
    internal static Texture2D? Bitmap(byte[]? dib, bool keyBlack = false, bool keyIndexZero = false, bool icon = false)
    {
        if (dib == null) return null;
        int Word(int p) => BinaryPrimitives.ReadUInt16LittleEndian(dib.AsSpan(p));
        int Dword(int p) => BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(p));
        if (dib.Length < 40 || Dword(0) < 40 || Dword(0) > dib.Length || Dword(16) != 0)
            throw new InvalidDataException("无法读取原版位图头。");
        int w = Dword(4), h = Dword(8), bits = Word(14);
        if (w <= 0 || w > 8192 || h == 0 || Math.Abs((long)h) > 8192 || bits is not (1 or 4 or 8 or 24 or 32))
            throw new InvalidDataException("原版位图尺寸或色深异常。");
        int height = Math.Abs(h)/(icon ? 2 : 1);
        int colors = bits > 8 ? 0 : Dword(32) == 0 ? 1 << bits : Dword(32);
        int palette = Dword(0), pixels = checked(palette + 4 * colors), stride = (w * bits + 31) / 32 * 4;
        if (colors < 0 || pixels < palette || (long)pixels + stride * height > dib.Length)
            throw new InvalidDataException("原版位图缺少像素数据。");
        int mask = pixels+stride*height, maskStride = ((w+31)/32)*4;
        if (icon && (long)mask + maskStride*height > dib.Length) throw new InvalidDataException("原版图标缺少掩码。");
        var rgba = new byte[w * height * 4];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < w; x++)
        {
            int row = pixels + (h < 0 ? y : height - 1 - y) * stride;
            int src;
            bool transparent = false;
            if (bits <= 8)
            {
                int bit = x * bits;
                int index = (dib[row + bit / 8] >> (8 - bits - bit % 8)) & ((1 << bits) - 1);
                if (index >= colors) throw new InvalidDataException("位图的颜色索引越界。");
                src = palette + index * 4;
                transparent = keyIndexZero && index == 0;
            }
            else src = row + x * (bits / 8);
            if (icon) transparent = (dib[mask+(height-y-1)*maskStride+x/8] & (0x80>>(x%8))) != 0;
            int dest = (y * w + x) * 4;
            rgba[dest] = dib[src + 2];
            rgba[dest + 1] = dib[src + 1];
            rgba[dest + 2] = dib[src];
            rgba[dest + 3] = transparent || (keyBlack && (dib[src] | dib[src+1] | dib[src+2]) == 0) ? (byte)0 : (byte)255;
        }
        using var image = Image.CreateFromData(w, height, false, Image.Format.Rgba8, rgba);
        return ImageTexture.CreateFromImage(image);
    }
}
