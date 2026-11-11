using UnityEngine;

/// <summary>
/// Starts a boss fight when the player has fully entered the arena, locks the
/// arena doors for the fight, and reopens them when the boss dies.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class BossRoomEncounter : MonoBehaviour
{
    [Header("Encounter")]
    [SerializeField] private GameObject bossRoot;
    [SerializeField] private Door[] arenaDoors;

    [Header("Completion")]
    [SerializeField] private bool reopenDoorsOnBossDeath = true;

    private BossHealth bossHealth;
    private bool started;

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

        bossHealth = bossRoot.GetComponentInChildren<BossHealth>(true);
        bossRoot.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (started || !enabled)
            return;

        bool isPlayer = other.CompareTag("Player") ||
                        (other.attachedRigidbody != null &&
                         other.attachedRigidbody.CompareTag("Player"));
        if (!isPlayer)
            return;

        started = true;
        SetDoors(DoorState.Locked);

        if (bossHealth != null)
            bossHealth.OnDied.AddListener(HandleBossDied);

        bossRoot.SetActive(true);
    }

    private void HandleBossDied()
    {
        if (bossHealth != null)
            bossHealth.OnDied.RemoveListener(HandleBossDied);

        if (reopenDoorsOnBossDeath)
            SetDoors(DoorState.Open);
    }

    private void SetDoors(DoorState state)
    {
        if (arenaDoors == null)
            return;

        foreach (Door door in arenaDoors)
            if (door != null)
                door.SetState(state);
    }

    private void OnDestroy()
    {
        if (bossHealth != null)
            bossHealth.OnDied.RemoveListener(HandleBossDied);
    }
}
