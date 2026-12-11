using System.IO.Compression;
using Wagang.Original;
using static BattleFixture;

internal static class OriginalAssetChecks
{
    internal static void Run(string directory)
    {
        // A fully opaque picture keeps palette entry zero. Tile maps leave that index black.
        byte[] samplePalette = [3,1,2,6,4,5];
        ReadOnlySpan<byte> opaque = [1,2,3,4,5,6];
        Check(IndexedPixels.Decode([0,1],samplePalette,transparentZero:false).AsSpan().SequenceEqual(opaque),
            "opaque indexed pixels keep the first palette entry");
        ReadOnlySpan<byte> tiled = [4,5,6, 0,0,0, 0,0,0, 4,5,6,
                                    0,0,0, 4,5,6, 4,5,6, 0,0,0];
        Check(IndexedPixels.DecodeTiles([1,0,0,1, 0,1,1,0],samplePalette,2,1,2).AsSpan().SequenceEqual(tiled),
            "adjacent tiles are drawn in screen order with black index zero");

        string portraitPath = OriginalFiles.Resolve(directory,"sge.wa");
        var buffered = new NativeResources(portraitPath);
        var indexed = new NativeBitmapArchive(portraitPath);
        int matched = 0;
        foreach (int start in new[] {301,2301})
        {
            int found = 0;
            for (int id = start; id < start + 1024; id++)
            {
                byte[]? expected = buffered.Read(2,id);
                byte[]? actual = indexed.Read(id);
                Check(expected == null ? actual == null : actual != null && actual.AsSpan().SequenceEqual(expected),
                    $"indexed portrait {id}");
                if (actual != null) found++;
            }
            Check(found > 0,$"portrait range starting at {start}");
            matched += found;
        }

        byte[] palette = StoredArchive.ReadEntry(OriginalFiles.Resolve(directory,"Fei.WA"),0,768);
        var sprites = MovementSprites.Open(directory,palette);
        byte[] zipBytes = File.ReadAllBytes(OriginalFiles.Resolve(directory,"face.wa"));
        if (!zipBytes.AsSpan(0,4).SequenceEqual("PK\x03\x04"u8))
            for (int i = 0; i < 200; i++)
                (zipBytes[i],zipBytes[0x400+i]) = (zipBytes[0x400+i],zipBytes[i]);
        using var zip = new ZipArchive(new MemoryStream(zipBytes,writable:false));
        ReadOnlySpan<byte> transparent = [0,0,0,0];
        foreach (var (kind,name) in new[]
        {
            (UnitSheet.Move,"~zl1g.dat"), (UnitSheet.Attack,"~gtl.dll"), (UnitSheet.Special,"~kvr.db")
        })
        {
            using var inflated = new MemoryStream();
            using var entry = zip.GetEntry(name)!.Open();
            entry.CopyTo(inflated);
            int count = MovementSprites.Width(kind) * MovementSprites.Height(kind);
            const int sample = 0;
            byte[] expected = StoredArchive.ReadEntry(inflated,name,sample,count + 2,allowCompression:true);
            byte[] rgba = sprites.ReadRgba(sample,kind);
            for (int i = 0; i < count; i++)
            {
                int color = expected[i] * 3, pixel = i * 4;
                bool matches = color == 0 ? rgba.AsSpan(pixel,4).SequenceEqual(transparent) :
                    rgba[pixel] == palette[color + 1] && rgba[pixel + 1] == palette[color + 2] &&
                    rgba[pixel + 2] == palette[color] && rgba[pixel + 3] == 255;
                if (!matches) throw new InvalidDataException($"{name} pixel {i} changes with deferred inflation.");
            }
            Check(rgba.AsSpan().SequenceEqual(sprites.ReadRgba(sample,kind)),$"repeat {kind} sprite read");
        }
        Console.WriteLine($"Matched {matched} portrait resources and three sprite sheet types.");
    }
}
