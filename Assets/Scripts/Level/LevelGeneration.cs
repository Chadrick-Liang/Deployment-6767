using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Builds a dungeon in the scene from a <see cref="DungeonLayout"/>.
/// Layout (pure data) comes from <see cref="DungeonLayoutGenerator"/>; this class only spawns it:
///   - one random room prefab per grid cell, placed edge-to-edge (16x9 stride) so door gaps line up
///   - one Open Door per connection, on the boundary between the two rooms (shared by both)
///   - every unconnected side's gap bricked up with solid wall tiles
///   - a <see cref="GeneratedRoom"/> on each room holding its node data + door references
///
/// Right-click the component header for Generate / New Seed / Clear in edit mode.
/// </summary>
public class LevelGeneration : MonoBehaviour
{
    [Header("Layout")]
    public DungeonSettings settings = new DungeonSettings();
    public int seed = 12345;

    [Header("Play mode")]
    [Tooltip("On play, the dungeon is generated and the Player is moved to the centre of the start room. " +
             "Untick to replay the Seed above (for debugging a layout).")]
    public bool randomSeedOnPlay = true;

    [Header("Prefabs")]
    public List<GameObject> roomPrefabs = new List<GameObject>();
    [Tooltip("Fallback door, rotated to fit each side. Used when the matching prefab below is empty.")]
    public Door doorPrefab;
    [Tooltip("Optional. Door between a room and the one ABOVE/BELOW it (sits in a left-right wall). " +
             "Drawn as-is, not rotated, centred on its pivot on the seam between the two rooms.")]
    public Door upDownDoorPrefab;
    [Tooltip("Optional. Door between a room and the one LEFT/RIGHT of it (sits in an up-down wall). " +
             "Drawn as-is, not rotated, centred on its pivot on the seam between the two rooms.")]
    public Door leftRightDoorPrefab;
    [Tooltip("Optional. Used instead of Up Down Door Prefab for a door into the boss room.")]
    public Door bossUpDownDoorPrefab;
    [Tooltip("Optional. Used instead of Left Right Door Prefab for a door into the boss room.")]
    public Door bossLeftRightDoorPrefab;

    [Header("Chests")]
    [Tooltip("Spawned in the bottom-left corner of a few random rooms each run. Leave empty for no chests.")]
    public GameObject chestPrefab;
    [Tooltip("Every run gets between Min and Max chests (inclusive), each in a different room.")]
    [Min(0)] public int minChests = 2;
    [Min(0)] public int maxChests = 3;
    [Tooltip("Where the chest sits inside a room, in room-local units (origin = room's bottom-left corner).")]
    public Vector2 chestLocalPos = new Vector2(1.75f, 1.6f);
    public bool chestsInStartRoom = false;
    public bool chestsInBossRoom = false;

    [Header("Room event channels (optional, given to every spawned room)")]
    [Tooltip("Raised when combat starts in any room.")]
    public RoomEvent combatStarted;
    [Tooltip("Raised when any room's encounter is beaten.")]
    public RoomEvent roomCleared;

    [Header("Room geometry (matches the Basic Room 9x16 prefabs)")]
    public Vector2 roomSize = new Vector2(16f, 9f);
    [Tooltip("Gap between rooms in world units. Keep 0 so door gaps line up and the player can walk through.")]
    public Vector2 roomSpacing = Vector2.zero;

    [Header("Debug")]
    public bool drawGizmos = true;

    /// <summary>Raised after a dungeon has been spawned. Hook room metadata / encounters here.</summary>
    public static event Action<LevelGeneration> Generated;

    public DungeonLayout Layout { get; private set; }
    public IReadOnlyList<GeneratedRoom> SpawnedRooms => spawned;

    const string RootName = "Generated Dungeon";
    readonly List<GeneratedRoom> spawned = new List<GeneratedRoom>();

