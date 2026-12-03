using System;
using System.Buffers.Binary;
using System.IO;
using Godot;

namespace Wagang.Desktop;

internal static class OriginalArt
{
    // Win32 RT_BITMAP contains a DIB without a BMP file header.
    internal static Texture2D? Bitmap(byte[]? dib, bool keyBlack = false, bool keyIndexZero = false)
    {
        if (dib == null) return null;
        int Word(int p) => BinaryPrimitives.ReadUInt16LittleEndian(dib.AsSpan(p));
        int Dword(int p) => BinaryPrimitives.ReadInt32LittleEndian(dib.AsSpan(p));
        if (dib.Length < 40 || Dword(0) < 40 || Dword(0) > dib.Length || Dword(16) != 0)
            throw new InvalidDataException("无法读取原版位图头。");
        int w = Dword(4), h = Dword(8), bits = Word(14);
        if (w <= 0 || w > 8192 || h == 0 || Math.Abs((long)h) > 8192 || bits is not (1 or 4 or 8 or 24 or 32))
            throw new InvalidDataException("原版位图尺寸或色深异常。");
        int height = Math.Abs(h);
        int colors = bits > 8 ? 0 : Dword(32) == 0 ? 1 << bits : Dword(32);
        int palette = Dword(0), pixels = checked(palette + 4 * colors), stride = (w * bits + 31) / 32 * 4;
        if (colors < 0 || pixels < palette || (long)pixels + stride * height > dib.Length)
            throw new InvalidDataException("原版位图缺少像素数据。");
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
