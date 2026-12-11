using System;

namespace Wagang.Original;

internal static class IndexedPixels
{
    // Original colour tables store each entry in blue, red, green order.
    internal static byte[] Decode(ReadOnlySpan<byte> indices,ReadOnlySpan<byte> palette,bool transparentZero)
    {
        int channels = transparentZero ? 4 : 3;
        var pixels = new byte[checked(indices.Length * channels)];
        DecodeInto(indices,palette,pixels,channels,skipZero:transparentZero);
        return pixels;
    }

    // Tile maps draw index zero as black, including the two missing pixels at the end of HM00.
    internal static byte[] DecodeTiles(ReadOnlySpan<byte> indices,ReadOnlySpan<byte> palette,int columns,int rows,int tileSize)
    {
        int width = columns * tileSize;
        var rgb = new byte[checked(width * rows * tileSize * 3)];
        for (int tile = 0; tile < columns * rows; tile++)
        {
            int left = tile % columns * tileSize, top = tile / columns * tileSize;
            for (int row = 0; row < tileSize; row++)
            {
                int source = (tile * tileSize + row) * tileSize;
                int dest = ((top + row) * width + left) * 3;
                DecodeInto(indices.Slice(source,tileSize),palette,rgb.AsSpan(dest,tileSize*3),3,skipZero:true);
            }
        }
        return rgb;
    }

    private static void DecodeInto(ReadOnlySpan<byte> indices,ReadOnlySpan<byte> palette,Span<byte> pixels,int channels,bool skipZero)
    {
        for (int i = 0; i < indices.Length; i++)
        {
            int index = indices[i];
            if (skipZero && index == 0) continue;
            int source = index * 3, dest = i * channels;
            pixels[dest] = palette[source+1];
            pixels[dest+1] = palette[source+2];
            pixels[dest+2] = palette[source];
            if (channels == 4) pixels[dest+3] = 255;
        }
    }
}
