using UnityEngine;

/// <summary>
/// All the art choices for the minimap. Swap the asset to reskin the map; no code changes.
///
/// The tiles are a "dual grid" wall set: each tile sits on a wall corner/junction, not inside a room.
/// The white line through a tile is a wall, and the navy on both sides is room floor, so two rooms
/// next to each other share one wall line. A tile is picked by which directions a wall leaves its centre:
///   index = Up(1) + Right(2) + Down(4) + Left(8)
///   e.g. 6 = Right+Down (a room's top-left corner), 10 = Right+Left (horizontal wall), 15 = crossing.
/// Single-direction tiles (1, 2, 4, 8) can't occur around closed rooms, so they can stay empty.
/// </summary>
[CreateAssetMenu(
    fileName = "NewMinimapTileSet",
    menuName = "UI/Minimap Tile Set"
)]
public class MinimapTileSet : ScriptableObject
{
    [Header("Walls")]
    [Tooltip("Indexed by the wall directions leaving the tile's centre: Up=1, Right=2, Down=4, Left=8. " +
             "3 = Up+Right, 5 = Up+Down, 6 = Right+Down, 9 = Up+Left, 10 = Right+Left, 12 = Down+Left, 15 = all.")]
    public Sprite[] byWallMask = new Sprite[16];

    [Tooltip("Plain room floor (inside a room, no wall).")]
    public Sprite floor;

    [Header("Doors (on the wall between two connected rooms)")]
    [Tooltip("Door in a wall that runs left-right, i.e. between a room and the one above/below it.")]
    public Sprite doorInHorizontalWall;
    [Tooltip("Door in a wall that runs up-down, i.e. between a room and the one left/right of it.")]
    public Sprite doorInVerticalWall;

    [Header("Room markers (replace the floor tile in the room's centre)")]
    public Sprite startIcon;
    public Sprite bossIcon;
    [Tooltip("Shown in the player's room (unless it has a start/boss icon).")]
    public Sprite currentMarker;
    [Tooltip("Optional. Shown in visited rooms whose fight is over (or that had none).")]
    public Sprite clearedMarker;

    [Header("Colours (multiplied with the sprites)")]
    public Color visited = Color.white;
    [Tooltip("A room next to one you've visited: you know it's there, but haven't been in.")]
    public Color seen = new Color(0.55f, 0.58f, 0.7f, 1f);
    [Tooltip("A room whose doors are locked for a fight.")]
    public Color inCombat = new Color(1f, 0.55f, 0.5f, 1f);

    public Sprite GetWall(int mask) =>
        byWallMask != null && mask >= 0 && mask < byWallMask.Length ? byWallMask[mask] : null;

    public Sprite GetTypeIcon(RoomType type) => type switch
    {
        RoomType.Start => startIcon,
        RoomType.Boss => bossIcon,
        _ => null
    };

    /// <summary>Pixel width of one tile, used to warn about uneven (non-multiple) cell sizes.</summary>
    public int TilePixelSize => floor != null ? Mathf.RoundToInt(floor.rect.width) : 0;

    void OnValidate()
    {
        if (byWallMask == null || byWallMask.Length != 16)
            System.Array.Resize(ref byWallMask, 16);
    }
}
