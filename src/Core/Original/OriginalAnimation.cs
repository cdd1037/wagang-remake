using System;
using System.Buffers.Binary;
using System.IO;

namespace Wagang.Original;

// One standalone Mcall file or one already selected Ls12/Xben entry.
internal sealed class OriginalAnimation
{
    internal readonly record struct Frame(byte Image,byte P2,byte P3,byte Control,bool Masked,bool OwnPalette);
    private readonly Stream stream;
    private readonly int dataOffset;
    public Frame[] Frames { get; }
    public int Width { get; }
    public int Height { get; }
    public int Milliseconds { get; }
    public int Sound { get; }
    public int Images { get; }
    public int Masks { get; }
    public int Pixels { get; }
    public byte[]? Palette { get; }

    public OriginalAnimation(Stream stream,string name)
    {
        this.stream = stream;
        Span<byte> header = stackalloc byte[20];
        stream.ReadExactly(header);
        int records = header[0];
        Images = header[1];
        Masks = header[2];
        Milliseconds = BinaryPrimitives.ReadInt32LittleEndian(header[4..]);
        Width = BinaryPrimitives.ReadInt32LittleEndian(header[8..]);
        Height = BinaryPrimitives.ReadInt32LittleEndian(header[12..]);
        Sound = 100+header[16];
        dataOffset = 20+20*records;
        bool alternate = header[3] == 1;
        if (Width is <= 0 or > 4096 || Height is <= 0 or > 4096 || Milliseconds <= 0 ||
            records == 0 || Images == 0 || header[3] > 1 ||
            dataOffset+(long)Width*Height*(Images+Masks)+(alternate ? 768L : 0) > stream.Length)
            throw new InvalidDataException($"{name} 的画面范围或调色板无效。");
        Pixels = Width*Height;
        Frames = new Frame[records];
        Span<byte> record = stackalloc byte[20];
        for (int i=0; i<records; i++)
        {
            stream.ReadExactly(record);
            bool masked = BinaryPrimitives.ReadInt32LittleEndian(record[4..]) != 0;
            if (record[0] >= Images || (masked && record[2] >= Masks))
                throw new InvalidDataException($"{name} 引用的图层不存在。");
            Frames[i] = new(record[0],record[2],record[3],record[16],masked,alternate && record[1] < 40);
        }

        if (alternate && Array.Exists(Frames,frame => frame.OwnPalette))
        {
            stream.Position = dataOffset+(long)Pixels*(Images+Masks);
            Palette = new byte[768];
            stream.ReadExactly(Palette);
            for (int i=0;i<Palette.Length;i++) Palette[i] = (byte)(Palette[i]*17);
        }
    }

    public void ReadPlane(int index,Span<byte> output)
    {
        if ((uint)index >= Images+Masks || output.Length != Pixels)
            throw new ArgumentOutOfRangeException(nameof(index));
        stream.Position = dataOffset+(long)index*Pixels;
        stream.ReadExactly(output);
    }
}
