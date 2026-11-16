using System;
using UnityEngine;

/// <summary>
/// Keeps a room's enemies inactive until the player enters, then tells its
/// <see cref="RoomController"/> to lock the doors, and to reopen them once every enemy is dead.
/// The encounter never touches doors directly.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class RoomEncounter : MonoBehaviour
{
    [Header("Encounter")]
    [SerializeField] private MobBase[] enemies = Array.Empty<MobBase>();

    [Tooltip("The room this encounter belongs to. If empty, found in the parents.")]
    [SerializeField] private RoomController room;

    [Tooltip("Hand-built scenes only: used when no RoomController is found, to make one on this object.")]
    [SerializeField] private Door[] arenaDoors = Array.Empty<Door>();

    [Header("Behaviour")]
    [SerializeField] private bool disableEnemiesUntilEntered = true;
    [SerializeField] private bool lockDoorsDuringEncounter = true;
    [SerializeField] private bool reopenDoorsWhenCleared = true;

    public bool Started { get; private set; }
    public bool Cleared { get; private set; }
    public RoomController Room => room;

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

        room = EncounterRoom.Resolve(this, room, arenaDoors);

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
        if (EncounterRoom.IsPlayer(other))
            StartEncounter();
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        // Also handles a player that begins the scene already inside this room.
        if (EncounterRoom.IsPlayer(other))
            StartEncounter();
    }

    public void StartEncounter()
    {
        if (Started || Cleared)
            return;

        Started = true;

        if (room != null)
            room.BeginCombat(lockDoorsDuringEncounter);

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

        if (room != null)
            room.CompleteCombat(reopenDoorsWhenCleared);
    }
}

/// <summary>Shared helpers for encounter components.</summary>
internal static class EncounterRoom
{
    /// <summary>
    /// Find the encounter's room: the assigned one, else a RoomController in the parents, else
    /// (hand-built scenes) a new RoomController on the encounter itself using its legacy door list.
    /// </summary>
    public static RoomController Resolve(Component encounter, RoomController assigned, Door[] legacyDoors)
    {
        if (assigned != null) return assigned;

        RoomController found = encounter.GetComponentInParent<RoomController>();
        if (found != null) return found;

        if (legacyDoors != null && legacyDoors.Length > 0)
        {
            RoomController made = encounter.gameObject.AddComponent<RoomController>();
            made.Setup(RoomType.Normal, legacyDoors, null, null);
            return made;
        }

        Debug.LogWarning($"{encounter.name}: no RoomController found, so no doors will lock. " +
                         "Put the encounter inside a room, or assign Room.", encounter);
        return null;
    }

    public static bool IsPlayer(Collider2D other) =>
        other.CompareTag("Player") ||
        (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag("Player"));
}
