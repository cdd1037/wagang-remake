using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Wagang.Original;

internal readonly record struct DialogRect(short X, short Y, short Width, short Height);
internal sealed record DialogItem(int Id, uint Style, string Class, string Caption, DialogRect Rect);

// RT_DIALOG records are word encoded. Each DLGITEMTEMPLATE starts on a DWORD boundary.
internal sealed class DialogTemplate
{
    public DialogRect Rect { get; }
    public string Title { get; }
    public string Font { get; }
    public int PointSize { get; }
    public List<DialogItem> Items { get; } = [];

    public DialogTemplate(byte[] resource)
    {
        using var stream = new MemoryStream(resource, false);
        using var reader = new BinaryReader(stream, Encoding.Unicode);
        bool extended = reader.ReadUInt32() == 0xffff0001;
        stream.Position = extended ? 12 : 0;
        uint style = reader.ReadUInt32();
        if (!extended) reader.ReadUInt32();
        int count = reader.ReadUInt16();
        DialogRect Bounds() => new(reader.ReadInt16(),reader.ReadInt16(),reader.ReadInt16(),reader.ReadInt16());
        string Field()
        {
            int c = reader.ReadUInt16();
            if (c == 0xffff) return "#" + reader.ReadUInt16();
            var s = new StringBuilder();
            while (c != 0) { s.Append((char)c); c = reader.ReadUInt16(); }
            return s.ToString();
        }
        Rect = Bounds();
        Field(); Field();
        Title = Field();
        PointSize = 9;
        Font = "微软雅黑";
        if ((style & 0x40) != 0)
        {
            PointSize = reader.ReadUInt16();
            if (extended) stream.Position += 4;
            Font = Field();
        }
        for (int i = 0; i < count; i++)
        {
            stream.Position = (stream.Position + 3) & ~3L;
            if (extended) stream.Position += 8;
            uint itemStyle = reader.ReadUInt32();
            if (!extended) stream.Position += 4;
            var rect = Bounds();
            int id = extended ? reader.ReadInt32() : reader.ReadUInt16();
            Items.Add(new(id,itemStyle,Field(),Field(),rect));
            int extra = reader.ReadUInt16();
            if (extra > 0) stream.Position += extra - (extended ? 0 : 2);
        }
    }
}
