using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD minimap. Reads dungeon data only; it never touches rooms, doors or tilemaps in the scene.
///
///   DungeonManager.DungeonReady  -> build the map
///   DungeonManager.RoomChanged   -> visit the room (reveal neighbours), follow it if the map scrolls
///   OnCombatStarted / OnRoomCleared (RoomEvent assets) -> tint a room while its doors are locked
///
/// Drawn in two layers:
///   Tiles    - "dual grid" walls + floor. Each room covers Room Tiles Wide x High tiles; tiles sit on the
///              points where room edges meet. For each point we look at the four room-cells around it: a
///              wall runs between cells of different rooms (or a room and nothing), which picks the wall
///              piece. Neighbouring rooms share one wall.
///   Overlays - doors (middle of the wall between connected rooms) and room icons (exact room centre),
///              drawn on top, so they stay centred for odd room sizes too.
///
/// Put it on a UI object; it becomes the map window (anything outside is clipped).
/// Everything is created at runtime, so no prefab is needed.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class MinimapView : MonoBehaviour
{
    [SerializeField] MinimapTileSet tileSet;

    [Header("Size")]
    [Tooltip("Largest on-screen size of one tile, in canvas units. Use a multiple of the tile art (8px) so pixels stay crisp.")]
    [SerializeField, Min(1)] int cellSize = 16;

    [Tooltip("Smallest on-screen size of one tile, in canvas units (a multiple of the tile art). Fit mode never " +
             "shrinks below this; a map that doesn't fit at this size scrolls instead, so big stages stay readable.")]
    [SerializeField, Min(1)] int minCellSize = 16;

    [Tooltip("Shrink the tiles (in whole multiples of the art, so pixels stay crisp) until the whole map fits " +
             "inside this window, and keep it still. If that would make the map much smaller than the window " +
             "(or it doesn't fit even at 1x), the map scrolls instead.")]
    [SerializeField] bool fitWholeMap = true;

    [Tooltip("Empty space between the map and the window edge, in canvas units (fit mode).")]
    [SerializeField, Min(0)] int padding = 4;

    [Tooltip("Tiles per room, across. Any size from 2 up; odd sizes work too.")]
    [SerializeField, Min(2)] int roomTilesWide = 2;
    [Tooltip("Tiles per room, up. Any size from 2 up; odd sizes work too.")]
    [SerializeField, Min(2)] int roomTilesHigh = 2;

    [Tooltip("Room icon size, in tiles. Whole numbers keep pixels crisp. " +
             "Keep it below the room size so it doesn't cover the walls (e.g. 1-2 for 3x3 rooms).")]
    [SerializeField, Min(1)] int iconTiles = 1;

    [Tooltip("Player marker (the tile set's Current Marker) size, in tiles. It's drawn above everything, " +
             "so in the start/boss room it covers that room's icon.")]
    [SerializeField, Min(1)] int playerMarkerTiles = 1;

    [Header("Scrolling (only when the map doesn't fit)")]
    [Tooltip("Keep the player's room in the middle of the window. Off = the start room stays in the middle.")]
    [SerializeField] bool followCurrentRoom = true;

    [Tooltip("Seconds to slide to a new room. 0 = snap. Uses unscaled time, because RoomCamera can pause time during room transitions.")]
    [SerializeField, Min(0f)] float followTime = 0.2f;

    [Header("Discovery")]
    [Tooltip("Visiting a room shows the rooms connected to it (dimmed).")]
    [SerializeField] bool revealNeighbours = true;
    [Tooltip("Show the boss/start icons on rooms you've only seen, not visited.")]
    [SerializeField] bool showIconsOnSeenRooms = true;

    [Header("Event channel (optional, use the same asset as LevelGeneration)")]
    [Tooltip("Marks rooms as cleared, for the tile set's Cleared Marker (if it has one).")]
    [SerializeField] RoomEvent roomCleared;

    const int Up = 1, Right = 2, Down = 4, Left = 8;

    struct DoorOverlay
    {
        public Vector2Int a, b;          // the two connected rooms
        public bool inHorizontalWall;    // rooms are above/below each other
        public MinimapCell cell;
    }

    RectTransform content, tileLayer, overlayLayer;
    MinimapState state;
    Vector2 origin;      // map point drawn at the window centre (map middle, or the start room when scrolling)
    int tileSize;        // on-screen tile size actually used for this map
    bool scrolling;      // true when the map is too big to fit and follows the player instead

    readonly Dictionary<Vector2Int, MinimapCell> tiles = new Dictionary<Vector2Int, MinimapCell>();
    readonly Dictionary<Vector2Int, MinimapCell> icons = new Dictionary<Vector2Int, MinimapCell>();
    readonly List<DoorOverlay> doors = new List<DoorOverlay>();
    MinimapCell playerMarker;
    readonly List<Vector2Int> changed = new List<Vector2Int>();

    DungeonManager manager;
    Vector2 slideFrom, slideTo;
    float slideT = 1f;
    bool drawnWithGodMode;   // PlayerHealth.GodMode when the map was last drawn (god mode shows every room)

    public MinimapState State => state;

    // ---------------------------------------------------------------- lifecycle

    void Awake()
    {
        if (GetComponent<RectMask2D>() == null && GetComponent<Mask>() == null)
            gameObject.AddComponent<RectMask2D>(); // clip the map to this window

        content = CreateLayer("Content", transform);
        tileLayer = CreateLayer("Tiles", content);       // created first = drawn underneath
        overlayLayer = CreateLayer("Overlays", content); // doors and icons on top
    }

    static RectTransform CreateLayer(string name, Transform parent)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.zero;
        return rt;
    }

    void OnEnable()
    {
        if (roomCleared != null) roomCleared.Register(HandleRoomCleared);
        Subscribe();
    }

    void Start()
    {
        if (tileSet == null)
            Debug.LogWarning("[Minimap] No Tile Set assigned; nothing will be drawn.", this);

        Subscribe(); // in case DungeonManager.Instance didn't exist yet during OnEnable
        if (manager == null)
        {
            Debug.LogWarning("[Minimap] No DungeonManager in the scene, so there's nothing to draw.", this);
            return;
        }

        // The dungeon is generated in LevelGeneration.Awake, usually before this object's OnEnable,
        // so DungeonReady has probably already fired. Build from what's there.
        if (manager.IsReady && state == null) Build();
    }

    void OnDisable()
    {
        if (roomCleared != null) roomCleared.Unregister(HandleRoomCleared);
        if (manager != null)
        {
            manager.DungeonReady -= HandleDungeonReady;
            manager.RoomChanged -= HandleRoomChanged;
            manager = null;
        }
    }

    void Subscribe()
    {
        if (manager != null || DungeonManager.Instance == null) return;
        manager = DungeonManager.Instance;
        manager.DungeonReady += HandleDungeonReady;
        manager.RoomChanged += HandleRoomChanged;
    }

    void Update()
    {
        // God mode can be toggled from the pause menu at any time: redraw so the whole map appears / hides again.
        if (state != null && PlayerHealth.GodMode != drawnWithGodMode) RefreshAll();

        if (slideT >= 1f) return;
        slideT = Mathf.Min(1f, slideT + Time.unscaledDeltaTime / Mathf.Max(0.0001f, followTime));
        content.anchoredPosition = Vector2.Lerp(slideFrom, slideTo, Mathf.SmoothStep(0f, 1f, slideT));
    }

    // ---------------------------------------------------------------- building

    /// <summary>Throw away the current map and draw the current dungeon from scratch.</summary>
    public void Build()
    {
        Clear();

        DungeonLayout layout = manager != null ? manager.Layout : null;
        if (layout == null || layout.start == null) return;

        state = new MinimapState(layout);

        // Every point on or inside a room's outline gets a tile. Shared edges are listed once.
        var points = new HashSet<Vector2Int>();
        Vector2Int minPoint = new Vector2Int(int.MaxValue, int.MaxValue);
        Vector2Int maxPoint = new Vector2Int(int.MinValue, int.MinValue);
        foreach (RoomNode node in layout.Rooms)
        {
            Vector2Int min = RoomMinPoint(node.gridPos);
            for (int x = 0; x <= roomTilesWide; x++)
                for (int y = 0; y <= roomTilesHigh; y++)
                    points.Add(min + new Vector2Int(x, y));
            minPoint = Vector2Int.Min(minPoint, min);
            maxPoint = Vector2Int.Max(maxPoint, min + new Vector2Int(roomTilesWide, roomTilesHigh));
        }

        ChooseScale(minPoint, maxPoint, layout.start.gridPos);

        foreach (Vector2Int p in points)
            tiles[p] = MinimapCell.Create(tileLayer, $"Tile {p}", ToMapPosition(p), tileSize);

        // Overlays: one door per connection (each pair once: look Right and Up only), one icon slot per room.
        foreach (RoomNode node in layout.Rooms)
        {
            if (node.HasDoor(DoorDirection.Right)) AddDoor(node.gridPos, node.gridPos + Vector2Int.right, false);
            if (node.HasDoor(DoorDirection.Up)) AddDoor(node.gridPos, node.gridPos + Vector2Int.up, true);

            icons[node.gridPos] = MinimapCell.Create(overlayLayer, $"Icon {node.gridPos}",
                ToMapPosition(RoomCentre(node.gridPos)), tileSize * iconTiles);
        }

        // Created last, so it's drawn above every icon. Moved to the player's room on each refresh.
        playerMarker = MinimapCell.Create(overlayLayer, "Player Marker", Vector2.zero, tileSize * playerMarkerTiles);

        RefreshAll();   // only the start room (and its neighbours, once visited) shows; RevealAll() is for a map item

        content.anchoredPosition = Vector2.zero;
        slideT = 1f;
        if (manager.CurrentRoom != null) Visit(manager.CurrentRoom, snap: true);
    }

    void AddDoor(Vector2Int a, Vector2Int b, bool inHorizontalWall)
    {
        if (!state.Contains(b)) return;

        // Middle of the shared wall: on the edge between the rooms, halfway along it.
        Vector2 aMin = RoomMinPoint(a);
        Vector2 mid = inHorizontalWall
            ? new Vector2(aMin.x + roomTilesWide * 0.5f, aMin.y + roomTilesHigh)
            : new Vector2(aMin.x + roomTilesWide, aMin.y + roomTilesHigh * 0.5f);

        doors.Add(new DoorOverlay
        {
            a = a,
            b = b,
            inHorizontalWall = inHorizontalWall,
            cell = MinimapCell.Create(overlayLayer, $"Door {a}-{b}", ToMapPosition(mid), tileSize),
        });
    }

    void Clear()
    {
        foreach (MinimapCell c in tiles.Values) if (c != null) Destroy(c.gameObject);
        foreach (MinimapCell c in icons.Values) if (c != null) Destroy(c.gameObject);
        foreach (DoorOverlay d in doors) if (d.cell != null) Destroy(d.cell.gameObject);
        if (playerMarker != null) Destroy(playerMarker.gameObject);
        tiles.Clear();
        icons.Clear();
        doors.Clear();
        playerMarker = null;
        state = null;
    }

    /// <summary>
    /// Fit mode: the biggest tile size (a whole multiple of the art) that fits the whole map in the window,
    /// clamped between Min Cell Size and Cell Size, so every stage is drawn at a similar size:
    ///   - fits at a size inside the range -> that size, centred and still;
    ///   - small map that would fit even bigger -> capped at Cell Size, centred and still;
    ///   - big map that would need less than Min Cell Size -> Min Cell Size, scrolling with the player.
    /// The fit uses every room, not just discovered ones, so the map never jumps or rescales while exploring.
    /// </summary>
    void ChooseScale(Vector2Int minPoint, Vector2Int maxPoint, Vector2Int startRoom)
    {
        int art = tileSet != null && tileSet.TilePixelSize > 0 ? tileSet.TilePixelSize : 1;
        int Crisp(int size) => Mathf.Max(art, size / art * art);   // round down to a whole multiple of the art
        int max = Crisp(cellSize);
        int min = Mathf.Min(Crisp(minCellSize), max);

        tileSize = max;
        scrolling = true;

        if (fitWholeMap)
        {
            RectTransform window = (RectTransform)transform;
            Canvas.ForceUpdateCanvases();   // make sure the window has its final size before we measure it
            Vector2 inner = window.rect.size - Vector2.one * (padding * 2);
            Vector2Int count = maxPoint - minPoint + Vector2Int.one; // each point's tile is centred on it
            int fit = Mathf.FloorToInt(Mathf.Min(inner.x / count.x, inner.y / count.y));

            if (fit >= min)
            {
                tileSize = Mathf.Clamp(Crisp(fit), min, max);
                scrolling = false;
            }
            else
            {
                tileSize = min;   // too big to fit at a readable size: keep the size, scroll instead
            }
        }

        origin = scrolling ? RoomCentre(startRoom) : (Vector2)(minPoint + maxPoint) * 0.5f;
    }

    Vector2Int RoomMinPoint(Vector2Int room) => new Vector2Int(room.x * roomTilesWide, room.y * roomTilesHigh);
    Vector2 RoomCentre(Vector2Int room) => (Vector2)RoomMinPoint(room) + new Vector2(roomTilesWide, roomTilesHigh) * 0.5f;
    Vector2 ToMapPosition(Vector2 point) => (point - origin) * tileSize;

    // ---------------------------------------------------------------- events

    void HandleDungeonReady(DungeonManager _) => Build();

    void HandleRoomChanged(GeneratedRoom previous, GeneratedRoom current)
    {
        if (state == null) { Build(); return; } // Build visits the current room itself
        Visit(current, snap: false);
    }

    void HandleRoomCleared(RoomController room) => SetStatus(room, MinimapRoomStatus.Cleared);

    void Visit(GeneratedRoom room, bool snap)
    {
        if (state == null || room == null || room.node == null) return;
        Vector2Int pos = room.node.gridPos;

        changed.Clear();
        state.Visit(pos, changed, revealNeighbours);

        // Rooms with nothing to fight never raise OnRoomCleared, so count them as cleared on arrival.
        // Checked now rather than at build time: EnemySpawner adds encounters a physics step after generation.
        if (state.GetStatus(pos) == MinimapRoomStatus.Idle && !HasEncounter(room))
            state.SetStatus(pos, MinimapRoomStatus.Cleared, changed);

        RefreshAll();
        if (scrolling && followCurrentRoom) SlideTo(pos, snap);
    }

    void SetStatus(RoomController room, MinimapRoomStatus status)
    {
        if (state == null || room == null || !room.TryGetComponent(out GeneratedRoom gen) || gen.node == null) return;
        changed.Clear();
        state.SetStatus(gen.node.gridPos, status, changed);
        if (changed.Count > 0) RefreshAll();
    }

    static bool HasEncounter(GeneratedRoom room) =>
        room.GetComponentInChildren<RoomEncounter>(true) != null ||
        room.GetComponentInChildren<BossRoomEncounter>(true) != null;

    void SlideTo(Vector2Int roomPos, bool snap)
    {
        slideTo = -ToMapPosition(RoomCentre(roomPos));
        if (snap || followTime <= 0f)
        {
            content.anchoredPosition = slideTo;
            slideT = 1f;
            return;
        }
        slideFrom = content.anchoredPosition;
        slideT = 0f;
    }

    /// <summary>Show every room as at least Seen (map item / debug).</summary>
    public void RevealAll()
    {
        if (state == null) return;
        changed.Clear();
        state.RevealAll(changed);
        RefreshAll();
    }

    // ---------------------------------------------------------------- drawing

    // A map has a few dozen rooms at most, so redrawing everything on a change is cheap and keeps this simple.
    void RefreshAll()
    {
        changed.Clear();
        drawnWithGodMode = PlayerHealth.GodMode;
        if (tileSet == null) return;

        foreach (KeyValuePair<Vector2Int, MinimapCell> pair in tiles)
            DrawTile(pair.Key, pair.Value);

        foreach (DoorOverlay door in doors)
        {
            Vector2Int? a = Known(door.a), b = Known(door.b);
            Sprite sprite = a == null && b == null ? null
                : door.inHorizontalWall ? tileSet.doorInHorizontalWall : tileSet.doorInVerticalWall;
            door.cell.Apply(sprite, ColourFor(a, b));
        }

        foreach (KeyValuePair<Vector2Int, MinimapCell> pair in icons)
        {
            Vector2Int? room = Known(pair.Key);
            pair.Value.Apply(room.HasValue ? IconFor(pair.Key) : null, ColourFor(room));
        }

        if (playerMarker != null)
        {
            bool show = state.Current.HasValue && tileSet.currentMarker != null;
            if (show) playerMarker.MoveTo(ToMapPosition(RoomCentre(state.Current.Value)));
            playerMarker.Apply(show ? tileSet.currentMarker : null, Color.white);
        }
    }

    void DrawTile(Vector2Int p, MinimapCell cell)
    {
        // The four room-cells around this point (null = no room, or a room the player doesn't know about).
        Vector2Int? nw = KnownRoomAt(p.x - 1, p.y);
        Vector2Int? ne = KnownRoomAt(p.x, p.y);
        Vector2Int? sw = KnownRoomAt(p.x - 1, p.y - 1);
        Vector2Int? se = KnownRoomAt(p.x, p.y - 1);

        if (nw == null && ne == null && sw == null && se == null)
        {
            cell.Apply(null, Color.white);
            return;
        }

        // A wall runs between two neighbouring cells that belong to different rooms.
        int mask = 0;
        if (nw != ne) mask |= Up;
        if (ne != se) mask |= Right;
        if (sw != se) mask |= Down;
        if (nw != sw) mask |= Left;

        cell.Apply(mask == 0 ? tileSet.floor : tileSet.GetWall(mask), ColourFor(nw, ne, sw, se));
    }

    Sprite IconFor(Vector2Int room)
    {
        RoomNode node = state.GetNode(room);
        bool visited = state.GetVisibility(room) == MinimapVisibility.Visited;

        Sprite typeIcon = tileSet.GetTypeIcon(node.type);
        if (typeIcon != null && (visited || showIconsOnSeenRooms)) return typeIcon;
        if (visited && state.GetStatus(room) == MinimapRoomStatus.Cleared) return tileSet.clearedMarker;
        return null;
    }

    Color ColourFor(params Vector2Int?[] rooms)
    {
        foreach (Vector2Int? r in rooms)
            if (r.HasValue && state.GetVisibility(r.Value) == MinimapVisibility.Visited)
                return tileSet.visited;
        return tileSet.seen;
    }

    /// <summary>The room, if it exists and the player knows about it (god mode: every room).</summary>
    Vector2Int? Known(Vector2Int room) =>
        state.Contains(room) && (PlayerHealth.GodMode || state.GetVisibility(room) != MinimapVisibility.Hidden)
            ? room : (Vector2Int?)null;

    /// <summary>The room owning tile-cell (x, y), if it exists and the player knows about it.</summary>
    Vector2Int? KnownRoomAt(int x, int y) =>
        Known(new Vector2Int(FloorDiv(x, roomTilesWide), FloorDiv(y, roomTilesHigh)));

    static int FloorDiv(int a, int b) => Mathf.FloorToInt((float)a / b);

    void OnValidate()
    {
        if (iconTiles >= Mathf.Min(roomTilesWide, roomTilesHigh))
            Debug.LogWarning($"[Minimap] Icon Tiles ({iconTiles}) is as big as the room, so icons will cover the walls. " +
                             $"Use at most {Mathf.Min(roomTilesWide, roomTilesHigh) - 1}.", this);

        if (tileSet == null) return;
        int px = tileSet.TilePixelSize;
        if (px > 0 && cellSize % px != 0)
            Debug.LogWarning($"[Minimap] Cell Size {cellSize} isn't a multiple of the {px}px tiles, so pixels will look uneven. " +
                             $"Try {Mathf.Max(px, Mathf.RoundToInt((float)cellSize / px) * px)}.", this);
    }
}
