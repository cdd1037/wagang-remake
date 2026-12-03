using System.Collections.Generic;
using System.IO;

namespace Wagang.Rules;

internal readonly record struct TownFigure(int Person,int Sprite,int X,int Y,int Facing,int Pose);
internal readonly record struct TownPortrait(int Person,int X,int Y);

// A section boundary can be in the middle of an explorable room.
internal sealed record TownView(int BackgroundKind,int Image,string Title,string Place,string Caption,
    int Music,bool Dark,TownFigure[] Figures,TownPortrait[] Portraits)
{
    internal void Write(BinaryWriter w)
    {
        w.Write(BackgroundKind);
        w.Write(Image);
        w.Write(Title);
        w.Write(Place);
        w.Write(Caption);
        w.Write(Music);
        w.Write(Dark);
        w.Write(Figures.Length);
        foreach (var f in Figures)
        {
            w.Write(f.Person); w.Write(f.Sprite); w.Write(f.X); w.Write(f.Y); w.Write(f.Facing); w.Write(f.Pose);
        }
        w.Write(Portraits.Length);
        foreach (var p in Portraits) { w.Write(p.Person); w.Write(p.X); w.Write(p.Y); }
    }

    internal static TownView Read(BinaryReader r)
    {
        int kind = r.ReadInt32(), image = r.ReadInt32();
        if (kind is < -1 or > 2 || image is < 0 or > 65535) throw new InvalidDataException("据点背景无效。");
        string title = r.ReadString(), place = r.ReadString(), caption = r.ReadString();
        int music = r.ReadInt32();
        bool dark = r.ReadBoolean();
        int Count()
        {
            int count = r.ReadInt32();
            return (uint)count <= 4096 ? count : throw new InvalidDataException("据点人物数量无效。");
        }
        var figures = new TownFigure[Count()];
        var ids = new HashSet<int>();
        for (int i = 0; i < figures.Length; i++)
        {
            var f = new TownFigure(r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
            if ((uint)f.Person >= 4096 || !ids.Add(f.Person) || (uint)f.Facing >= 4 || (uint)f.Sprite >= 65536)
                throw new InvalidDataException("据点人物无效。");
            figures[i] = f;
        }
        var portraits = new TownPortrait[Count()];
        for (int i = 0; i < portraits.Length; i++) portraits[i] = new(r.ReadInt32(),r.ReadInt32(),r.ReadInt32());
        return new(kind,image,title,place,caption,music,dark,figures,portraits);
    }
}
