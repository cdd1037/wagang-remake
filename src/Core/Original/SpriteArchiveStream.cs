using System;
using System.Collections.Generic;
using System.IO;

namespace Wagang.Original;

// The member is one deflate stream. Cache its prefix as it is decoded so seeking
// backwards never repeats the decompression, and early entries do not inflate the tail.
internal sealed class SpriteArchiveStream(Stream input,long length) : Stream
{
    private const int ChunkSize = 64*1024;
    private readonly List<byte[]> chunks = [];
    private long position;
    internal long BufferedLength { get; private set; }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    public override long Length => length;
    public override long Position
    {
        get => position;
        set => position = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    public override int Read(byte[] buffer,int offset,int count) => Read(buffer.AsSpan(offset,count));

    public override int Read(Span<byte> buffer)
    {
        int count = (int)Math.Min(buffer.Length,Math.Max(0,length-position));
        if (count == 0) return 0;
        while (BufferedLength < position+count)
        {
            byte[] chunk = GC.AllocateUninitializedArray<byte>((int)Math.Min(ChunkSize,length-BufferedLength));
            input.ReadExactly(chunk);
            chunks.Add(chunk);
            BufferedLength += chunk.Length;
        }

        int written = 0;
        while (written < count)
        {
            var chunk = chunks[(int)(position/ChunkSize)];
            int offset = (int)(position%ChunkSize);
            int copy = Math.Min(chunk.Length-offset,count-written);
            chunk.AsSpan(offset,copy).CopyTo(buffer[written..]);
            position += copy;
            written += copy;
        }
        return count;
    }

    public override long Seek(long offset,SeekOrigin origin) => Position = checked(origin switch
    {
        SeekOrigin.Begin => offset,
        SeekOrigin.Current => position+offset,
        SeekOrigin.End => length+offset,
        _ => throw new ArgumentOutOfRangeException(nameof(origin))
    });

    protected override void Dispose(bool disposing)
    {
        if (disposing) { input.Dispose(); chunks.Clear(); }
        base.Dispose(disposing);
    }

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer,int offset,int count) => throw new NotSupportedException();
}
