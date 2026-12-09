using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Reflection.PortableExecutable;

namespace Wagang.Original;

// Index the numeric RT_BITMAP resources in sge.wa without reading the bitmap payloads.
internal sealed class NativeBitmapArchive
{
    private readonly string path;
    private readonly Dictionary<int,(int Offset,int Size)> bitmaps = [];

    public NativeBitmapArchive(string path)
    {
        this.path = path;
        using var file = File.OpenRead(path);
        using var pe = new PEReader(file,PEStreamOptions.LeaveOpen);
        var headers = pe.PEHeaders;
        var header = headers.PEHeader ?? throw new InvalidDataException("原版模块缺少 PE 头。");
        var table = header.ResourceTableDirectory;
        if (table.RelativeVirtualAddress == 0) return;
        int root = NativeResources.FileOffset(headers,file.Length,table.RelativeVirtualAddress,16);

        void ReadAt(int offset,Span<byte> output)
        {
            if (offset < 0 || (long)offset + output.Length > table.Size)
                throw new InvalidDataException("原版资源目录越界。");
            file.Position = (long)root + offset;
            file.ReadExactly(output);
        }

        byte[] Entries(int directory)
        {
            Span<byte> bytes = stackalloc byte[16];
            ReadAt(directory,bytes);
            int count = BinaryPrimitives.ReadUInt16LittleEndian(bytes[12..]) +
                BinaryPrimitives.ReadUInt16LittleEndian(bytes[14..]);
            byte[] entries = new byte[count * 8];
            ReadAt(checked(directory + 16),entries);
            return entries;
        }

        var types = Entries(0);
        Span<byte> language = stackalloc byte[8];
        Span<byte> resource = stackalloc byte[16];
        for (int type = 0; type < types.Length; type += 8)
        {
            if (BinaryPrimitives.ReadInt32LittleEndian(types.AsSpan(type)) != 2) continue;
            int bitmapDirectory = BinaryPrimitives.ReadInt32LittleEndian(types.AsSpan(type + 4));
            if (bitmapDirectory >= 0) return;
            var ids = Entries(bitmapDirectory & int.MaxValue);
            for (int i = 0; i < ids.Length; i += 8)
            {
                int id = BinaryPrimitives.ReadInt32LittleEndian(ids.AsSpan(i));
                int languages = BinaryPrimitives.ReadInt32LittleEndian(ids.AsSpan(i + 4));
                if (id < 0 || languages >= 0) continue;
                int directory = languages & int.MaxValue;
                ReadAt(directory,resource);
                if (BinaryPrimitives.ReadInt32LittleEndian(resource[12..]) == 0) continue;
                ReadAt(checked(directory + 16),language);
                int entry = BinaryPrimitives.ReadInt32LittleEndian(language[4..]);
                if (entry < 0) continue;
                ReadAt(entry,resource);
                int rva = BinaryPrimitives.ReadInt32LittleEndian(resource);
                int size = BinaryPrimitives.ReadInt32LittleEndian(resource[4..]);
                int offset = NativeResources.FileOffset(headers,file.Length,rva,size);
                bitmaps.TryAdd(id,(offset,size));
            }
            return;
        }
    }

    public byte[]? Read(int id)
    {
        if (!bitmaps.TryGetValue(id,out var entry)) return null;
        using var file = File.OpenRead(path);
        file.Position = entry.Offset;
        byte[] bitmap = new byte[entry.Size];
        file.ReadExactly(bitmap);
        return bitmap;
    }
}
