using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Wagang.Rules;

internal readonly record struct SaveSummary(int? AverageLevel,string Description);

internal static class CampaignSaveFile
{
    private const int SaveVersion = 15;
    private const int MaxFileLength = 4*1024*1024;
    private const int MaxSummaryLength = 4096;
    private const int HashLength = SHA256.HashSizeInBytes;
    // Magic, version, both section lengths, then one hash per section.
    private const int FixedHeaderLength = 4+3*sizeof(int)+2*HashLength;

    internal static void Write(string path,SaveSummary summary,Action<BinaryWriter> writePayload)
    {
        int summaryLength = 1+Encoding.UTF8.GetByteCount(summary.Description);
        if (summaryLength is < 2 or > MaxSummaryLength) throw new InvalidDataException("战役存档摘要长度无效。");
        byte[] summaryBytes = new byte[summaryLength];
        summaryBytes[0] = checked((byte)(summary.AverageLevel ?? 0));
        Encoding.UTF8.GetBytes(summary.Description,summaryBytes.AsSpan(1));

        using var buffer = new MemoryStream();
        using (var writer = new BinaryWriter(buffer, Encoding.UTF8, leaveOpen: true))
            writePayload(writer);
        if (buffer.Length == 0) throw new InvalidDataException("战役存档正文为空。");
        if (buffer.Length > MaxFileLength-FixedHeaderLength-summaryLength)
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
                w.Write(summaryLength);
                w.Write(payload.Length);
                w.Write(SHA256.HashData(summaryBytes));
                w.Write(summaryBytes);
                w.Write(SHA256.HashData(payload));
                w.Write(payload);
                file.Flush(true);
            }
            File.Move(temporary,path,true);
        }
        finally { File.Delete(temporary); }
    }

    internal static SaveSummary ReadSummary(string path)
    {
        // Avoid reading ahead into the payload while populating the slot list.
        using var file = new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,bufferSize:1);
        using var reader = new BinaryReader(file);
        return ReadSummary(reader,out _);
    }

    internal static byte[] ReadPayload(string path,out SaveSummary summary)
    {
        using var file = File.OpenRead(path);
        using var reader = new BinaryReader(file);
        summary = ReadSummary(reader,out int payloadLength);
        byte[] checksum = reader.ReadBytes(HashLength);
        byte[] payload = reader.ReadBytes(payloadLength);
        if (payload.Length != payloadLength || !checksum.AsSpan().SequenceEqual(SHA256.HashData(payload)))
            throw new InvalidDataException("战役存档已损坏。");
        return payload;
    }

    private static SaveSummary ReadSummary(BinaryReader reader,out int payloadLength)
    {
        long fileLength = reader.BaseStream.Length;
        if (fileLength is < 8 or > MaxFileLength || !reader.ReadBytes(4).AsSpan().SequenceEqual("WGBS"u8))
            throw new InvalidDataException("文件不是有效的重制版战役存档。");
        int version = reader.ReadInt32();
        if (version != SaveVersion)
            throw new InvalidDataException($"此战役存档为第 {version} 版，当前仅支持第 {SaveVersion} 版。");
        if (fileLength < FixedHeaderLength) throw new InvalidDataException("战役存档长度无效。");
        int summaryLength = reader.ReadInt32();
        payloadLength = reader.ReadInt32();
        if (summaryLength is < 2 or > MaxSummaryLength || payloadLength <= 0 ||
            fileLength != FixedHeaderLength+summaryLength+(long)payloadLength)
            throw new InvalidDataException("战役存档长度无效。");
        byte[] checksum = reader.ReadBytes(HashLength);
        byte[] bytes = reader.ReadBytes(summaryLength);
        if (bytes.Length != summaryLength || !checksum.AsSpan().SequenceEqual(SHA256.HashData(bytes)))
            throw new InvalidDataException("战役存档摘要已损坏。");
        return new(bytes[0] == 0 ? null : bytes[0],Encoding.UTF8.GetString(bytes.AsSpan(1)));
    }
}
