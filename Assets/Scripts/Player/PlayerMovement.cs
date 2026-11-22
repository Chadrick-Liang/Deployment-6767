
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

    RoomEntryPush push;

    // Base dash + additional dashes from skills
    private int MaxDashes =>
        baseDashCount + (skillManager != null ? skillManager.DashCount : 0);

    /// <summary>The normalized movement input read during the current frame.</summary>
    public Vector2 MovementInput => movementInput;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        skillManager = GetComponent<PlayerSkillManager>();
        playerHealth = GetComponent<PlayerHealth>();

        weaponShoot = GetComponentInChildren<WeaponShoot>();

        push = GetComponent<RoomEntryPush>();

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
        if (push != null && push.IsPushing) return; // at the top of Update/FixedUpdate input handling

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

    void OnDisable()
    {
        CancelDash();
        knockbackEndTime = 0f;

        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }



}
