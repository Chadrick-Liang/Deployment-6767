using System;
using UnityEngine;

/// <summary>
/// Starts a boss fight when the player enters the arena, then tells its <see cref="RoomController"/>
/// to lock the doors for the fight and to reopen them when the boss dies.
/// The encounter never touches doors directly.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider2D))]
public sealed class BossRoomEncounter : MonoBehaviour
{
    [Header("Encounter")]
    [SerializeField] private GameObject bossRoot;

    [Tooltip("The room this encounter belongs to. If empty, found in the parents.")]
    [SerializeField] private RoomController room;

    [Tooltip("Hand-built scenes only: used when no RoomController is found, to make one on this object.")]
    [SerializeField] private Door[] arenaDoors = Array.Empty<Door>();

    [Header("Completion")]
    [SerializeField] private bool reopenDoorsOnBossDeath = true;

    private BossHealth bossHealth;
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

        room = EncounterRoom.Resolve(this, room, arenaDoors);

        bossHealth = bossRoot.GetComponentInChildren<BossHealth>(true);
        bossRoot.SetActive(false);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (started || !enabled || !EncounterRoom.IsPlayer(other))
            return;

        started = true;

        if (room != null)
            room.BeginCombat(lockDoors: true);

        if (bossHealth != null)
            bossHealth.OnDied.AddListener(HandleBossDied);

        bossRoot.SetActive(true);
    }

    private void HandleBossDied()
    {
        if (bossHealth != null)
            bossHealth.OnDied.RemoveListener(HandleBossDied);

        if (room != null)
            room.CompleteCombat(reopenDoorsOnBossDeath);
    }

    private void OnDestroy()
    {
        if (bossHealth != null)
            bossHealth.OnDied.RemoveListener(HandleBossDied);
    }
}
