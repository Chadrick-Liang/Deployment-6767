using System;
using UnityEngine;

/// <summary>
/// Keeps a room's enemies inactive until the player enters, locks the room
/// during combat, and reopens its doors once every assigned enemy is dead.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class RoomEncounter : MonoBehaviour
{
    [Header("Encounter")]
    [SerializeField] private MobBase[] enemies = Array.Empty<MobBase>();
    [SerializeField] private Door[] arenaDoors = Array.Empty<Door>();

    [Header("Behaviour")]
    [SerializeField] private bool disableEnemiesUntilEntered = true;
    [SerializeField] private bool lockDoorsDuringEncounter = true;
    [SerializeField] private bool reopenDoorsWhenCleared = true;

    public bool Started { get; private set; }
    public bool Cleared { get; private set; }
    public int LivingEnemyCount
    {
        get
        {
            int count = 0;
            foreach (MobBase enemy in enemies)
                if (enemy != null)
                    count++;
            return count;
        }
    }

    private void Awake()
    {
        BoxCollider2D trigger = GetComponent<BoxCollider2D>();
        trigger.isTrigger = true;

        if (!disableEnemiesUntilEntered)
            return;

        foreach (MobBase enemy in enemies)
            if (enemy != null)
                enemy.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (Started && !Cleared && LivingEnemyCount == 0)
            CompleteEncounter();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (IsPlayer(other))
            StartEncounter();
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        // Also handles a player that begins the scene already inside this room.
        if (IsPlayer(other))
            StartEncounter();
    }

    public void StartEncounter()
    {
        if (Started || Cleared)
            return;

        Started = true;

        if (lockDoorsDuringEncounter)
            SetDoors(DoorState.Locked);

        foreach (MobBase enemy in enemies)
            if (enemy != null)
                enemy.gameObject.SetActive(true);

        if (LivingEnemyCount == 0)
            CompleteEncounter();
    }

    private void CompleteEncounter()
    {
        if (Cleared)
            return;

        Cleared = true;

        if (reopenDoorsWhenCleared)
            SetDoors(DoorState.Open);
    }

    private static bool IsPlayer(Collider2D other)
    {
        return other.CompareTag("Player") ||
               (other.attachedRigidbody != null &&
                other.attachedRigidbody.CompareTag("Player"));
    }

    private void SetDoors(DoorState state)
    {
        foreach (Door door in arenaDoors)
            if (door != null)
                door.SetState(state);
    }
}
