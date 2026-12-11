using System.Collections.Generic;
using Wagang.Original;
using Cell = (int X,int Y);

namespace Wagang.Rules;

internal readonly record struct TerrainChange(Cell Cell,byte Patch,byte Before,byte After);
internal readonly record struct TerrainPicture(byte Patch,bool Undo,int TileIndex);

internal sealed class BattleTerrain(BattleMap map,ScriptWorld world)
{
    private const byte FireTerrain = 26;
    private readonly List<TerrainChange> changes = [];
    private readonly Dictionary<Cell,TerrainPicture> pictures = [];
    internal IReadOnlyList<TerrainChange> Changes => changes;
    internal IReadOnlyDictionary<Cell,TerrainPicture> Pictures => pictures;

    internal byte? RecordedTerrain(Cell cell,int patch)
    {
        int index = FindIndex(cell,patch);
        return index < 0 ? null : changes[index].After;
    }

    private int FindIndex(Cell cell,int patch) =>
        changes.FindIndex(change => change.Cell == cell && change.Patch == patch);

    internal void Apply(Cell cell,TerrainEdit edit)
    {
        byte patch = edit.Patch, terrain = edit.Terrain;
        if (edit.Undo)
        {
            if (edit.WriteOnUndo) world.SetTerrain(cell.X,cell.Y,terrain);
            int index = FindIndex(cell,patch);
            if (index < 0) return;
            terrain = changes[index].Before;
            changes.RemoveAt(index);
        }
        else
        {
            if (patch == 0)
            {
                terrain = FireTerrain;
                changes.RemoveAll(change => change.Cell == cell && change.Patch == patch);
            }
            changes.Add(new(cell,patch,map.TerrainAt(cell.X,cell.Y),terrain));
        }
        world.SetTerrain(cell.X,cell.Y,terrain);
    }

    // Native apply and undo both overwrite the same 3×3 footprint in the map bitmap.
    internal void DrawPatch(Cell center,byte patch,bool undo)
    {
        if (patch is < 4 or 255) return;
        const int size = BattleMap.PatchSize;
        for (int row = 0; row < size; row++)
        for (int column = 0; column < size; column++)
        {
            Cell cell = (center.X+column-size/2,center.Y+row-size/2);
            if (map.Contains(cell)) pictures[cell] = new(patch,undo,size*row+column);
        }
    }

    internal void Restore(TerrainChange[] saved)
    {
        changes.Clear();
        pictures.Clear();
        var oldFireTerrain = new Dictionary<Cell,byte>();
        foreach (var (cell,patch,originalBefore,originalAfter) in saved)
        {
            byte before = originalBefore, after = originalAfter;
            if (oldFireTerrain.Remove(cell,out byte previous) && before == previous) before = FireTerrain;
            if (patch == 0 && after != FireTerrain)
            {
                oldFireTerrain.Add(cell,after);
                after = FireTerrain;
            }
            changes.Add(new(cell,patch,before,after));
            DrawPatch(cell,patch,undo:false);
        }
        foreach (var (cell,oldTerrain) in oldFireTerrain)
            if (map.TerrainAt(cell.X,cell.Y) == oldTerrain) world.SetTerrain(cell.X,cell.Y,FireTerrain);
        // Older saves can contain multiple fire records for one cell. Keep the latest write.
        var fireCells = new HashSet<Cell>();
        changes.Reverse();
        changes.RemoveAll(change => change.Patch == 0 && !fireCells.Add(change.Cell));
        changes.Reverse();
    }
}
