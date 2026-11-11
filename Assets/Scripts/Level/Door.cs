using System;
using UnityEngine;
using UnityEngine.Tilemaps;

public enum DoorDirection { Up, Right, Down, Left }

public enum DoorState
{
    Sealed, // no neighbouring room: the wall gap is filled with a wall tile
    Locked, // neighbour exists but the room isn't cleared: red door, blocks the player
    Open    // neighbour exists and the room is cleared: walk through to change room
}

/// <summary>
/// One door socket sitting in a 1-tile wall gap. Place one per side of a room shell.
/// The whole object is rotated by <see cref="direction"/>, so local -Y always points into the room.
///
/// Visuals are driven by an Animator (Door.controller). This script only handles gameplay:
/// state, colliders, sealing the wall gap, and telling the Animator when the player is near.
///
/// Animator parameters:
///   Locked (bool) - red locked panel
///   Sealed (bool) - door hidden (wall tile fills the gap)
///   Near   (bool) - player close to an open door: slide open / closed
/// </summary>
[RequireComponent(typeof(Animator))]
public class Door : MonoBehaviour
{
    /// <summary>Raised when the player walks into an open door. The dungeon manager listens to this.</summary>
    public static event Action<Door> PlayerEntered;

    static readonly int LockedHash = Animator.StringToHash("Locked");
    static readonly int SealedHash = Animator.StringToHash("Sealed");
    static readonly int NearHash   = Animator.StringToHash("Near");

    [Header("Setup")]
    public DoorDirection direction = DoorDirection.Up;
    [SerializeField] DoorState state = DoorState.Locked;

    [Tooltip("The room's Walls tilemap. Auto-found if left empty.")]
    public Tilemap walls;
    [Tooltip("Tile used to fill the gap when Sealed. If empty, copies the neighbouring wall tile.")]
    public TileBase sealTile;

    [Header("Animation")]
    public Animator animator;
    [Tooltip("Player within this distance makes an open door slide open.")]
    public float openRadius = 2f;

    [Header("Colliders")]
    public Collider2D blocker;         // solid, stops the player while Locked
    public Collider2D enterTrigger;    // trigger, fires PlayerEntered while Open

    [Tooltip("Where the player appears when arriving through this door (inside the room).")]
    public Transform entryPoint;

    bool filledGap; // true if we placed a seal tile, so we know to remove it again
    Transform player;

    public DoorState State => state;

    /// <summary>Which door on the next room the player arrives through.</summary>
    public static DoorDirection Opposite(DoorDirection d) => (DoorDirection)(((int)d + 2) % 4);

    void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (walls == null) walls = FindWalls();
    }

    void Start() => SetState(state);

    public void SetState(DoorState newState)
    {
        state = newState;
        ApplyState();
        if (Application.isPlaying) ApplySeal();
    }

    void Update()
    {
        if (animator == null || !animator.isActiveAndEnabled) return;

        bool near = false;
        if (state == DoorState.Open)
        {
            if (player == null)
            {
                var p = GameObject.FindWithTag("Player");
                if (p != null) player = p.transform;
            }
            near = player != null &&
                   Vector2.Distance(player.position, transform.position) <= openRadius;
        }
        animator.SetBool(NearHash, near);
    }

    void ApplyState()
    {
        transform.localRotation = Quaternion.Euler(0, 0, RotationFor(direction));

        if (blocker) blocker.enabled = state == DoorState.Locked;
        if (enterTrigger) enterTrigger.enabled = state == DoorState.Open;

        if (Application.isPlaying && animator != null && animator.runtimeAnimatorController != null)
        {
            animator.SetBool(LockedHash, state == DoorState.Locked);
            animator.SetBool(SealedHash, state == DoorState.Sealed);
        }
    }

    void ApplySeal()
    {
        if (walls == null) return;
        Vector3Int cell = walls.WorldToCell(transform.position);

        if (state == DoorState.Sealed && !walls.HasTile(cell))
        {
            walls.SetTile(cell, sealTile != null ? sealTile : NeighbourWallTile(cell));
            filledGap = true;
        }
        else if (state != DoorState.Sealed && filledGap)
        {
            walls.SetTile(cell, null);
            filledGap = false;
        }
    }

    TileBase NeighbourWallTile(Vector3Int cell)
    {
        // Top/bottom walls run horizontally, left/right walls run vertically.
        bool horizontal = direction == DoorDirection.Up || direction == DoorDirection.Down;
        Vector3Int step = horizontal ? Vector3Int.right : Vector3Int.up;
        return walls.GetTile(cell - step) ?? walls.GetTile(cell + step);
    }

    Tilemap FindWalls()
    {
        // 1) A Walls tilemap in the parent room.
        Transform room = transform.parent;
        if (room != null)
            foreach (var tm in room.GetComponentsInChildren<Tilemap>())
                if (tm.GetComponent<TilemapCollider2D>() != null) return tm;

        // 2) Otherwise, the solid tilemap whose bounds contain this door.
        foreach (var tm in FindObjectsByType<Tilemap>(FindObjectsSortMode.None))
        {
            if (tm.GetComponent<TilemapCollider2D>() == null) continue;
            var cell = tm.WorldToCell(transform.position);
            if (tm.cellBounds.Contains(cell)) return tm;
        }
        return null;
    }

    static float RotationFor(DoorDirection d) => d switch
    {
        DoorDirection.Up => 0f,
        DoorDirection.Left => 90f,
        DoorDirection.Down => 180f,
        DoorDirection.Right => -90f,
        _ => 0f
    };

    void OnTriggerEnter2D(Collider2D other)
    {
        if (state != DoorState.Open) return;
        bool isPlayer = other.CompareTag("Player") ||
                        (other.attachedRigidbody != null && other.attachedRigidbody.CompareTag("Player"));
        if (!isPlayer) return;

        if (PlayerEntered != null) PlayerEntered(this);
        else Debug.Log($"Player entered {direction} door of {transform.parent?.name} (no dungeon manager listening yet).", this);
    }

    // Live preview of rotation/colliders when you change Direction/State in the Inspector.
    void OnValidate()
    {
        if (animator == null) animator = GetComponent<Animator>();
        ApplyState();
    }

    void OnDrawGizmos()
    {
        Gizmos.color = state switch
        {
            DoorState.Open => Color.cyan,
            DoorState.Locked => Color.red,
            _ => Color.gray
        };
        Gizmos.DrawWireCube(transform.position, Vector3.one);
        if (state == DoorState.Open)
        {
            Gizmos.color = new Color(0f, 1f, 1f, 0.25f);
            Gizmos.DrawWireSphere(transform.position, openRadius);
            Gizmos.color = Color.cyan;
        }
        if (entryPoint)
        {
            Gizmos.DrawLine(transform.position, entryPoint.position);
            Gizmos.DrawWireSphere(entryPoint.position, 0.2f);
        }
    }
}
