using System;
using System.Buffers.Binary;
using System.IO;

namespace Wagang.Original;

// Yun and Fei store the map entries verbatim. The descriptor still uses big-endian lengths.
internal static class StoredArchive
{
    public static byte[] ReadEntry(string path, int index, int maxBytes)
    {
        using var file = File.OpenRead(path);
        return ReadEntry(file, Path.GetFileName(path), index, maxBytes);
    }

    internal static byte[] ReadEntry(Stream file, string name, int index, int maxBytes, bool allowCompression = false, long archiveStart = 0)
    {
        Span<byte> signature = stackalloc byte[4];
        file.Position = archiveStart;
        file.ReadExactly(signature);
        if (!signature.SequenceEqual("Ls12"u8))
            throw new InvalidDataException($"{name} 缺少 Ls12 文件头。");

        const int firstDescriptor = 0x110;
        const int descriptorSize = 12;
        Span<byte> descriptor = stackalloc byte[descriptorSize];
        file.Position = archiveStart + firstDescriptor;
        file.ReadExactly(descriptor);
        uint dataStart = BinaryPrimitives.ReadUInt32BigEndian(descriptor[8..]);
        long position = firstDescriptor + (long)index * descriptorSize;
        if (index < 0 || position + descriptorSize > dataStart || dataStart > file.Length-archiveStart)
            throw new InvalidDataException($"{name} 没有有效的条目 {index}。");

        file.Position = archiveStart + position;
        file.ReadExactly(descriptor);
        uint stored = BinaryPrimitives.ReadUInt32BigEndian(descriptor);
        uint size = BinaryPrimitives.ReadUInt32BigEndian(descriptor[4..]);
        uint offset = BinaryPrimitives.ReadUInt32BigEndian(descriptor[8..]);
        if (stored == 0 || stored > int.MaxValue || size > maxBytes || offset < dataStart || (long)offset + stored > file.Length-archiveStart)
            throw new InvalidDataException($"{name} 条目 {index} 的范围无效。");
        if (stored != size && !allowCompression)
            throw new InvalidDataException($"{name} 条目 {index} 使用了压缩格式，此版本只支持地图的直存条目。");

        file.Position = archiveStart + offset;
        var bytes = new byte[stored];
        file.ReadExactly(bytes);
        if (stored == size)
            return bytes;

        Span<byte> literals = stackalloc byte[256];
        file.Position = archiveStart + 0x10;
        file.ReadExactly(literals);
        return Decode(bytes, literals, (int)size);
    }

    private static byte[] Decode(ReadOnlySpan<byte> compressed, ReadOnlySpan<byte> literals, int size)
    {
        var pixels = new byte[size];
        var input = new CodeReader(compressed);
        int written = 0;
        while (written < pixels.Length)
        {
            int code = input.ReadCode();
            if (code < literals.Length)
            {
                pixels[written++] = literals[code];
                continue;
            }

            int distance = code - literals.Length;
            int length = input.ReadCode() + 3;
            if (distance <= 0 || distance > written || length > pixels.Length - written)
                throw new InvalidDataException("Ls12 压缩条目的回溯范围无效。");

            // References can overlap their output, so copy forward one byte at a time.
            for (int i = 0; i < length; i++, written++)
                pixels[written] = pixels[written - distance];
        }
        return pixels;
    }

    private ref struct CodeReader(ReadOnlySpan<byte> data)
    {
        private readonly ReadOnlySpan<byte> data = data;
        private int byteIndex;
        private int bitIndex;

        public int ReadCode()
        {
            // Each leading one contributes another payload bit. The zero ends the prefix.
            int width = 1;
            while (ReadBit() != 0)
            {
                if (++width > 29)
                    throw new InvalidDataException("Ls12 压缩条目的编码过长。");
            }

            int suffix = 0;
            for (int i = 0; i < width; i++)
                suffix = (suffix << 1) | ReadBit();
            return (1 << width) - 2 + suffix;
        }

        private int ReadBit()
        {
            if (byteIndex >= data.Length)
                throw new InvalidDataException("Ls12 压缩条目的编码不完整。");

            int bit = (data[byteIndex] >> (7 - bitIndex)) & 1;
            if (++bitIndex == 8)
            {
                bitIndex = 0;
                byteIndex++;
            }
            return bit;
        }
    }
}
