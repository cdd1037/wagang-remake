using System;
using System.IO;

namespace Wagang.Original;

// Fixed-width records in data.wa. Each battle shares the same read-only rows with its views.
internal sealed class RecordTable
{
    private readonly byte[] bytes;
    private readonly int width;
    internal int Count => bytes.Length / width;

    internal ReadOnlySpan<byte> this[int index] => bytes.AsSpan(checked(index * width), width);

    internal RecordTable(Stream archive, int entry, int width, int maxRows, int? minRows = null)
    {
        this.width = width;
        bytes = StoredArchive.ReadEntry(archive, "data.wa", entry, width * maxRows);
        if (Count < (minRows ?? maxRows))
            throw new InvalidDataException($"data.wa 的属性表 {entry} 长度无效。");
    }
}

internal sealed class OriginalData
{
    internal string Directory { get; }
    internal RecordTable People { get; }
    internal RecordTable Items { get; }
    internal RecordTable Classes { get; }
    internal RecordTable Families { get; }
    internal RecordTable Strategies { get; }
    internal NativeResources Engine => field ??= new(OriginalFiles.Resolve(Directory,"wagan.wa"));
    private byte[]? spriteOverrides;
    internal ReadOnlySpan<byte> SpriteOverrides => spriteOverrides ??= File.ReadAllBytes(OriginalFiles.Resolve(Directory,"person.wa"));
    private RecordTable? shops;

    internal OriginalData(string directory)
    {
        Directory = Path.GetFullPath(directory);
        using var archive = OpenArchive();
        People = new(archive, 0, 32, 1024);
        Items = new(archive, 1, 25, 104);
        Classes = new(archive, 3, 27, 53);
        Families = new(archive, 4, 60, 27);
        Strategies = new(archive, 5, 70, 73, minRows: 68);
    }

    // Town stock is only needed when a shop opens, including overflow sales on the battlefield.
    internal RecordTable Shops
    {
        get
        {
            if (shops != null) return shops;
            using var archive = OpenArchive();
            return shops = new(archive, 2, 36, 128, minRows: 58);
        }
    }

    private FileStream OpenArchive() => File.OpenRead(OriginalFiles.Resolve(Directory, "data.wa"));
}
