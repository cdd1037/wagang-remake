using System;
using System.Buffers.Binary;
using System.IO;
using System.Reflection.PortableExecutable;

namespace Wagang.Original;

// Read the original's data tables and Win32 resources as files, without loading a module.
internal sealed class NativeResources
{
    private readonly byte[] bytes;
    private readonly PEHeaders headers;
    private readonly int root;
    private readonly long imageBase;

    public NativeResources(string path)
    {
        bytes = File.ReadAllBytes(path);
        using var stream = new MemoryStream(bytes, false);
        using var pe = new PEReader(stream);
        headers = pe.PEHeaders;
        var header = headers.PEHeader ?? throw new InvalidDataException("原版模块缺少 PE 头。");
        imageBase = checked((long)header.ImageBase);
        int rva = header.ResourceTableDirectory.RelativeVirtualAddress;
        root = rva == 0 ? -1 : Offset(rva, 16);
    }

    private int Offset(long rva, int size) => FileOffset(headers,bytes.Length,rva,size);

    internal static int FileOffset(PEHeaders headers,long length,long rva,int size)
    {
        foreach (var section in headers.SectionHeaders)
        {
            long delta = rva - section.VirtualAddress;
            long at = section.PointerToRawData + delta;
            if (delta >= 0 && size >= 0 && delta + size <= section.SizeOfRawData && at + size <= length)
                return checked((int)at);
        }
        throw new InvalidDataException($"原版模块的数据地址超出文件范围 (0x{rva:X})。");
    }

    public int IntAt(int va) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(Offset(va - imageBase, 4)));
    public int WordAt(int va) => BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(Offset(va - imageBase, 2)));
    public byte ByteAt(int va) => bytes[Offset(va - imageBase, 1)];
    public string TextAt(int va)
    {
        int at = Offset(va - imageBase, 1);
        var text = bytes.AsSpan(at, Math.Min(1024, bytes.Length - at));
        int end = text.IndexOf((byte)0);
        if (end < 0) throw new InvalidDataException("原版模块的字符串缺少结束符。");
        return OriginalText.Gbk.GetString(text[..end]);
    }

    public byte[]? Read(int type,int id) => Resource(type,id,null);
    public byte[]? Read(int type,string name) => Resource(type,null,name);

    private byte[]? Resource(int type,int? id,string? name)
    {
        if (root < 0) return null;
        var typeEntry = Child(0, type);
        if (typeEntry is not < 0) return null;
        var idEntry = Child(typeEntry.Value & int.MaxValue,id,name);
        if (idEntry is not < 0) return null;
        var language = Child(idEntry.Value & int.MaxValue, null);
        if (language is null or < 0) return null;
        var entry = AtResource(language.Value, 16);
        int rva = BinaryPrimitives.ReadInt32LittleEndian(entry);
        int size = BinaryPrimitives.ReadInt32LittleEndian(entry[4..]);
        return bytes.AsSpan(Offset(rva, size), size).ToArray();
    }

    private ReadOnlySpan<byte> AtResource(int relative, int count)
    {
        if (relative < 0 || (long)root + relative + count > bytes.Length)
            throw new InvalidDataException("原版资源目录越界。");
        return bytes.AsSpan(root + relative, count);
    }

    private int? Child(int parent,int? id,string? name = null)
    {
        var dir = AtResource(parent, 16);
        int count = BinaryPrimitives.ReadUInt16LittleEndian(dir[12..]) + BinaryPrimitives.ReadUInt16LittleEndian(dir[14..]);
        for (int i = 0; i < count; i++)
        {
            var entry = AtResource(checked(parent + 16 + 8 * i), 8);
            int key = BinaryPrimitives.ReadInt32LittleEndian(entry);
            if (name != null)
            {
                if (key >= 0) continue;
                int address = key & int.MaxValue;
                int countChars = BinaryPrimitives.ReadUInt16LittleEndian(AtResource(address,2));
                if (System.Text.Encoding.Unicode.GetString(AtResource(address+2,countChars*2)) != name) continue;
            }
            if (id == null || key == id)
                return BinaryPrimitives.ReadInt32LittleEndian(entry[4..]);
        }
        return null;
    }
}
