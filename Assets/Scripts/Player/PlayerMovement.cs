
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Dash Settings")]
    [SerializeField, Min(1)] private int baseDashCount = 1;
    [SerializeField] private float dashSpeed = 15f;
    [SerializeField] private float dashDuration = 0.15f;
    [SerializeField] private float chainWindow = 0.6f;
    [SerializeField] private float dashCooldown = 1.5f;

    [Header("Hitboxes")]
    [Tooltip("Trigger over the whole body: what enemy attacks and projectiles hit.")]
    [SerializeField] private Collider2D hurtbox;
    [Tooltip("Solid collider at the feet: what bumps into walls, doors and enemies. Also used to tell when the player is halfway through a door.")]
    [SerializeField] private Collider2D feet;

    [Header("Doorway Push")]
    [Tooltip("In a generated dungeon, push the player into the next room once they're halfway through a door.")]
    [SerializeField] private bool pushThroughDoors = true;
    [Tooltip("How far inside the new room's edge the push ends (measured at the feet).")]
    [SerializeField, Min(0f)] private float doorPushInside = 1.5f;
    [Tooltip("Seconds the push takes.")]
    [SerializeField, Min(0.01f)] private float doorPushDuration = 0.3f;

    [Header("Audio")]
    [SerializeField] private AudioSource playerSfxAudioSource;
    [SerializeField] private AudioClip dashAudioClip;
    [SerializeField, Range(0f, 1f)] private float dashAudioVolume = 1f;

    private Rigidbody2D rb;
    private PlayerSkillManager skillManager;
    private PlayerHealth playerHealth;
    private WeaponShoot weaponShoot;

    private Vector2 movementInput;
    private Vector2 lastMoveDirection = Vector2.right;
    private Vector2 dashDirection;

    private bool isDashing;
    private bool chainActive;

    private int dashesUsed;
    private float dashEndTime;
    private float chainEndTime;
    private float nextDashReadyTime;

    private Vector2 knockbackVelocity;
    private float knockbackDuration;
    private float knockbackEndTime;

    private LevelGeneration generator;
    private float nextGeneratorSearch;
    private Vector2Int lastRoomCell;
    private bool hasRoomCell;

    private bool isDoorPushing;
    private Vector2 doorPushTarget;
    private float doorPushSpeed;
    private float doorPushEndTime;

    // Base dash + additional dashes from skills
    private int MaxDashes =>
        baseDashCount + (skillManager != null ? skillManager.DashCount : 0);

    /// <summary>The normalized movement input read during the current frame.</summary>
    public Vector2 MovementInput => movementInput;

    /// <summary>Trigger over the body that attacks hit. Aim at this.</summary>
    public Collider2D Hurtbox => hurtbox;
    /// <summary>Solid collider at the feet that collides with the world.</summary>
    public Collider2D Feet => feet;

    // Offset from the rigidbody to the middle of the feet (zero if no feet collider is assigned).
    private Vector2 FeetOffset => feet != null ? (Vector2)feet.bounds.center - rb.position : Vector2.zero;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        skillManager = GetComponent<PlayerSkillManager>();
        playerHealth = GetComponent<PlayerHealth>();

        weaponShoot = GetComponentInChildren<WeaponShoot>();

        rb.freezeRotation = true;
        rb.gravityScale = 0f;
    }

    void Update()
    {
        ReadMovement();

        // Finish a dash when its duration expires
        if (isDashing && Time.time >= dashEndTime)
        {
            EndDash();
        }

        // End the chain if the player waits too long
        if (chainActive &&
            !isDashing &&
            Time.time > chainEndTime)
        {
            EndChain();
        }

        if (Keyboard.current != null &&
            Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            TryDash();
        }


    }

    private void ReadMovement()
    {
        movementInput = Vector2.zero;

        if (Keyboard.current == null)
            return;

        if (Keyboard.current.aKey.isPressed)
            movementInput.x -= 1f;

        if (Keyboard.current.dKey.isPressed)
            movementInput.x += 1f;

        if (Keyboard.current.wKey.isPressed)
            movementInput.y += 1f;

        if (Keyboard.current.sKey.isPressed)
            movementInput.y -= 1f;

        movementInput = movementInput.normalized;

        if (movementInput != Vector2.zero)
            lastMoveDirection = movementInput;
    }

    private void TryDash()
    {
        if (isDashing || Time.time < nextDashReadyTime)
        {
            return;
        }
        if (playerHealth != null && playerHealth.IsDead)
            return;

        int maxDashes = MaxDashes;

        if (!chainActive)
        {
            chainActive = true;
            dashesUsed = 0;
        }

        if (dashesUsed >= maxDashes)
            return;

        // Dash toward WASD input, or last moved direction
        dashDirection = movementInput != Vector2.zero
            ? movementInput
            : lastMoveDirection;

        isDashing = true;
        dashesUsed++;

        PlayDashSound();

        dashEndTime = Time.time + dashDuration;

        if (playerHealth != null)
            playerHealth.SetInvulnerable(true);

        Debug.Log(
            $"Dash {dashesUsed}/{maxDashes}"
        );
    }

    private void PlayDashSound()
    {
        if (playerSfxAudioSource != null && dashAudioClip != null)
            playerSfxAudioSource.PlayOneShot(dashAudioClip, dashAudioVolume);
    }

    private void EndDash()
    {
        isDashing = false;

        if (playerHealth != null)
            playerHealth.SetInvulnerable(false);

        if (dashesUsed >= MaxDashes)
        {
            EndChain();
        }
        else
        {
            chainEndTime = Time.time + chainWindow;
        }
    }

    private void EndChain()
    {
        chainActive = false;
        dashesUsed = 0;

        nextDashReadyTime = Time.time + dashCooldown;
    }

    private void CancelDash()
    {
        isDashing = false;
        chainActive = false;
        dashesUsed = 0;

        if (playerHealth != null)
            playerHealth.SetInvulnerable(false);
    }

    /// <summary>
    /// Pushes the player along <paramref name="direction"/> at <paramref name="speed"/>,
    /// easing out to zero over <paramref name="duration"/> seconds. Overrides input while active.
    /// Ignored while dashing.
    /// </summary>
    public void ApplyKnockback(Vector2 direction, float speed, float duration)
    {
        if (isDashing || duration <= 0f || direction == Vector2.zero)
            return;

        knockbackVelocity = direction.normalized * speed;
        knockbackDuration = duration;
        knockbackEndTime = Time.time + duration;
    }

    void FixedUpdate()
    {
        // Halfway through a door: push into the next room (overrides input, dash and knockback)
        if (!isDoorPushing) CheckDoorway();
        if (isDoorPushing)
        {
            Vector2 toTarget = doorPushTarget - rb.position;
            float step = doorPushSpeed * Time.fixedDeltaTime;

            if (toTarget.magnitude <= step || Time.time >= doorPushEndTime)
            {
                isDoorPushing = false;
                rb.linearVelocity = Vector2.zero;
            }
            else
            {
                rb.linearVelocity = toTarget.normalized * doorPushSpeed;
            }
            return;
        }

        // Dash movement takes priority
        if (isDashing)
        {
            rb.linearVelocity = dashDirection * dashSpeed;
            return;
        }

        // Knockback: linearly decays to zero over its duration
        if (Time.time < knockbackEndTime)
        {
            float t = (knockbackEndTime - Time.time) / knockbackDuration;
            rb.linearVelocity = knockbackVelocity * t;
            return;
        }

        // Stop movement while firing a ranged weapon
        if (weaponShoot != null &&
            weaponShoot.IsRangedWeapon &&
            weaponShoot.IsAttacking)
        {
            rb.linearVelocity = Vector2.zero;
            return;
        }

        // Normal WASD movement (including melee attacks)
        rb.linearVelocity = movementInput * moveSpeed;
    }

    /// <summary>
    /// Watches which room grid cell the player is in. Rooms meet exactly at the shared doors, so the cell
    /// changes when the player is halfway through one; then start a push into the new room.
    /// </summary>
    private void CheckDoorway()
    {
        if (!pushThroughDoors) return;

        if (generator == null)
        {
            if (Time.time < nextGeneratorSearch) return;   // no dungeon in this scene: look again later
            nextGeneratorSearch = Time.time + 1f;
            generator = FindFirstObjectByType<LevelGeneration>();
            if (generator == null) return;
        }
        if (generator.Layout == null) return;

        // Measure from the middle of the feet: they're what passes through the door gap, and the
        // pivot sits above them, which would trigger early going up and late going down.
        Vector2 feetOffset = FeetOffset;
        Vector2 pos = rb.position + feetOffset;
        Vector2Int cell = generator.WorldToGrid(pos);

        // First check, or the dungeon was regenerated: start tracking from here.
        if (!hasRoomCell || generator.GetRoom(lastRoomCell) == null)
        {
            lastRoomCell = cell;
            hasRoomCell = true;
            return;
        }
        if (cell == lastRoomCell) return;

        Vector2Int stepDir = cell - lastRoomCell;
        lastRoomCell = cell;

        // Only a walk into a neighbouring room (not a teleport, and not out into empty grid).
        if (Mathf.Abs(stepDir.x) + Mathf.Abs(stepDir.y) != 1 || generator.GetRoom(cell) == null) return;

        Vector2 min = generator.GridToWorld(cell);   // new room's bottom-left corner
        Vector2 max = min + generator.roomSize;
        Vector2 target = pos;

        // Along the crossing direction only, and never backwards if already far enough in.
        if (stepDir.x > 0)      target.x = Mathf.Max(pos.x, min.x + doorPushInside);
        else if (stepDir.x < 0) target.x = Mathf.Min(pos.x, max.x - doorPushInside);
        else if (stepDir.y > 0) target.y = Mathf.Max(pos.y, min.y + doorPushInside);
        else                    target.y = Mathf.Min(pos.y, max.y - doorPushInside);

        float distance = Vector2.Distance(pos, target);
        if (distance < 0.01f) return;

        isDoorPushing = true;
        doorPushTarget = target - feetOffset;   // target was worked out for the feet; move the body so the feet land there
        doorPushSpeed = distance / doorPushDuration;
        doorPushEndTime = Time.time + doorPushDuration * 2f;   // give up if something blocks the way
    }

    void OnDisable()
    {
        CancelDash();
        knockbackEndTime = 0f;
        isDoorPushing = false;

        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }



}
