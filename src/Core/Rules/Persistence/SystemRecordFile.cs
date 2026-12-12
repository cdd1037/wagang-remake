using System;
using System.IO;
using Wagang.Original;

namespace Wagang.Rules;

// Niuniu.wa records endings and treasure collection across campaigns.
internal sealed class SystemRecordFile(string path)
{
    private const int RecordLength = 108;

    // Only import flags written by the ending and treasure commands. Original options share bytes 1..5.
    internal (byte[] Bytes,int Treasures,int Endings) MergeOriginal(string source,RecordTable items)
    {
        using var file = File.OpenRead(source);
        if (file.Length < RecordLength) throw new InvalidDataException("原版 Niuniu.wa 不完整。");
        Span<byte> original = stackalloc byte[RecordLength];
        file.ReadExactly(original);
        var merged = ReadBytes();
        int treasures = 0, endings = 0;
        for (int i=0;i<3;i++)
            if (original[i] == 1 && merged[i] != 1)
            {
                merged[i] = 1;
                endings++;
            }
        for (int id=0;id<items.Count;id++)
            if (items[id][0x18] != 0 && original[id+3] == 1 && merged[id+3] != 1)
            {
                merged[id+3] = 1;
                treasures++;
            }
        return (merged,treasures,endings);
    }

    internal byte[] ReadBytes()
    {
        var bytes = new byte[RecordLength];
        if (!File.Exists(path)) return bytes;
        using var file = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
        int size = checked((int)file.Length);
        if (size > bytes.Length) Array.Resize(ref bytes,size);
        file.ReadExactly(bytes.AsSpan(0,size));
        return bytes;
    }

    internal void WriteByte(int offset,byte value)
    {
        if (!File.Exists(path)) Seed();
        using var file = File.OpenHandle(path,FileMode.Open,FileAccess.Write,FileShare.ReadWrite);
        RandomAccess.Write(file,[value],offset);
    }

    private void Seed()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllBytes(temporary,new byte[RecordLength]);
            try { File.Move(temporary,path); }
            catch (IOException) when (File.Exists(path)) { /* Another session initialized the record. */ }
        }
        finally { File.Delete(temporary); }
    }
}
