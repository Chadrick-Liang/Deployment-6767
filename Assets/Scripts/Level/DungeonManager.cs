using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scene singleton for runtime questions about the generated dungeon:
/// "which room is the player in?", "where is the boss room?", "what's north of this room?".
///
/// It does NOT generate or spawn anything - <see cref="LevelGeneration"/> still does that.
/// This listens for <see cref="LevelGeneration.Generated"/>, indexes the spawned rooms, and tracks
/// the player's current room. Doors and encounters are left to their own subsystems; they can
/// listen to <see cref="RoomChanged"/> if they need to.
///
/// Scene-scoped on purpose (no DontDestroyOnLoad): a restart reloads the scene and gets a fresh one.
/// Put it on the same GameObject as LevelGeneration.
/// </summary>
[DefaultExecutionOrder(-100)] // Awake before LevelGeneration.Awake so we catch the first Generated event
[DisallowMultipleComponent]
[RequireComponent(typeof(LevelGeneration))]
public sealed class DungeonManager : MonoBehaviour
{
    public static DungeonManager Instance { get; private set; }

    /// <summary>Raised once the rooms are spawned and indexed (and again on every regenerate).</summary>
    public event Action<DungeonManager> DungeonReady;

    /// <summary>Raised when the player moves into a different room. (previous, current); previous may be null.</summary>
    public event Action<GeneratedRoom, GeneratedRoom> RoomChanged;

    [Tooltip("Track which room the player is in and raise RoomChanged.")]
    [SerializeField] bool trackPlayer = true;

    LevelGeneration generator;
    readonly Dictionary<Vector2Int, GeneratedRoom> roomsByGrid = new Dictionary<Vector2Int, GeneratedRoom>();
    Transform player;

    public LevelGeneration Generator => generator;
    public DungeonLayout Layout => generator != null ? generator.Layout : null;
    public IReadOnlyList<GeneratedRoom> Rooms => generator != null ? generator.SpawnedRooms : Array.Empty<GeneratedRoom>();
    public bool IsReady => roomsByGrid.Count > 0;

    public GeneratedRoom StartRoom { get; private set; }
    public GeneratedRoom BossRoom { get; private set; }
    public GeneratedRoom CurrentRoom { get; private set; }

    // ---------------------------------------------------------------- lifecycle

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("[Dungeon] A second DungeonManager was found; removing this one.", this);
            Destroy(this);
            return;
        }
        Instance = this;
        generator = GetComponent<LevelGeneration>();
        LevelGeneration.Generated += HandleGenerated;
    }

    void Start()
    {
        // Covers the case where the dungeon was generated before we subscribed
        // (e.g. generateOnPlay is off and something called Generate() early).
        if (!IsReady && generator.Layout != null) HandleGenerated(generator);
    }

    void OnDestroy()
    {
        LevelGeneration.Generated -= HandleGenerated;
        if (Instance == this) Instance = null;
    }

    // Keeps the singleton correct when "Enter Play Mode Options" disables domain reload.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() => Instance = null;

    void HandleGenerated(LevelGeneration gen)
    {
        if (gen != generator) return; // ignore other generators (e.g. a preview instance)

        roomsByGrid.Clear();
        StartRoom = BossRoom = CurrentRoom = null;

        foreach (GeneratedRoom room in gen.SpawnedRooms)
        {
            if (room == null || room.node == null) continue;
            roomsByGrid[room.node.gridPos] = room;
            if (room.node.type == RoomType.Start) StartRoom = room;
            else if (room.node.type == RoomType.Boss) BossRoom = room;
        }

        DungeonReady?.Invoke(this);
        UpdateCurrentRoom(); // the player may already be standing in the start room
    }

    void Update()
    {
        if (trackPlayer && IsReady) UpdateCurrentRoom();
    }

    void UpdateCurrentRoom()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p == null) return;
            player = p.transform;
        }

        GeneratedRoom room = GetRoomAt(player.position);
        if (room == null || room == CurrentRoom) return; // in a gap / doorway edge: keep the last room

        GeneratedRoom previous = CurrentRoom;
        CurrentRoom = room;
        RoomChanged?.Invoke(previous, room);
    }

    // ---------------------------------------------------------------- queries

    public bool TryGetRoom(Vector2Int gridPos, out GeneratedRoom room) => roomsByGrid.TryGetValue(gridPos, out room);

    public GeneratedRoom GetRoom(Vector2Int gridPos) => roomsByGrid.TryGetValue(gridPos, out var r) ? r : null;

    /// <summary>The room containing a world position, or null if it's outside every room.</summary>
    public GeneratedRoom GetRoomAt(Vector3 worldPos) =>
        generator != null && generator.Layout != null ? GetRoom(generator.WorldToGrid(worldPos)) : null;

    /// <summary>The room connected to <paramref name="room"/> on side <paramref name="dir"/>, or null if that side is a wall.</summary>
    public GeneratedRoom GetNeighbour(GeneratedRoom room, DoorDirection dir)
    {
        if (room == null || room.node == null || !room.node.HasDoor(dir)) return null;
        return GetRoom(room.node.gridPos + RoomNode.ToOffset(dir));
    }

    public IEnumerable<GeneratedRoom> RoomsOfType(RoomType type)
    {
        foreach (GeneratedRoom room in roomsByGrid.Values)
            if (room.node.type == type) yield return room;
    }


    /// <summary>World-space centre of a room (handy for spawning, minimap, teleports).</summary>
    public Vector3 RoomCentre(GeneratedRoom room) =>
        generator.GridToWorld(room.node.gridPos) + (Vector3)(generator.roomSize * 0.5f);
}
