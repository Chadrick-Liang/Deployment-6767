using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Keeps a room's enemies idle (AI off) until the player enters, then has its
/// <see cref="RoomController"/> lock the doors and reopen them once every enemy is dead.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class RoomEncounter : MonoBehaviour
{
    [Header("Encounter")]
    [SerializeField] private MobBase[] enemies = Array.Empty<MobBase>();

    [Tooltip("Seconds after the player enters before the enemies start moving and attacking. " +
             "The doors still lock straight away.")]
    [SerializeField, Min(0f)] private float wakeDelay = 0.75f;

    [Tooltip("Hand-built scenes only: used when no RoomController is found, to make one on this object.")]
    [SerializeField] private Door[] arenaDoors = Array.Empty<Door>();

    private RoomController room;   // found in the parents (or made from Arena Doors in hand-built scenes)

    public bool Started { get; private set; }
    public bool Cleared { get; private set; }
    public RoomController Room => room;
    public float WakeDelay
    {
        get => wakeDelay;
        set => wakeDelay = Mathf.Max(0f, value);
    }

    public int LivingEnemyCount
    {
        get
        {
            int count = 0;
            foreach (MobBase enemy in enemies)
                if (enemy != null && !enemy.IsDead)   // dying mobs still playing their death animation don't count
                    count++;
            return count;
        }
    }

    private void Awake()
    {
        BoxCollider2D trigger = GetComponent<BoxCollider2D>();
        trigger.isTrigger = true;

        room = EncounterRoom.Resolve(this, null, arenaDoors);

        AssignEnemyRooms();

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
        UpdatePlayerRoom(other);

        if (EncounterRoom.IsPlayer(other))
            StartEncounter();
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        UpdatePlayerRoom(other);
        
        // Also catches a player who starts the scene already inside this room.
        if (EncounterRoom.IsPlayer(other))
            StartEncounter();
    }

    /// <summary>
    /// Replaces this encounter's enemies at runtime (used by <see cref="EnemySpawner"/>).
    /// Old enemies (e.g. hand-placed in the prefab) are destroyed. The new ones are active
    /// but their AI stays off until the player enters. Ignored once the fight has started.
    /// </summary>
    public void SetEnemies(IEnumerable<MobBase> newEnemies)
    {
        if (Started)
            return;

        foreach (MobBase old in enemies)
            if (old != null)
                Destroy(old.gameObject);

        enemies = new List<MobBase>(newEnemies).ToArray();

        AssignEnemyRooms();

        foreach (MobBase enemy in enemies)
            if (enemy != null)
                enemy.gameObject.SetActive(true);
    }

    public void StartEncounter()
    {
        if (Started || Cleared)
            return;

        Started = true;

        if (room != null)
            room.BeginCombat(lockDoors: true);

        if (LivingEnemyCount == 0)
        {
            CompleteEncounter();
            return;
        }

        if (wakeDelay > 0f)
            StartCoroutine(WakeEnemiesAfterDelay());
        else
            WakeEnemies();
    }

    private System.Collections.IEnumerator WakeEnemiesAfterDelay()
    {
        // Scaled time, so pause and level-up screens hold the delay too.
        yield return new WaitForSeconds(wakeDelay);
        WakeEnemies();
    }

    private void WakeEnemies()
    {
        foreach (MobBase enemy in enemies)
            if (enemy != null && !enemy.IsDead)
                enemy.ToggleAI = true;
    }

    private void CompleteEncounter()
    {
        if (Cleared)
            return;

        Cleared = true;

        if (room != null)
            room.CompleteCombat(true);   // reopen the doors
    }

    // Tells each enemy which room it belongs to.
    private void AssignEnemyRooms()
{
    foreach (MobBase enemy in enemies)
    {
        if (enemy != null)
            enemy.SetRoom(room);
    }
}

    // Tells the player's room tracker it is now in this room.
    private void UpdatePlayerRoom(Collider2D other)
{
    if (!EncounterRoom.IsPlayer(other))
        return;

    PlayerRoomTracker tracker =
        other.GetComponentInParent<PlayerRoomTracker>();

    if (tracker != null)
        tracker.SetCurrentRoom(room);
}

}

/// <summary>Shared helpers for encounter components.</summary>
internal static class EncounterRoom
{
    /// <summary>
    /// Finds the encounter's room: the assigned one, else a RoomController in the parents, else
    /// (hand-built scenes) a new RoomController on the encounter made from its door list.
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