    // Door socket positions / wall-gap cells inside a 16x9 room (taken from the existing scene doors).
    // A shared door goes halfway between the two rooms' facing sockets.
    // Indexed by DoorDirection: Up, Right, Down, Left.
    static readonly Vector3[] DoorLocalPos =
    {
        new Vector3(8.5f, 8.42f),
        new Vector3(15.42f, 4.5f),
        new Vector3(8.5f, 0.58f),
        new Vector3(0.58f, 4.5f),
    };
    static readonly Vector3Int[] GapCell =
    {
        new Vector3Int(8, 8, 0), new Vector3Int(15, 4, 0), new Vector3Int(8, 0, 0), new Vector3Int(0, 4, 0)
    };

    void Awake()
    {
        // Awake (not Start) so rooms exist before RoomCamera.Start scans for them.
        if (randomSeedOnPlay) seed = Environment.TickCount;
        Generate();
        MovePlayerToStart();
    }

    [ContextMenu("Generate")]
    public void Generate()
    {
        Clear();
        Layout = DungeonLayoutGenerator.Generate(settings, seed);
        Spawn();
        Debug.Log($"[Dungeon] seed {seed}: {Layout.rooms.Count} rooms in {Layout.attempts} attempt(s), " +
                  $"boss at depth {(Layout.boss != null ? Layout.boss.depth : -1)}.", this);
        Generated?.Invoke(this);
    }

    [ContextMenu("Generate (new seed)")]
    public void GenerateNewSeed()
    {
        seed = new System.Random().Next();
        Generate();
    }

    [ContextMenu("Clear")]
    public void Clear()
    {
        spawned.Clear();
        Transform root = transform.Find(RootName);
        if (root == null) return;
        if (Application.isPlaying) Destroy(root.gameObject);
        else DestroyImmediate(root.gameObject);
    }

    public Vector3 GridToWorld(Vector2Int gridPos)
    {
        Vector2Int origin = Layout != null && Layout.start != null ? Layout.start.gridPos : Vector2Int.zero;
        Vector2 stride = roomSize + roomSpacing;
        return transform.position + new Vector3((gridPos.x - origin.x) * stride.x, (gridPos.y - origin.y) * stride.y, 0f);
    }

    /// <summary>Inverse of <see cref="GridToWorld"/>: which grid cell a world position falls in.</summary>
    public Vector2Int WorldToGrid(Vector3 worldPos)
    {
        Vector2Int origin = Layout != null && Layout.start != null ? Layout.start.gridPos : Vector2Int.zero;
        Vector2 stride = roomSize + roomSpacing;
        Vector3 local = worldPos - transform.position;
        return new Vector2Int(Mathf.FloorToInt(local.x / stride.x) + origin.x,
                              Mathf.FloorToInt(local.y / stride.y) + origin.y);
    }

    public GeneratedRoom GetRoom(Vector2Int gridPos) => spawned.Find(r => r.node.gridPos == gridPos);

    void Spawn()
    {
        if (roomPrefabs.Count == 0 || (doorPrefab == null && (upDownDoorPrefab == null || leftRightDoorPrefab == null)))
        {
            Debug.LogError("[Dungeon] Assign room prefabs and the Door prefab.", this);
            return;
        }

        var root = new GameObject(RootName).transform;
        root.SetParent(transform, false);
        var pick = new System.Random(seed ^ 0x5f3759df); // separate stream so prefab picks don't change the layout

        foreach (RoomNode node in Layout.Rooms)
        {
            GameObject prefab = roomPrefabs[pick.Next(roomPrefabs.Count)];
            GameObject room = InstantiateAsset(prefab, root);
            room.name = $"Room {node.gridPos} {node.type} d{node.depth}";
            room.transform.position = GridToWorld(node.gridPos);

            var gen = room.AddComponent<GeneratedRoom>();
            gen.node = node;
            gen.doors = new Door[4];

            for (int i = 0; i < 4; i++)
                if (!node.HasDoor((DoorDirection)i)) SealGap(room, (DoorDirection)i);

            spawned.Add(gen);
        }

        SpawnDoors(root);

        // Each room's controller owns its doors (shared doors are owned by both rooms).
        // Use one already on the prefab if there is one.
        foreach (GeneratedRoom gen in spawned)
        {
            if (!gen.TryGetComponent(out RoomController controller))
                controller = gen.gameObject.AddComponent<RoomController>();
            controller.Setup(gen.node.type, gen.doors, combatStarted, roomCleared);
            gen.controller = controller;
            MarkDirty(controller);
        }

        SpawnChests();
    }

