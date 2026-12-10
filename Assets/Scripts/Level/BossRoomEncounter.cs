using System;
using UnityEngine;

/// <summary>
/// Starts the boss fight when the player enters the arena. Its <see cref="RoomController"/>
/// locks the doors for the fight and reopens them when the boss dies.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class BossRoomEncounter : MonoBehaviour
{
    [Header("Encounter")]
    [SerializeField] private GameObject bossRoot;

    [Tooltip("Hand-built scenes only: used when no RoomController is found, to make one on this object.")]
    [SerializeField] private Door[] arenaDoors = Array.Empty<Door>();

    private RoomController room;   // found in the parents (or made from Arena Doors in hand-built scenes)
    private MobBase boss;
    private bool started;

    public RoomController Room => room;

    private void Awake()
    {
        BoxCollider2D trigger = GetComponent<BoxCollider2D>();
        trigger.isTrigger = true;

        if (bossRoot == null)
        {
            Debug.LogError("BossRoomEncounter requires a Boss Root.", this);
            enabled = false;
            return;
        }

        room = EncounterRoom.Resolve(this, null, arenaDoors);
        boss = bossRoot.GetComponentInChildren<BossController>(true);
        bossRoot.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {

        UpdatePlayerRoom(other);
        
        if (started || !enabled || !EncounterRoom.IsPlayer(other))
            return;

        started = true;

        if (room != null)
            room.BeginCombat(lockDoors: true);

        if (boss != null)
            boss.OnDied.AddListener(HandleBossDied);

        bossRoot.SetActive(true);
    }

    private void HandleBossDied()
    {
        if (boss != null)
            boss.OnDied.RemoveListener(HandleBossDied);

        if (room != null)
            room.CompleteCombat(true);   // reopen the doors when the boss dies
    }

    // Tells the player's room tracker it is now in this arena.
    private void UpdatePlayerRoom(Collider2D other)
{
    if (!EncounterRoom.IsPlayer(other))
        return;

    PlayerRoomTracker tracker =
        other.GetComponentInParent<PlayerRoomTracker>();

    if (tracker != null)
        tracker.SetCurrentRoom(room);
}

    private void OnDestroy()
    {
        if (boss != null)
            boss.OnDied.RemoveListener(HandleBossDied);
    }
}
