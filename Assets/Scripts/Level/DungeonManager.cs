using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Scene singleton that answers questions about the generated dungeon, such as which room the
/// player is in or where the boss room is. It does not generate anything; <see cref="LevelGeneration"/> does.
/// It indexes the rooms after <see cref="LevelGeneration.Generated"/> and raises <see cref="RoomChanged"/>
/// when the player moves between rooms.
///
/// Not DontDestroyOnLoad on purpose: reloading the scene gives a fresh one.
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
        // In case the dungeon was generated before we subscribed.
        if (!IsReady && generator.Layout != null) HandleGenerated(generator);
    }

    void OnDestroy()
    {
        LevelGeneration.Generated -= HandleGenerated;
        if (Instance == this) Instance = null;
    }

    // Statics survive play sessions when domain reload is off.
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
        if (IsReady) UpdateCurrentRoom();   // raises RoomChanged when the player changes room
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

    public GeneratedRoom GetRoom(Vector2Int gridPos) => roomsByGrid.TryGetValue(gridPos, out var r) ? r : null;

    /// <summary>The room containing a world position, or null if it's outside every room.</summary>
    public GeneratedRoom GetRoomAt(Vector3 worldPos) =>
        generator != null && generator.Layout != null ? GetRoom(generator.WorldToGrid(worldPos)) : null;

    /// <summary>World-space centre of a room.</summary>
    public Vector3 RoomCentre(GeneratedRoom room) =>
        generator.GridToWorld(room.node.gridPos) + (Vector3)(generator.roomSize * 0.5f);
}
