using System;
using System.IO;

namespace Wagang.Original;

internal sealed class BattleMap
{
    public const int TileSize = 48;
    internal const int PatchSize = 3;
    public int Columns { get; }
    public int Rows { get; }
    internal bool Contains((int X,int Y) cell) => (uint)cell.X < Columns && (uint)cell.Y < Rows;
    private readonly byte[] terrain;
    private readonly byte[] tiles;
    private readonly byte[] palette;

    private BattleMap(int columns, int rows, byte[] terrainEntry, byte[] tiles, byte[] palette)
    {
        Columns = columns;
        Rows = rows;
        terrain = terrainEntry;
        this.tiles = tiles;
        this.palette = palette;
    }

    public static BattleMap Load(string directory, int number)
    {
        byte[] terrain = StoredArchive.ReadEntry(OriginalFiles.Resolve(directory, "Yun.wa"), number, 2 + 85 * 85);
        if (terrain.Length < 2 || terrain[0] % 3 != 0 || terrain[1] % 3 != 0)
            throw new InvalidDataException("Yun.wa 地图尺寸无效。");
        int columns = terrain[0] / 3;
        int rows = terrain[1] / 3;
        if (columns == 0 || rows == 0 || terrain.Length < 2 + columns * rows)
            throw new InvalidDataException("Yun.wa 地形数据不完整。");

        byte[] palette = StoredArchive.ReadEntry(OriginalFiles.Resolve(directory, "Fei.WA"), number, 768);
        if (palette.Length != 768)
            throw new InvalidDataException("Fei.WA 色表应包含 256 项。");

        string name = $"HM{number:D2}.wa";
        using var image = File.OpenRead(OriginalFiles.Resolve(directory, name));
        int pixelCount = columns * rows * TileSize * TileSize;
        // The local HM00 ends two pixels early. Other HM files can have two trailing bytes.
        bool shortFirstMap = number == 0 && image.Length == pixelCount - 2;
        if (!shortFirstMap && image.Length != pixelCount && image.Length != pixelCount + 2)
            throw new InvalidDataException($"{name} 长度与地形尺寸不符。");
        var tiles = new byte[pixelCount];
        image.ReadExactly(tiles.AsSpan(0, shortFirstMap ? pixelCount - 2 : pixelCount));
        return new BattleMap(columns, rows, terrain, tiles, palette);
    }

    internal Func<int,int,byte>? ScriptTerrain { get; set; }
    internal byte BaseTerrain(int x,int y) => terrain[2+y*Columns+x];
    public byte TerrainAt(int x,int y) => ScriptTerrain?.Invoke(x,y) ?? BaseTerrain(x,y);

    public byte[] RenderRgb()
    {
        return RenderTiles(tiles,Columns,Rows);
    }

    internal byte[] RenderPatch(string directory,int patch,bool undo = false)
    {
        const string archive = "Nima.wa";
        const int pixels = PatchSize*TileSize*PatchSize*TileSize;
        int entry = 2*(patch-4)+(undo ? 1 : 0);
        using var file = File.OpenRead(OriginalFiles.Resolve(directory,archive));
        var indices = StoredArchive.ReadEntry(file,archive,entry,pixels+2,true);
        if (indices.Length < pixels) throw new InvalidDataException("战场地形图块不完整。");
        return RenderTiles(indices,PatchSize,PatchSize);
    }

    private byte[] RenderTiles(byte[] indices,int columns,int rows)
    {
        int width = columns * TileSize;
        var rgb = new byte[width * rows * TileSize * 3];
        for (int tile = 0; tile < columns * rows; tile++)
        {
            int left = tile % columns * TileSize;
            int top = tile / columns * TileSize;
            for (int y = 0; y < TileSize; y++)
            {
                int source = (tile * TileSize + y) * TileSize;
                int dest = ((top + y) * width + left) * 3;
                for (int x = 0; x < TileSize; x++)
                {
                    int index = indices[source + x];
                    // The two absent HM00 pixels retain index 0, the battle palette's black.
                    int color = index * 3;
                    if (index != 0)
                    {
                        rgb[dest] = palette[color + 1];
                        rgb[dest + 1] = palette[color + 2];
                        rgb[dest + 2] = palette[color];
                    }
                    dest += 3;
                }
            }
        }
        return rgb;
    }
}
