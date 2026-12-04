using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Wagang.Rules;

internal sealed class BattleAutosave
{
    internal const int SlotCount = 5;
    private int nextSlot;

    internal void SavePlayerPhase(BattleSession battle,string folder)
    {
        if (!battle.CanAutosave) return;
        Directory.CreateDirectory(folder);
        battle.Save(Path.Combine(folder,$"SV{nextSlot:D2}.wgb"));
        nextSlot = (nextSlot+1)%SlotCount;
    }
}

internal static class BattleSaveFile
{
    private const int SaveVersion = 12;
    private const int MaxFileLength = 4*1024*1024;

    internal static void Write(string path, Action<BinaryWriter> writePayload)
    {
        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true))
            writePayload(writer);
        if (buffer.Length > MaxFileLength-40)
            throw new InvalidDataException("存档超过 4 MiB，无法保存。");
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

    internal static byte[] Read(string path)
    {
        using var file = File.OpenRead(path);
        using var header = new BinaryReader(file);
        if (file.Length is < 72 or > MaxFileLength || !header.ReadBytes(4).AsSpan().SequenceEqual("WGBS"u8))
            throw new InvalidDataException("文件不是有效的重制版战场存档。");
        int version = header.ReadInt32();
        if (version != SaveVersion)
            throw new InvalidDataException($"此战场存档为第 {version} 版，当前仅支持第 {SaveVersion} 版。");
        byte[] checksum = header.ReadBytes(32);
        byte[] payload = header.ReadBytes(checked((int)(file.Length-file.Position)));
        if (!checksum.AsSpan().SequenceEqual(SHA256.HashData(payload))) throw new InvalidDataException("战场存档已损坏。");
        return payload;
    }
}
