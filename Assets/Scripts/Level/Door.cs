using UnityEngine;

public enum DoorDirection { Up, Right, Down, Left }

/// <summary>
/// A door's gameplay state. Values are pinned because prefabs/scenes store them as numbers
/// (a removed "Sealed = 0" used to sit in front; unused sides are now bricked up by LevelGeneration).
/// </summary>
/// 
public enum DoorState
{
    Locked = 1, // room in combat: red door, blocks the player
    Open = 2    // walk through freely
}

/// <summary>
/// One door sitting in a wall gap. A dumb part: it only shows and enforces its state.
/// Its <see cref="RoomController"/> decides when it locks or opens; nothing else should call SetState.
/// The whole object is rotated by <see cref="direction"/>, so local -Y always points into the room.
///
/// Visuals are driven by an Animator (Door.controller). Animator parameters:
///   Locked (bool) - red locked panel
///   Near   (bool) - player close to an open door: slide open / closed
///
/// Every Animator with a controller on this object or its children gets the parameters, so a
/// two-sided door can give each half (e.g. "Bottom" and a 180°-rotated "Top") its own Door.controller.
/// Put a <see cref="DoorAnimationRelay"/> on each half so its PlayAudio animation events reach this script.
/// </summary>
[RequireComponent(typeof(Animator))]
public class Door : MonoBehaviour
{
    static readonly int LockedHash = Animator.StringToHash("Locked");
    static readonly int NearHash = Animator.StringToHash("Near");

    const float PlayerSearchInterval = 1f;

    [Header("Setup")]
    public DoorDirection direction = DoorDirection.Up;
    [SerializeField] DoorState state = DoorState.Locked;
    [Tooltip("Rotate the whole door to face its direction (one sprite reused for every side). " +
             "Turn off for door prefabs drawn for a specific orientation; LevelGeneration does this for its dedicated door prefabs.")]
    public bool rotateToDirection = true;

    [Header("Animation")]
    [Tooltip("Optional. Animators with a controller on this object and its children are all driven automatically.")]
    public Animator animator;
    [Tooltip("Player within this distance makes an open door slide open.")]
    public float openRadius = 2f;
    public AudioSource audioSource;
    [Tooltip("Plays when the door slides open (doors are silent when closing). Empty = plays the Audio Source's own clip.")]
    public AudioClip openSound;
    [Tooltip("Plays the moment this door locks for a fight. Only the door the player just came through plays it (see RoomController).")]
    public AudioClip lockSound;

    [Header("Colliders")]
    [Tooltip("Solid collider that stops the player while Locked.")]
    public Collider2D blocker;
    [Tooltip("While Locked, a second solid box fills the whole doorway gap this deep (door centre +/- half), " +
             "flush with the wall faces on both sides. Without it the player could step into the half-tile " +
             "pocket in front of the door, where the walls either side block dashing up/down (or left/right). " +
             "Match the wall gap depth (2 = one wall tile per room). 0 = off.")]
    [SerializeField, Min(0f)] float lockedGapDepth = 2f;
    [Tooltip("Solid box filling the whole doorway gap while Locked (child 'Locked Gap Fill'). Baked into the door " +
             "prefabs; doors without one get it built at runtime from the blocker and Locked Gap Depth.")]
    [SerializeField] BoxCollider2D lockedGapFill;

    // Shared by all doors so a scene with 40 doors doesn't run 40 tag searches.
    static Transform player;
    static float nextPlayerSearch;

    Animator[] animators;     // every Animator with a controller on this door (root and/or halves)
    int lastAudioFrame = -1;  // both halves fire PlayAudio on the same frame; only play once
    bool lastNear;   // true while the door is (going) open: the sound only plays on opening

    // Every doorway has two doors (one per room) that open on the same frame.
    // Only the first one plays the sound; the partner within this distance and time is skipped.
    const float SharedDoorwayDistance = 2.5f;
    const float OpenSoundCooldown = 0.3f;
    static float lastOpenSoundTime = -10f;
    static Vector2 lastOpenSoundPos;

    public DoorState State => state;

    /// <summary>Doors currently active in the scene. Bullets use this to stop at doorways, open or locked.</summary>
    public static readonly System.Collections.Generic.List<Door> Active = new System.Collections.Generic.List<Door>();

    /// <summary>The doorway-sized blocker collider (its shape is valid even while disabled).</summary>
    public Collider2D Blocker => blocker;

    void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
    void OnDisable() => Active.Remove(this);

    /// <summary>The side of the next room the player arrives through.</summary>
    public static DoorDirection Opposite(DoorDirection d) => (DoorDirection)(((int)d + 2) % 4);

