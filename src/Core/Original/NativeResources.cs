using System;
using System.Buffers.Binary;
using System.IO;
using System.Reflection.PortableExecutable;

namespace Wagang.Original;

// Read the original's data tables and Win32 resources as files, without loading a module.
internal sealed class NativeResources
{
    private readonly byte[]? bytes;
    private readonly string path;
    private readonly long length;
    private readonly PEHeaders headers;
    private readonly int root;
    private readonly long imageBase;

    public NativeResources(string path, bool buffered = true)
    {
        this.path = path;
        if (buffered) bytes = File.ReadAllBytes(path);
        using Stream stream = bytes == null ? File.OpenRead(path) : new MemoryStream(bytes, false);
        length = stream.Length;
        using var pe = new PEReader(stream);
        headers = pe.PEHeaders;
        var header = headers.PEHeader ?? throw new InvalidDataException("原版模块缺少 PE 头。");
        imageBase = checked((long)header.ImageBase);
        int rva = header.ResourceTableDirectory.RelativeVirtualAddress;
        root = rva == 0 ? -1 : Offset(rva, 16);
    }

    private int Offset(long rva, int size)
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

    private void ReadAt(long offset, Span<byte> target, Stream? stream = null)
    {
        if (offset < 0 || offset > length-target.Length)
            throw new InvalidDataException("原版资源目录越界。");
        if (bytes != null) { bytes.AsSpan((int)offset,target.Length).CopyTo(target); return; }
        if (stream != null) { stream.Position = offset; stream.ReadExactly(target); return; }
        using var file = File.OpenRead(path);
        file.Position = offset;
        file.ReadExactly(target);
    }

    public int IntAt(int va)
    {
        Span<byte> b = stackalloc byte[4]; ReadAt(Offset(va-imageBase,4),b);
        return BinaryPrimitives.ReadInt32LittleEndian(b);
    }

    public int WordAt(int va)
    {
        Span<byte> b = stackalloc byte[2]; ReadAt(Offset(va-imageBase,2),b);
        return BinaryPrimitives.ReadUInt16LittleEndian(b);
    }

    public byte ByteAt(int va)
    {
        Span<byte> b = stackalloc byte[1]; ReadAt(Offset(va-imageBase,1),b);
        return b[0];
    }

    public string TextAt(int va)
    {
        int at = Offset(va - imageBase, 1);
        Span<byte> text = stackalloc byte[(int)Math.Min(1024,length-at)];
        ReadAt(at,text);
        int end = text.IndexOf((byte)0);
        if (end < 0) throw new InvalidDataException("原版模块的字符串缺少结束符。");
        return OriginalText.Gbk.GetString(text[..end]);
    }

    public byte[]? Read(int type,int id) => Resource(type,id,null);
    public byte[]? Read(int type,string name) => Resource(type,null,name);

    private byte[]? Resource(int type,int? id,string? name)
    {
        if (root < 0) return null;
        using var file = bytes == null ? File.OpenRead(path) : null;
        var typeEntry = Child(file,0,type);
        if (typeEntry is not < 0) return null;
        var idEntry = Child(file,typeEntry.Value & int.MaxValue,id,name);
        if (idEntry is not < 0) return null;
        var language = Child(file,idEntry.Value & int.MaxValue,null);
        if (language is null or < 0) return null;
        Span<byte> entry = stackalloc byte[16];
        AtResource(file,language.Value,entry);
        int rva = BinaryPrimitives.ReadInt32LittleEndian(entry);
        int size = BinaryPrimitives.ReadInt32LittleEndian(entry[4..]);
        int offset = Offset(rva,size);
        byte[] result = GC.AllocateUninitializedArray<byte>(size);
        ReadAt(offset,result,file);
        return result;
    }

    private void AtResource(Stream? stream,int relative,Span<byte> output)
    {
        if (relative < 0) throw new InvalidDataException("原版资源目录越界。");
        ReadAt((long)root+relative,output,stream);
    }

    private int? Child(Stream? stream,int parent,int? id,string? name = null)
    {
        Span<byte> entry = stackalloc byte[16];
        AtResource(stream,parent,entry);
        int count = BinaryPrimitives.ReadUInt16LittleEndian(entry[12..]) + BinaryPrimitives.ReadUInt16LittleEndian(entry[14..]);
        Span<byte> nameLength = stackalloc byte[2];
        var nameBytes = name == null || name.Length > ushort.MaxValue ? null : new byte[name.Length*2];
        for (int i = 0; i < count; i++)
        {
            AtResource(stream,checked(parent+16+8*i),entry[..8]);
            int key = BinaryPrimitives.ReadInt32LittleEndian(entry);
            if (name != null)
            {
                if (key >= 0 || nameBytes == null) continue;
                int address = key & int.MaxValue;
                AtResource(stream,address,nameLength);
                if (BinaryPrimitives.ReadUInt16LittleEndian(nameLength) != name.Length) continue;
                AtResource(stream,checked(address+2),nameBytes);
                if (System.Text.Encoding.Unicode.GetString(nameBytes) != name) continue;
            }
            if (id == null || key == id)
                return BinaryPrimitives.ReadInt32LittleEndian(entry[4..]);
        }
        return null;
    }
}