    /// <summary>
    /// Pick a random number of chests (minChests..maxChests) and put each one in a different
    /// random eligible room (Normal rooms, plus Start/Boss if allowed), so every run is guaranteed
    /// that many chests. Uses its own random stream so it doesn't change the layout or room picks.
    /// </summary>
    void SpawnChests()
    {
        if (chestPrefab == null) return;

        var eligible = spawned.FindAll(r =>
            r.node.type == RoomType.Normal ||
            (r.node.type == RoomType.Start && chestsInStartRoom) ||
            (r.node.type == RoomType.Boss && chestsInBossRoom));

        var rng = new System.Random(seed ^ 0x2c1b3c6d);
        int lo = Mathf.Min(minChests, maxChests), hi = Mathf.Max(minChests, maxChests);
        int count = Mathf.Min(rng.Next(lo, hi + 1), eligible.Count);
        if (count < lo)
            Debug.LogWarning($"[Dungeon] Only {eligible.Count} rooms can hold a chest; spawning {count} instead of at least {lo}.", this);

        // Partial shuffle: the first `count` rooms after this are a uniform random pick.
        for (int i = 0; i < count; i++)
        {
            int j = rng.Next(i, eligible.Count);
            GeneratedRoom tmp = eligible[i]; eligible[i] = eligible[j]; eligible[j] = tmp;

            GeneratedRoom room = eligible[i];
            GameObject chest = InstantiateAsset(chestPrefab, room.transform);
            chest.name = "Chest";
            chest.transform.localPosition = chestLocalPos;
            room.chest = chest;
        }

        Debug.Log($"[Dungeon] {count} chest(s) placed.", this);
    }

    /// <summary>
    /// One door per connection, placed on the boundary between the two rooms and shared by both:
    /// it's in both rooms' <see cref="GeneratedRoom.doors"/> (on opposite sides), so either room can lock it.
    /// Doors are parented under a "Doors" object rather than either room.
    /// </summary>
    void SpawnDoors(Transform root)
    {
        var doorRoot = new GameObject("Doors").transform;
        doorRoot.SetParent(root, false);

        // Only look Up and Right from each room, so every connection is handled once.
        foreach (DoorDirection dir in new[] { DoorDirection.Up, DoorDirection.Right })
        {
            DoorDirection opposite = Door.Opposite(dir);

            foreach (GeneratedRoom a in spawned)
            {
                if (!a.node.HasDoor(dir)) continue;
                GeneratedRoom b = GetRoom(a.node.gridPos + RoomNode.ToOffset(dir));
                if (b == null) continue;

                // Halfway between where each room's own door socket would be = the shared wall line.
                Vector3 socketA = a.transform.TransformPoint(DoorLocalPos[(int)dir]);
                Vector3 socketB = b.transform.TransformPoint(DoorLocalPos[(int)opposite]);

                bool bossDoor = a.node.type == RoomType.Boss || b.node.type == RoomType.Boss;
                Door bossDedicated = dir == DoorDirection.Up ? bossUpDownDoorPrefab : bossLeftRightDoorPrefab;
                Door dedicated = bossDoor && bossDedicated != null
                    ? bossDedicated
                    : dir == DoorDirection.Up ? upDownDoorPrefab : leftRightDoorPrefab;
                Door prefab = dedicated != null ? dedicated : doorPrefab;
                if (prefab == null)
                {
                    Debug.LogError($"[Dungeon] No door prefab for a {(dir == DoorDirection.Up ? "up/down" : "left/right")} connection.", this);
                    continue;
                }

                Door door = InstantiateAsset(prefab.gameObject, doorRoot).GetComponent<Door>();
                door.name = $"{(bossDoor ? "Boss Door" : "Door")} {a.node.gridPos}-{b.node.gridPos}";
                if (dedicated != null) door.rotateToDirection = false; // already drawn for this orientation
                door.transform.position = (socketA + socketB) * 0.5f;
                door.direction = dir;
                door.SetState(DoorState.Open);
                MarkDirty(door);

                a.doors[(int)dir] = door;
                b.doors[(int)opposite] = door;
            }
        }
    }

