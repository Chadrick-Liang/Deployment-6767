
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour, IAbilityCooldown, IAbilityCharges
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;

    /// <summary>Multiplier on Move Speed (set by PlayerStats' Movement Speed level). Dash is unaffected.</summary>
    public float SpeedMultiplier { get; private set; } = 1f;
    public void SetSpeedMultiplier(float multiplier) => SpeedMultiplier = Mathf.Max(0f, multiplier);

    [Header("Dash Settings")]
    [SerializeField, Min(1)] private int baseDashCount = 1;
    [SerializeField] private float dashSpeed = 15f;
    [SerializeField] private float dashDuration = 0.15f;
    [SerializeField] private float chainWindow = 0.6f;
    [SerializeField] private float dashCooldown = 1.5f;

    [Header("Hitboxes")]
    [Tooltip("Trigger over the whole body: what enemy attacks and projectiles hit.")]
    [SerializeField] private Collider2D hurtbox;
    [Tooltip("Solid collider at the feet: what bumps into walls, doors and enemies.")]
    [SerializeField] private Collider2D feet;

    [Header("Audio")]
    [SerializeField] private AudioSource playerSfxAudioSource;
    [SerializeField] private AudioClip dashAudioClip;
    [Tooltip("Random pitch +/- this much on each dash sound so repeated dashes don't sound identical. 0 = off.")]
    [SerializeField, Range(0f, 0.3f)] private float dashPitchVariation = 0.06f;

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
    // Length of the dash cooldown currently running (reduction locked in when it started), so the
    // pie fills from empty to full even if the reduction changes mid-cooldown.
    private float activeDashCooldown;

    private Vector2 knockbackVelocity;
    private float knockbackDuration;
    private float knockbackEndTime;

    RoomEntryPush push;

    // Total dashes per chain: the DashChain skill value (dashesPerLevel) when learned,
    // otherwise the base count.
    private int MaxDashes =>
        skillManager != null && skillManager.DashCount > 0
            ? skillManager.DashCount
            : baseDashCount;
    
    // Effective dash cooldown after applying the DashCooldown skill reduction
    private float EffectiveDashCooldown =>
    Mathf.Max(
        0f,
        dashCooldown -
        (skillManager != null
            ? skillManager.DashCooldownReduction
            : 0f)
    );

    /// <summary>The normalized movement input read during the current frame.</summary>
    public Vector2 MovementInput => movementInput;

    /// <summary>Trigger over the body that attacks hit. Aim at this.</summary>
    public Collider2D Hurtbox => hurtbox;
    /// <summary>Solid collider at the feet that collides with the world.</summary>
    public Collider2D Feet => feet;

    /// <summary>True when a new dash can be started (not on cooldown).</summary>
    public bool IsDashReady => Time.time >= nextDashReadyTime;

    /// <summary>0 = cooldown just started, 1 = dash ready.</summary>
    public float DashCooldownProgress =>
    activeDashCooldown <= 0f
        ? 1f
        : Mathf.Clamp01(
            1f - (nextDashReadyTime - Time.time) / activeDashCooldown
        );

    float IAbilityCooldown.CooldownProgress => DashCooldownProgress;
    bool IAbilityCooldown.IsAbilityReady => IsDashReady;

    /// <summary>Dashes available per chain (base + DashChain skill).</summary>
    public int MaxDashCount => MaxDashes;

    /// <summary>Dashes left right now: counts down during a chain, 0 while on cooldown.</summary>
    public int DashesRemaining =>
        chainActive ? Mathf.Max(0, MaxDashes - dashesUsed)
                    : (IsDashReady ? MaxDashes : 0);

    int IAbilityCharges.MaxCharges => MaxDashCount;
    int IAbilityCharges.ChargesRemaining => DashesRemaining;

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
        if (PauseController.BlockGameplayInput)
            movementInput = Vector2.zero;
        else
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

        if (!PauseController.BlockGameplayInput &&
            Keyboard.current != null &&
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
            SfxPlayer.Play(dashAudioClip, transform.position, playerSfxAudioSource.outputAudioMixerGroup, dashPitchVariation);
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

        activeDashCooldown = EffectiveDashCooldown;
        nextDashReadyTime = Time.time + activeDashCooldown;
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
        // RoomCamera is pushing the player into a new room: don't fight it
        if (push != null && push.IsPushing) return;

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
        rb.linearVelocity = movementInput * moveSpeed * SpeedMultiplier;
    }

    void OnDisable()
    {
        CancelDash();
        knockbackEndTime = 0f;

        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }



}
