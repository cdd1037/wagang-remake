using System;
using System.IO;

namespace Wagang.Rules;

// Niuniu.wa is shared across campaigns. A loaded checkpoint never restores this file.
internal sealed class SystemRecordFile(string original,string path)
{
    internal bool HasLocalCopy => File.Exists(path);

    internal byte[] ReadBytes()
    {
        // Keep the desktop defaults when the original data directory has no settings file.
        var bytes = new byte[108];
        bytes[2] = 0x38;
        bytes[3] = bytes[4] = 1;
        bytes[107] = 2;
        string source = HasLocalCopy ? path : original;
        if (!File.Exists(source)) return bytes;
        using var file = new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.ReadWrite);
        int size = checked((int)file.Length);
        if (size > bytes.Length) Array.Resize(ref bytes,size);
        file.ReadExactly(bytes.AsSpan(0,size));
        return bytes;
    }

    internal void WriteByte(int offset,byte value) => Write(offset,[value]);

    internal void SaveDisplayOptions(byte flags,byte move,byte message,bool growth,byte skin)
    {
        Write(2,[flags,move,message,growth ? (byte)1 : (byte)0]);
        WriteByte(107,skin);
    }

    private void Write(int offset,ReadOnlySpan<byte> values)
    {
        if (!HasLocalCopy) Seed();
        using var file = File.OpenHandle(path,FileMode.Open,FileAccess.Write,FileShare.ReadWrite);
        RandomAccess.Write(file,values,offset);
    }

    private void Seed()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            File.WriteAllBytes(temporary,ReadBytes());
            try { File.Move(temporary,path); }
            catch (IOException) when (File.Exists(path)) { /* Another session initialized the record. */ }
        }
        finally { File.Delete(temporary); }
    }
}
