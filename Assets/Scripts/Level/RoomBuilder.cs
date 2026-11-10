using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Rebuilds a rectangular room's Floor + Walls tilemaps from a few settings.
/// Change the values in the Inspector, then right-click the component header → "Build Room".
/// The Decor tilemap is never touched, so anything you paint there by hand is kept.
/// Coordinates are in tiles, origin = bottom-left of the room, Y goes up.
/// </summary>
public class RoomBuilder : MonoBehaviour
{
    [Header("Room size (tiles)")]
    public int width = 32;
    public int height = 18;

    [Header("Target tilemaps")]
    public Tilemap floor;
    public Tilemap walls;

    [Header("Floor")]
    public TileBase plainFloor;
    public TileBase gridFloor;
    [Tooltip("Areas that use the grid-panel floor instead of plain floor.")]
    public RectInt[] gridFloorAreas = { new RectInt(14, 4, 14, 10) };

    [Header("Walls — 9-slice order: TL, T, TR, L, Centre, R, BL, B, BR")]
    public TileBase[] outerWall = new TileBase[9];
    public TileBase[] innerWall = new TileBase[9];
    [Tooltip("Adds a second bevel ring inside the outer wall (thicker walls).")]
    public bool doubleWall = true;

    [Header("Pits (cut into the floor)")]
    public TileBase[] pit = new TileBase[9];
    public RectInt[] pits = { new RectInt(4, 4, 9, 10) };

    [ContextMenu("Build Room")]
    public void Build()
    {
        if (floor == null || walls == null) { Debug.LogWarning("RoomBuilder: assign Floor and Walls tilemaps."); return; }
        floor.ClearAllTiles();
        walls.ClearAllTiles();

        for (int x = 0; x < width; x++)
            for (int y = 0; y < height; y++)
                floor.SetTile(new Vector3Int(x, y, 0), plainFloor);

        if (gridFloor != null)
            foreach (var a in gridFloorAreas)
                for (int x = a.xMin; x < a.xMax; x++)
                    for (int y = a.yMin; y < a.yMax; y++)
                        floor.SetTile(new Vector3Int(x, y, 0), gridFloor);

        foreach (var p in pits) NineSlice(floor, p, pit, true);

        NineSlice(walls, new RectInt(0, 0, width, height), outerWall, false);
        if (doubleWall) NineSlice(walls, new RectInt(1, 1, width - 2, height - 2), innerWall, false);

        floor.CompressBounds();
        walls.CompressBounds();
    }

    static void NineSlice(Tilemap tm, RectInt r, TileBase[] t, bool fillCentre)
    {
        if (t == null || t.Length < 9) return;
        for (int x = r.xMin; x < r.xMax; x++)
            for (int y = r.yMin; y < r.yMax; y++)
            {
                int row = y == r.yMax - 1 ? 0 : (y == r.yMin ? 2 : 1); // 0 = top
                int col = x == r.xMin ? 0 : (x == r.xMax - 1 ? 2 : 1);
                if (row == 1 && col == 1 && !fillCentre) continue;
                tm.SetTile(new Vector3Int(x, y, 0), t[row * 3 + col]);
            }
    }
}