    /// <summary>
    /// Brick up an unused door gap. The gap is 3 cells wide: wall tiles with no collider, plus a
    /// walkway tile on the Floor layer. On every tilemap layer of the room, copy whatever sits two
    /// cells further along the same wall (solid wall on Walls, nothing on Floor) into the gap cells.
    /// </summary>
    static void SealGap(GameObject room, DoorDirection dir)
    {
        Vector3Int gap = GapCell[(int)dir];
        bool horizontal = dir == DoorDirection.Up || dir == DoorDirection.Down;
        Vector3Int step = horizontal ? Vector3Int.right : Vector3Int.up;

        foreach (Tilemap tm in room.GetComponentsInChildren<Tilemap>())
        {
            Vector3Int src = gap + step * 2;
            if (!tm.HasTile(src) && tm.HasTile(gap - step * 2)) src = gap - step * 2;
            TileBase tile = tm.GetTile(src);
            Matrix4x4 m = tm.GetTransformMatrix(src);
            Color c = tm.GetColor(src);
            for (int k = -1; k <= 1; k++)
            {
                Vector3Int cell = gap + step * k;
                tm.SetTile(cell, tile);
                if (tile != null) { tm.SetTransformMatrix(cell, m); tm.SetColor(cell, c); }
            }
        }
    }

    void MovePlayerToStart()
    {
        GameObject body = GameObject.FindWithTag("Player");
        if (body == null || Layout?.start == null) return;
        Vector3 target = GridToWorld(Layout.start.gridPos) + new Vector3(roomSize.x * 0.5f, roomSize.y * 0.5f, 0f);
        Transform mover = body.transform.root;              // move the whole Player, not just the tagged child
        Vector3 offset = body.transform.position - mover.position;
        target.z = body.transform.position.z;
        mover.position = target - offset;
        Physics2D.SyncTransforms();
    }

    static GameObject InstantiateAsset(GameObject prefab, Transform parent)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying)
            return (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
#endif
        return Instantiate(prefab, parent);
    }

    static void MarkDirty(UnityEngine.Object o)
    {
#if UNITY_EDITOR
        if (!Application.isPlaying) EditorUtility.SetDirty(o);
#endif
    }

    void OnDrawGizmos()
    {
        if (!drawGizmos || Layout == null) return;
        int maxDepth = 1;
        foreach (RoomNode n in Layout.Rooms) maxDepth = Mathf.Max(maxDepth, n.depth);

        foreach (RoomNode n in Layout.Rooms)
        {
            Vector3 c = GridToWorld(n.gridPos) + (Vector3)(roomSize * 0.5f);
            Gizmos.color = n.type == RoomType.Start ? Color.green
                         : n.type == RoomType.Boss ? Color.red
                         : Color.Lerp(Color.cyan, Color.magenta, n.depth / (float)maxDepth);
            Gizmos.DrawWireCube(c, new Vector3(roomSize.x - 1f, roomSize.y - 1f, 0f));
            if (n.isDeadEnd) Gizmos.DrawWireSphere(c, 1f);

            Gizmos.color = Color.white;
            foreach (RoomNode o in n.connections) Gizmos.DrawLine(c, GridToWorld(o.gridPos) + (Vector3)(roomSize * 0.5f));
        }
    }
}
