using System.Buffers.Binary;
using System.IO.Compression;
using Wagang.Original;

internal static class OriginalAssetChecks
{
    public static void Run(string directory)
    {
        int images = 0;
        foreach (var (file,ranges) in new (string,int[][])[]
        {
            ("sge.wa",[[301,550],[2301,2550]]),
            ("Itemicon.dll",[[101,450]]),
            ("Mgcicon.dll",[[101,350]])
        })
        {
            string path = OriginalFiles.Resolve(directory,file);
            var buffered = new NativeResources(path);
            var indexed = new NativeResources(path,buffered:false);
            int found = 0;
            foreach (int[] range in ranges)
                for (int id=range[0];id<=range[1];id++)
                {
                    byte[]? expected = buffered.Read(2,id);
                    byte[]? actual = indexed.Read(2,id);
                    Check((expected == null) == (actual == null) &&
                          (expected == null || expected.AsSpan().SequenceEqual(actual)),$"{file}[{id}]");
                    if (actual != null) found++;
                }
            Check(found>0,file);
            Console.WriteLine($"{file}: {found} resource payloads match.");
            images += found;
        }

        var enginePath = OriginalFiles.Resolve(directory,"wagan.wa");
        var engine = new NativeResources(enginePath);
        var indexedEngine = new NativeResources(enginePath,buffered:false);
        byte[]? dialog = engine.Read(5,"KANKYOU");
        Check(dialog != null && dialog.AsSpan().SequenceEqual(indexedEngine.Read(5,"KANKYOU")),"named PE resource");
        Check(engine.IntAt(0x48b4f8) == indexedEngine.IntAt(0x48b4f8) &&
              engine.TextAt(0x48b518) == indexedEngine.TextAt(0x48b518),"PE table and text reads");

        byte[] palette = StoredArchive.ReadEntry(OriginalFiles.Resolve(directory,"Fei.WA"),0,768);
        byte[] original = File.ReadAllBytes(OriginalFiles.Resolve(directory,"face.wa"));
        if (!original.AsSpan(0,4).SequenceEqual("PK\x03\x04"u8))
            for (int i=0;i<200;i++) (original[i],original[0x400+i]) = (original[0x400+i],original[i]);
        foreach (bool swap in new[]{false,true})
        {
            byte[] representation = (byte[])original.Clone();
            if (swap) for (int i=0;i<200;i++) (representation[i],representation[0x400+i]) = (representation[0x400+i],representation[i]);
            using var stream = new SpriteZipStream(new MemoryStream(representation,false));
            Span<byte> sample = new byte[2400];
            stream.ReadExactly(sample);
            Check(sample.SequenceEqual(original.AsSpan(0,sample.Length)),"face.wa crossed swap-block boundaries");
        }

        using var zip = new ZipArchive(new MemoryStream(original,false));
        using var sprites = MovementSprites.Open(directory,palette);
        int sheets = 0;
        foreach (var (kind,name) in new[]
        {
            (UnitSheet.Move,"~zl1g.dat"),(UnitSheet.Attack,"~gtl.dll"),(UnitSheet.Special,"~kvr.db")
        })
        {
            using var source = zip.GetEntry(name)!.Open();
            using var member = new MemoryStream();
            source.CopyTo(member);
            byte[] raw = member.GetBuffer();
            using var progressive = new SpriteArchiveStream(zip.GetEntry(name)!.Open(),member.Length);
            byte[] prefix = new byte[32];
            progressive.Position = 0x110;
            progressive.ReadExactly(prefix);
            long loaded = progressive.BufferedLength;
            Check(prefix.AsSpan().SequenceEqual(raw.AsSpan(0x110,prefix.Length)) && loaded<=65536 && loaded<member.Length,name);
            progressive.Position = 0;
            progressive.ReadExactly(prefix);
            Check(prefix.AsSpan().SequenceEqual(raw.AsSpan(0,prefix.Length)) && progressive.BufferedLength==loaded,
                  "backwards seek does not decompress again");

            int n = (int)((BinaryPrimitives.ReadUInt32BigEndian(raw.AsSpan(0x118))-0x110)/12);
            int width = MovementSprites.Width(kind), height = MovementSprites.Height(kind);
            int pixels = width*height;
            foreach (int id in new[]{0,1,n/2,n-1}.Distinct())
            {
                if (BinaryPrimitives.ReadUInt32BigEndian(raw.AsSpan(0x110+12*id))==0) continue;
                byte[] indices = StoredArchive.ReadEntry(member,name,id,pixels+2,allowCompression:true);
                byte[] rgba = sprites.ReadRgba(id,kind);
                for (int p=0;p<pixels;p++)
                {
                    int value = indices[p], at = 4*p, color = 3*value;
                    if (value==0 ? rgba[at] != 0 || rgba[at+1] != 0 || rgba[at+2] != 0 || rgba[at+3] != 0 :
                        rgba[at] != palette[color+1] || rgba[at+1] != palette[color+2] ||
                        rgba[at+2] != palette[color] || rgba[at+3] != 255)
                        throw new InvalidDataException($"{name}[{id}] pixel {p}");
                }
                Check(rgba.AsSpan().SequenceEqual(sprites.ReadRgba(id,kind)),"repeated sheet");
                sheets++;
            }
        }

        int animations = 0;
        foreach (string path in Directory.EnumerateFiles(directory,"Mcall*.wa"))
        {
            byte[] baseline = File.ReadAllBytes(path);
            using var file = File.OpenRead(path);
            var data = new OriginalAnimation(file,path);
            Check(data.Frames.Length==baseline[0] && data.Images==baseline[1] && data.Masks==baseline[2] &&
                  data.Milliseconds==BinaryPrimitives.ReadInt32LittleEndian(baseline.AsSpan(4)) &&
                  data.Sound==100+baseline[16],path);
            var plane = new byte[data.Pixels];
            int at = 20+20*data.Frames.Length;
            for (int planeId=0;planeId<data.Images+data.Masks;planeId++)
            {
                data.ReadPlane(planeId,plane);
                Check(plane.AsSpan().SequenceEqual(baseline.AsSpan(at+planeId*plane.Length,plane.Length)),path);
            }
            for (int i=0;i<data.Frames.Length;i++)
            {
                int pos=20+i*20;
                var f=data.Frames[i];
                Check(f.Image==baseline[pos] && f.P2==baseline[pos+2] && f.P3==baseline[pos+3] &&
                      f.Control==baseline[pos+16] && f.OwnPalette==(baseline[3]==1 && baseline[pos+1]<40) &&
                      f.Masked==(BinaryPrimitives.ReadInt32LittleEndian(baseline.AsSpan(pos+4))!=0),path);
            }
            if (data.Palette is {} paletteOverride)
            {
                int offset = at+(data.Images+data.Masks)*plane.Length;
                Check(paletteOverride.SequenceEqual(baseline.AsSpan(offset,768).ToArray().Select(x => unchecked((byte)(x*17)))),path);
            }
            animations++;
        }
        Check(animations>0 && sheets>=3,"asset samples");
        Console.WriteLine($"{images} PE resources, {sheets} sprite sheets and {animations} animations match.");
    }

    private static void Check(bool condition,string label)
    {
        if (!condition) throw new InvalidDataException(label);
    }
}
