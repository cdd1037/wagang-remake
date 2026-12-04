using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Wagang.Rules;

internal static class BattleSaveFile
{
    private const int SaveVersion = 9;

    internal static void Write(string path, Action<BinaryWriter> writePayload)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true))
            writePayload(writer);
        ReadOnlySpan<byte> payload = buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length));
        string temporary = path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try
        {
            using (var file = new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
            using (var w = new BinaryWriter(file))
            {
                w.Write("WGBS"u8);
                w.Write(SaveVersion);
                w.Write(SHA256.HashData(payload));
                w.Write(payload);
                file.Flush(true);
            }
            File.Move(temporary,path,true);
        }
        finally { File.Delete(temporary); }
    }

    internal static byte[] Read(string path,out int version)
    {
        using var file = File.OpenRead(path);
        using var header = new BinaryReader(file);
        if (file.Length is < 72 or > 4*1024*1024 || !header.ReadBytes(4).AsSpan().SequenceEqual("WGBS"u8))
            throw new InvalidDataException("文件不是有效的重制版战场存档。");
        version = header.ReadInt32();
        if (version is < 8 or > SaveVersion) throw new InvalidDataException("此战场存档版本不受支持。");
        byte[] checksum = header.ReadBytes(32);
        byte[] payload = header.ReadBytes(checked((int)(file.Length-file.Position)));
        if (!checksum.AsSpan().SequenceEqual(SHA256.HashData(payload))) throw new InvalidDataException("战场存档已损坏。");
        return payload;
    }
}
