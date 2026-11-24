using System.Collections.Generic;
using UnityEngine;

public enum RoomState { Idle, InCombat, Cleared }

/// <summary>
/// Owns one room's doors and combat state. This is the only thing that should change a room's doors.
///
///   Encounter  --BeginCombat()/CompleteCombat()-->  RoomController  --SetState-->  its Doors
///                                                         |
///                                                         +--Raise()--> RoomEvent assets (UI, audio, XP...)
///
/// <see cref="LevelGeneration"/> adds one to every spawned room and fills in its doors and event channels.
/// In a hand-built scene you can add it yourself; if the door list is empty it collects child Doors.
/// </summary>
[DisallowMultipleComponent]
public sealed class RoomController : MonoBehaviour
{
    [SerializeField] RoomType roomType = RoomType.Normal;

    [Tooltip("Doors this room controls. Filled by LevelGeneration. If empty, child Doors are collected on first use.")]
    [SerializeField] List<Door> doors = new List<Door>();

    [Header("Event channels (optional)")]
    [Tooltip("Raised when combat starts in this room (doors lock).")]
    [SerializeField] RoomEvent combatStarted;
    [Tooltip("Raised when this room's encounter is beaten.")]
    [SerializeField] RoomEvent roomCleared;

    public RoomState State { get; private set; } = RoomState.Idle;
    public RoomType Type => roomType;
    public bool IsCleared => State == RoomState.Cleared;

    public IReadOnlyList<Door> Doors
    {
        get { EnsureDoors(); return doors; }
    }

    /// <summary>Called by the spawner (or a test-scene fallback) to wire the room up.</summary>
    public void Setup(RoomType type, IEnumerable<Door> roomDoors, RoomEvent onCombatStarted, RoomEvent onRoomCleared)
    {
        roomType = type;
        doors.Clear();
        foreach (Door d in roomDoors)
            if (d != null) doors.Add(d);
        combatStarted = onCombatStarted;
        roomCleared = onRoomCleared;
    }

    /// <summary>Start the fight. Does nothing if this room already started or was cleared.</summary>
    public void BeginCombat(bool lockDoors = true)
    {
        if (State != RoomState.Idle) return;
        State = RoomState.InCombat;
        if (lockDoors) LockDoors();
        if (combatStarted != null) combatStarted.Raise(this);
    }

    /// <summary>End the fight. Does nothing if this room was already cleared.</summary>
    public void CompleteCombat(bool openDoors = true)
    {
        if (State == RoomState.Cleared) return;
        State = RoomState.Cleared;
        if (openDoors) UnlockDoors();
        if (roomCleared != null) roomCleared.Raise(this);
    }

    public void LockDoors() => SetDoors(DoorState.Locked);
    public void UnlockDoors() => SetDoors(DoorState.Open);

    void SetDoors(DoorState state)
    {
        foreach (Door door in Doors)
            if (door != null) door.SetState(state);

        if (state == DoorState.Locked) PlayLockSoundOnEntryDoor();
    }

    // All of the room's doors lock at once; only the one the player just came through
    // (the nearest one) plays its lock sound, so it's heard once and right where the player is.
    void PlayLockSoundOnEntryDoor()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p == null) return;

        Door nearest = null;
        float best = float.MaxValue;
        foreach (Door door in Doors)
        {
            if (door == null) continue;
            float d = ((Vector2)door.transform.position - (Vector2)p.transform.position).sqrMagnitude;
            if (d < best) { best = d; nearest = door; }
        }

        if (nearest != null) nearest.PlayLockSound();
    }

    void EnsureDoors()
    {
        doors.RemoveAll(d => d == null);
        if (doors.Count == 0) GetComponentsInChildren(true, doors);
    }

    public override string ToString() => $"{name} ({roomType}, {State})";
}
