using System;
using System.IO;

namespace Wagang.Original;

// face.wa disguises a ZIP by swapping two 200-byte intervals in place.
internal sealed class SpriteZipStream : Stream
{
    private const int Block = 200, Other = 0x400;
    private readonly Stream source;
    private readonly bool swapped;
    private long position;

    public SpriteZipStream(Stream source)
    {
        this.source = source;
        try
        {
            if (source.Length < Other + Block)
                throw new InvalidDataException("face.wa 的文件头不完整。");
            Span<byte> magic = stackalloc byte[4];
            source.Position = 0;
            source.ReadExactly(magic);
            swapped = !magic.SequenceEqual("PK\x03\x04"u8);
        }
        catch { source.Dispose(); throw; }
    }

    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    public override long Length => source.Length;
    public override long Position
    {
        get => position;
        set => position = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
    }

    public override int Read(byte[] buffer,int offset,int count) => Read(buffer.AsSpan(offset,count));

    public override int Read(Span<byte> buffer)
    {
        int total = 0;
        while (!buffer.IsEmpty && position < Length)
        {
            var (offset,end) = !swapped ? (position,Length) : position switch
            {
                < Block => (position+Other,Block),
                < Other => (position,Other),
                < Other+Block => (position-Other,Other+Block),
                _ => (position,Length)
            };
            int count = (int)Math.Min(buffer.Length,end-position);
            source.Position = offset;
            int read = source.Read(buffer[..count]);
            position += read;
            total += read;
            buffer = buffer[read..];
            if (read < count) break;
        }
        return total;
    }

    public override long Seek(long offset,SeekOrigin origin) => Position = checked(origin switch
    {
        SeekOrigin.Begin => offset,
        SeekOrigin.Current => position+offset,
        SeekOrigin.End => Length+offset,
        _ => throw new ArgumentOutOfRangeException(nameof(origin))
    });

    protected override void Dispose(bool disposing)
    {
        if (disposing) source.Dispose();
        base.Dispose(disposing);
    }

    public override void Flush() { }
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer,int offset,int count) => throw new NotSupportedException();
}
