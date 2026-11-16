using UnityEngine;

public enum DoorDirection { Up, Right, Down, Left }

/// <summary>
/// A door's gameplay state. Values are pinned because prefabs/scenes store them as numbers
/// (a removed "Sealed = 0" used to sit in front; unused sides are now bricked up by LevelGeneration).
/// </summary>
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
/// </summary>
[RequireComponent(typeof(Animator))]
public class Door : MonoBehaviour
{
    static readonly int LockedHash = Animator.StringToHash("Locked");
    static readonly int NearHash   = Animator.StringToHash("Near");

    const float PlayerSearchInterval = 1f;

    [Header("Setup")]
    public DoorDirection direction = DoorDirection.Up;
    [SerializeField] DoorState state = DoorState.Locked;

    [Header("Animation")]
    public Animator animator;
    [Tooltip("Player within this distance makes an open door slide open.")]
    public float openRadius = 2f;
    public AudioSource audioSource;

    [Header("Colliders")]
    [Tooltip("Solid collider that stops the player while Locked.")]
    public Collider2D blocker;

    // Shared by all doors so a scene with 40 doors doesn't run 40 tag searches.
    static Transform player;
    static float nextPlayerSearch;

    public DoorState State => state;

    /// <summary>The side of the next room the player arrives through.</summary>
    public static DoorDirection Opposite(DoorDirection d) => (DoorDirection)(((int)d + 2) % 4);

    void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
    }

    void Start() => SetState(state);

    public void SetState(DoorState newState)
    {
        state = newState;
        ApplyState();
    }

    void Update()
    {
        if (animator == null || !animator.isActiveAndEnabled) return;

        bool near = false;
        if (state == DoorState.Open)
        {
            Transform p = FindPlayer();
            near = p != null && Vector2.Distance(p.position, transform.position) <= openRadius;
        }
        animator.SetBool(NearHash, near);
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
    }

    void ApplyState()
    {
        transform.localRotation = Quaternion.Euler(0, 0, RotationFor(direction));

        if (blocker) blocker.enabled = state == DoorState.Locked;

        if (Application.isPlaying && animator != null && animator.runtimeAnimatorController != null)
            animator.SetBool(LockedHash, state == DoorState.Locked);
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

    void PlayAudio(){
        audioSource.Play();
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
