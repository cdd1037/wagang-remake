using System;
using System.IO;

namespace Wagang.Rules;

// Niuniu.wa records endings and treasure collection across campaigns.
internal sealed class SystemRecordFile(string path)
{
    private const int RecordLength = 108;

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
