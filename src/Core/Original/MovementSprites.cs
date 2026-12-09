using System;
using System.IO;
using System.Collections.Generic;
using System.IO.Compression;

namespace Wagang.Original;

internal enum UnitSheet { Move, Attack, Special }

internal sealed class MovementSprites : IDisposable
{
    public const int FrameSize = 48;
    public const int FrameCount = 11;
    public const int SheetHeight = FrameSize * FrameCount;
    private static readonly string[] Names = ["~zl1g.dat", "~gtl.dll", "~kvr.db"];
    private readonly string path;
    private readonly SpriteArchiveStream?[] archives = new SpriteArchiveStream?[Names.Length];
    private readonly Dictionary<(UnitSheet,int),byte[]> decoded = [];
    private readonly Queue<(UnitSheet,int)> decodeOrder = [];
    private ZipArchive? zip;
    private readonly byte[] palette;

    private MovementSprites(string path, byte[] palette)
    {
        this.path = path;
        this.palette = palette;
    }

    public static MovementSprites Open(string directory, byte[] palette)
    {
        if (palette.Length != 768)
            throw new InvalidDataException("Fei.WA 战场色表应包含 256 项。");

        return new MovementSprites(OriginalFiles.Resolve(directory, "face.wa"),palette);
    }

    private Stream Archive(UnitSheet kind)
    {
        int i = (int)kind;
        if (archives[i] is {} cached) return cached;
        if (zip == null)
        {
            var file = new SpriteZipStream(File.OpenRead(path));
            try { zip = new ZipArchive(file); }
            catch { file.Dispose(); throw; }
        }
        var entry = zip.GetEntry(Names[i]) ?? throw new InvalidDataException($"face.wa 缺少 {Names[i]}。");
        if (entry.Length < 0x110 || entry.Length > 32 * 1024 * 1024)
            throw new InvalidDataException($"兵模档案 {Names[i]} 的长度无效。");
        return archives[i] = new SpriteArchiveStream(entry.Open(),entry.Length);
    }

    private byte[] Indices(UnitSheet kind,int id,int pixels)
    {
        var key = (kind,id);
        if (decoded.TryGetValue(key,out var cached)) return cached;
        byte[] data = StoredArchive.ReadEntry(Archive(kind),Names[(int)kind],id,pixels+2,allowCompression:true);
        if (data.Length != pixels && data.Length != pixels+2)
            throw new InvalidDataException($"{kind} 条目 {id} 的兵模尺寸无效。");
        // Variants of one sheet use the same indices with different terrain masks.
        if (decoded.Count == 32) decoded.Remove(decodeOrder.Dequeue());
        decodeOrder.Enqueue(key);
        return decoded[key] = data;
    }

    public void Dispose()
    {
        foreach (var archive in archives) archive?.Dispose();
        zip?.Dispose();
    }

    public static int Width(UnitSheet kind) => kind == UnitSheet.Attack ? 64 : FrameSize;
    public static int Height(UnitSheet kind) => Width(kind) * (kind switch
    {
        UnitSheet.Attack => 12, UnitSheet.Special => 5, _ => FrameCount
    });

    // 0x45137C selects a Kao.wa mask by logical terrain and frame width.
    public static int MaskOffset(byte terrain, int width) => terrain switch
    {
        2 => width == 64 ? 0x5bc0 : 0x30c0,       // Forest
        1 => width == 64 ? 0x6bc0 : 0x39c0,       // Grassland
        7 => width == 64 ? 0x7bc0 : 0x42c0,       // Snow
        9 or 10 => width == 64 ? 0x4bc0 : 0x27c0, // Shallows and marsh
        _ => 0
    };

    public byte[] ReadRgba(int entry, UnitSheet kind = UnitSheet.Move,
        ReadOnlySpan<byte> mask = default, bool mirrorMask = false)
    {
        int pixels = Width(kind) * Height(kind);
        byte[] indexed = Indices(kind,entry,pixels);

        var rgba = new byte[pixels * 4];
        int width = Width(kind);
        for (int i = 0; i < pixels; i++)
        {
            int index = indexed[i];
            if (index == 0)
                continue;
            if (!mask.IsEmpty)
            {
                // 0x430A07 erases nonzero mask pixels after the native sprite has been mirrored.
                int x = i % width, y = i / width % width;
                if (mask[y * width + (mirrorMask ? width - 1 - x : x)] != 0) continue;
            }

            int source = index * 3;
            int dest = i * 4;
            rgba[dest] = palette[source + 1];
            rgba[dest + 1] = palette[source + 2];
            rgba[dest + 2] = palette[source];
            rgba[dest + 3] = 255;
        }
        return rgba;
    }
}