    void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        CollectAnimators();
    }

    void CollectAnimators()
    {
        var list = new System.Collections.Generic.List<Animator>();
        foreach (Animator a in GetComponentsInChildren<Animator>(true))
            if (a.runtimeAnimatorController != null) list.Add(a);
        animators = list.ToArray();
    }

    void Start() => SetState(state);

    public void SetState(DoorState newState)
    {
        state = newState;
        ApplyState();
    }

    void Update()
    {
        if (animators == null || animators.Length == 0) return;

        bool near = false;
        if (state == DoorState.Open)
        {
            Transform p = FindPlayer();
            near = p != null && Vector2.Distance(p.position, transform.position) <= openRadius;
        }
        SetBoolOnAll(NearHash, near);
        lastNear = near;
    }

    void SetBoolOnAll(int hash, bool value)
    {
        foreach (Animator a in animators)
            if (a != null && a.isActiveAndEnabled) a.SetBool(hash, value);
    }

    static Transform FindPlayer()
    {
        if (player == null && Time.time >= nextPlayerSearch)
        {
            nextPlayerSearch = Time.time + PlayerSearchInterval;
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null) player = p.transform;
        }
        return player;
    }

    // Statics survive play sessions when domain reload is off.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        player = null;
        nextPlayerSearch = 0f;
        lastOpenSoundTime = -10f;
        Active.Clear();
    }

    void ApplyState()
    {
        if (rotateToDirection)
            transform.localRotation = Quaternion.Euler(0, 0, RotationFor(direction));

        if (blocker) blocker.enabled = state == DoorState.Locked;

        if (Application.isPlaying) EnsureLockedGapFill();
        if (lockedGapFill) lockedGapFill.enabled = state == DoorState.Locked;

        if (Application.isPlaying)
        {
            if (animators == null) CollectAnimators();
            SetBoolOnAll(LockedHash, state == DoorState.Locked);
        }
    }

    // Builds the gap filler from the blocker box: same doorway width, but as deep as the wall gap.
    void EnsureLockedGapFill()
    {
        if (lockedGapFill != null || lockedGapDepth <= 0f) return;
        if (!gameObject.scene.IsValid()) return;   // prefab asset (OnValidate): scene doors only
        if (!(blocker is BoxCollider2D box)) return;

        // Reuse one left over from before a script reload.
        Transform existing = box.transform.Find("Locked Gap Fill");
        if (existing != null && existing.TryGetComponent(out lockedGapFill)) return;

        bool throughIsX = box.size.x <= box.size.y;   // the thin side of the blocker points through the doorway
        float through = Mathf.Max(lockedGapDepth, throughIsX ? box.size.x : box.size.y);
        float span = throughIsX ? box.size.y : box.size.x;

        var go = new GameObject("Locked Gap Fill");
        go.layer = box.gameObject.layer;
        go.transform.SetParent(box.transform, false);

        lockedGapFill = go.AddComponent<BoxCollider2D>();
        lockedGapFill.isTrigger = false;
        lockedGapFill.offset = box.offset;
        lockedGapFill.size = throughIsX ? new Vector2(through, span) : new Vector2(span, through);
        lockedGapFill.sharedMaterial = box.sharedMaterial;
        lockedGapFill.enabled = false;
    }

    static float RotationFor(DoorDirection d) => d switch
    {
        DoorDirection.Up => 0f,
        DoorDirection.Left => 90f,
        DoorDirection.Down => 180f,
        DoorDirection.Right => -90f,
        _ => 0f
    };

    // Live preview of rotation/colliders when you change Direction/State in the Inspector.
    void OnValidate()
    {
        if (animator == null) animator = GetComponent<Animator>();
        ApplyState();
    }

    /// <summary>Called by RoomController on the one door nearest the player when the room locks.</summary>
    public void PlayLockSound()
    {
        if (audioSource != null && lockSound != null)
            audioSource.PlayOneShot(lockSound);
    }

    /// <summary>
    /// Called by the PlayAudio animation event on Door_Opening (directly, or via a <see cref="DoorAnimationRelay"/> on a half).
    /// Also fires on Door_Closing, where it does nothing: doors only sound when opening.
    /// </summary>
    public void PlayAudio()
    {
        if (audioSource == null || !lastNear) return;

        // Both halves of this door fire the event on the same frame: only play once.
        if (Time.frameCount == lastAudioFrame) return;
        lastAudioFrame = Time.frameCount;

        // The partner door in the same doorway opens on the same frame: let only one of them play.
        Vector2 pos = transform.position;
        if (Time.time - lastOpenSoundTime < OpenSoundCooldown &&
            Vector2.Distance(pos, lastOpenSoundPos) < SharedDoorwayDistance)
            return;

        lastOpenSoundTime = Time.time;
        lastOpenSoundPos = pos;

        if (openSound != null) audioSource.PlayOneShot(openSound);
        else if (audioSource.clip != null) audioSource.Play();
    }

    void OnDrawGizmos()
    {
        Gizmos.color = state == DoorState.Open ? Color.cyan : Color.red;
        Gizmos.DrawWireCube(transform.position, Vector3.one);
        if (state == DoorState.Open)
        {
            Gizmos.color = new Color(0f, 1f, 1f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, openRadius);
        }
    }
}
