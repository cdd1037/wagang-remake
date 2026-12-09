using System;
using System.IO;
using System.IO.Compression;

namespace Wagang.Original;

internal enum UnitSheet { Move, Attack, Special }

internal sealed class MovementSprites
{
    public const int FrameSize = 48;
    public const int FrameCount = 11;
    public const int SheetHeight = FrameSize * FrameCount;
    private static readonly string[] Names = ["~zl1g.dat", "~gtl.dll", "~kvr.db"];
    private readonly Lazy<byte[]>[] archives;
    private readonly byte[] palette;

    private MovementSprites(Lazy<byte[]>[] archives, byte[] palette)
    {
        this.archives = archives;
        this.palette = palette;
    }

    public static MovementSprites Open(string directory, byte[] palette)
    {
        if (palette.Length != 768)
            throw new InvalidDataException("Fei.WA 战场色表应包含 256 项。");

        byte[] data = File.ReadAllBytes(OriginalFiles.Resolve(directory, "face.wa"));
        if (data.Length < 0x4c8) throw new InvalidDataException("face.wa 的文件头不完整。");
        if (!data.AsSpan(0,4).SequenceEqual("PK\x03\x04"u8))
            for (int i = 0; i < 200; i++)
                (data[i],data[0x400+i]) = (data[0x400+i],data[i]);
        using var zip = new ZipArchive(new MemoryStream(data, false));
        var archives = new Lazy<byte[]>[Names.Length];
        for (int i = 0; i < Names.Length; i++)
        {
            string name = Names[i];
            var entry = zip.GetEntry(name) ?? throw new InvalidDataException($"face.wa 缺少 {name}。");
            if (entry.Length < 0x110 || entry.Length > int.MaxValue)
                throw new InvalidDataException($"兵模档案 {name} 的长度无效。");
            using var compressed = entry.Open(); // Validate the ZIP member before binding the battle.
            archives[i] = new Lazy<byte[]>(() => Inflate(data,name));
        }
        return new MovementSprites(archives, palette);
    }

    private static byte[] Inflate(byte[] zipBytes,string name)
    {
        using var zip = new ZipArchive(new MemoryStream(zipBytes,writable:false));
        var entry = zip.GetEntry(name)!; // Open validated the directory of this byte array.
        byte[] archive = new byte[(int)entry.Length];
        using var compressed = entry.Open();
        compressed.ReadExactly(archive);
        return archive;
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
        using var stream = new MemoryStream(archives[(int)kind].Value, writable: false);
        byte[] indexed = StoredArchive.ReadEntry(stream, Names[(int)kind], entry, pixels + 2, allowCompression: true);
        // Some sheets have two bytes after the final row.
        if (indexed.Length != pixels && indexed.Length != pixels + 2)
            throw new InvalidDataException($"{kind} 条目 {entry} 的兵模尺寸无效。");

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
