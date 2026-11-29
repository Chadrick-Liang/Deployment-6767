using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Events;
using UnityEngine.InputSystem;

public enum ChestState { Locked, Open, Reading, Looted }

/// <summary>
/// Reward chest placed by <see cref="LevelGeneration"/>.
///
///   Locked  --room cleared (OnRoomCleared)-->  Open: open sprite, glow + light on, key bobbing
///   Open    --player within range: "[E] to open" prompt; E-->  Reading:
///              picks a random not-yet-collected memory, collects it, plays the key sound,
///              raises OnLoreRequested(memory) so the lore panel pops up
///   Reading --lore panel closed with Esc (OnLoreClosed)-->  Looted: key, glow and light removed
///
/// If every memory is already collected, a random one is shown again (nothing new is collected).
/// </summary>
[DisallowMultipleComponent]
public class Chest : MonoBehaviour
{
    [Header("Event channels")]
    [Tooltip("Room-cleared channel (OnRoomCleared). The chest opens when its own room is cleared.")]
    public RoomEvent roomCleared;
    [Tooltip("Raised with the memory when the key is taken (the lore panel listens).")]
    public MemoryEvent loreRequested;
    [Tooltip("Raised by the lore panel when it closes; the chest then removes its key and glow.")]
    public MemoryEvent loreClosed;

    [Header("Lore")]
    [Tooltip("Memories to pick from. A random one the player hasn't collected yet is shown.")]
    public MemoryDatabase memories;

    [Header("Parts")]
    public SpriteRenderer body;
    [Tooltip("Glow sprite / light objects. Shown while open, removed once the key is taken and the lore panel closed.")]
    public GameObject[] openGlow;
    [Tooltip("Key shown in the middle of the open chest.")]
    public GameObject key;
    [Tooltip("'[E] to open' prompt, shown while the player is in range of an open chest.")]
    public GameObject prompt;

    [Header("Sprites")]
    public Sprite closedSprite;
    public Sprite openSprite;
    [Tooltip("Shift applied to the body when open, so the taller open sprite keeps the same base.")]
    public Vector3 openBodyOffset = new Vector3(0f, 0.125f, 0f);

    [Header("Interact")]
    [Tooltip("How close (world units, from the chest centre) the player must be to see the prompt and press E. " +
             "Roughly the glow's size; the chest's collider keeps the player ~0.8 away, so keep it above that.")]
    public float interactRadius = 1.2f;
    public string playerTag = "Player";

    [Header("Key bob")]
    [Tooltip("How far the key moves up and down from its resting spot (world units).")]
    public float keyBobAmount = 0.06f;
    [Tooltip("Bobs per second.")]
    public float keyBobSpeed = 1f;

    [Header("Audio (key collected)")]
    [Tooltip("Played when the player takes the key. Leave empty for no sound.")]
    public AudioClip keyCollectedSound;
    [Tooltip("Mixer group the sound plays through.")]
    public AudioMixerGroup output;
    [Tooltip("Extra hook fired when the key is taken.")]
    public UnityEvent onKeyCollected = new UnityEvent();

    public ChestState State { get; private set; } = ChestState.Locked;
    public MemoryData Memory { get; private set; }

    RoomController room;
    Transform player;
    Vector3 keyRestPos;

    void Awake()
    {
        room = GetComponentInParent<RoomController>();
        if (key != null) keyRestPos = key.transform.localPosition;
        Apply(ChestState.Locked);
    }

    void OnEnable()
    {
        if (roomCleared != null) roomCleared.Register(OnRoomCleared);
        if (loreClosed != null) loreClosed.Register(OnLoreClosed);
    }

    void OnDisable()
    {
        if (roomCleared != null) roomCleared.Unregister(OnRoomCleared);
        if (loreClosed != null) loreClosed.Unregister(OnLoreClosed);
    }

    void Start()
    {
        if (room == null) room = GetComponentInParent<RoomController>();
        if (room != null && room.IsCleared) Open();
    }

    void OnRoomCleared(RoomController cleared)
    {
        if (room == null) room = GetComponentInParent<RoomController>();
        if (cleared == room) Open();
    }

    void OnLoreClosed(MemoryData shown)
    {
        if (State == ChestState.Reading && shown == Memory) Apply(ChestState.Looted);
    }

    [ContextMenu("Open")]
    public void Open()
    {
        if (State == ChestState.Locked) Apply(ChestState.Open);
    }

    void Update()
    {
        if (State != ChestState.Open) return;

        if (key != null)
            key.transform.localPosition = keyRestPos + Vector3.up * (Mathf.Sin(Time.time * keyBobSpeed * Mathf.PI * 2f) * keyBobAmount);

        bool inRange = PlayerInRange();
        if (prompt != null && prompt.activeSelf != inRange) prompt.SetActive(inRange);

        if (inRange && !PauseController.BlockGameplayInput &&
            Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            TakeKey();
    }

    /// <summary>Take the key: collect a memory, play the sound and pop up the lore panel.</summary>
    public void TakeKey()
    {
        if (State != ChestState.Open) return;

        Memory = PickMemory();
        if (Memory != null) MemoryCollection.Collect(Memory); // no-op if it was already collected

        SfxPlayer.Play(keyCollectedSound, transform.position, output);
        onKeyCollected?.Invoke();

        if (Memory != null && loreRequested != null)
        {
            Apply(ChestState.Reading);
            loreRequested.Raise(Memory);
        }
        else
        {
            Apply(ChestState.Looted); // nothing to show
        }
    }

    MemoryData PickMemory()
    {
        if (memories == null || memories.Count == 0) return null;
        var fresh = new List<MemoryData>();
        var any = new List<MemoryData>();
        foreach (MemoryData m in memories.Memories)
        {
            if (m == null) continue;
            any.Add(m);
            if (!MemoryCollection.IsCollected(m)) fresh.Add(m);
        }
        List<MemoryData> pool = fresh.Count > 0 ? fresh : any;
        return pool.Count > 0 ? pool[Random.Range(0, pool.Count)] : null;
    }

    bool PlayerInRange()
    {
        if (player == null)
        {
            GameObject p = GameObject.FindWithTag(playerTag);
            if (p == null) return false;
            player = p.transform;
        }
        Vector2 centre = transform.TransformPoint(openBodyOffset);
        return ((Vector2)player.position - centre).sqrMagnitude <= interactRadius * interactRadius;
    }

    void Apply(ChestState state)
    {
        State = state;
        bool open = state != ChestState.Locked;
        bool showLoot = state == ChestState.Open || state == ChestState.Reading;

        if (body != null)
        {
            Sprite s = open ? openSprite : closedSprite;
            if (s != null) body.sprite = s;
            body.transform.localPosition = open ? openBodyOffset : Vector3.zero;
        }
        if (openGlow != null)
            foreach (GameObject g in openGlow)
                if (g != null) g.SetActive(showLoot);
        if (key != null)
        {
            key.SetActive(showLoot);
            key.transform.localPosition = keyRestPos;
        }
        if (prompt != null) prompt.SetActive(false);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.TransformPoint(openBodyOffset), interactRadius);
    }
}
