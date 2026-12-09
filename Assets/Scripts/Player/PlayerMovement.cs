
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour, IAbilityCooldown, IAbilityCharges
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;

    /// <summary>Multiplier on Move Speed (set by PlayerStats' Movement Speed level). Also scales the dash (see Dash Speed Scaling).</summary>
    public float SpeedMultiplier { get; private set; } = 1f;
    public void SetSpeedMultiplier(float multiplier) => SpeedMultiplier = Mathf.Max(0f, multiplier);

    [Header("Dash Settings")]
    [SerializeField, Min(1)] private int baseDashCount = 1;
    [SerializeField] private float dashSpeed = 15f;
    [SerializeField] private float dashDuration = 0.15f;
    [SerializeField] private float chainWindow = 0.6f;
    [SerializeField] private float dashCooldown = 1.5f;
    [Tooltip("How much the Movement Speed multiplier also speeds up the dash (and so its distance). " +
             "0 = dash ignores movement speed, 1 = dash scales fully with it.")]
    [SerializeField, Range(0f, 1f)] private float dashSpeedScaling = 1f;

    [Header("Hitboxes")]
    [Tooltip("Trigger over the whole body: what enemy attacks and projectiles hit.")]
    [SerializeField] private Collider2D hurtbox;
    [Tooltip("Solid collider at the feet: what bumps into walls, doors and enemies.")]
    [SerializeField] private Collider2D feet;

    [Header("Dash Afterimages")]
    [Tooltip("Body sprite to copy. Empty = the sprite on the PlayerFacing child.")]
    [SerializeField] private SpriteRenderer bodyRenderer;
    [Tooltip("Seconds between afterimages during the dash. 0 = no afterimages.")]
    [SerializeField, Min(0f)] private float afterimageInterval = 0.04f;
    [SerializeField, Min(0.05f)] private float afterimageLife = 0.2f;
    [Tooltip("Colour for the default skin. Other skins shift it like the outline (same as their glow colour).")]
    [SerializeField] private Color afterimageColor = new Color(0.45f, 0.85f, 1f, 0.55f);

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
    private float nextAfterimageTime;
    private SpriteHueShift bodyHueShift;
    private MaterialPropertyBlock afterimageBlock;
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
    
    /// <summary>Dash speed after Movement Speed scaling.</summary>
    private float CurrentDashSpeed =>
        dashSpeed * Mathf.Lerp(1f, SpeedMultiplier, dashSpeedScaling);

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

    /// <summary>True while a dash is in progress (enemy projectiles pass through the player).</summary>
    public bool IsDashing => isDashing;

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

        if (bodyRenderer == null)
        {
            PlayerFacing facing = GetComponentInChildren<PlayerFacing>(true);
            if (facing != null) bodyRenderer = facing.GetComponent<SpriteRenderer>();
        }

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

        // Leave fading copies of the body behind while dashing
        if (isDashing && afterimageInterval > 0f && Time.time >= nextAfterimageTime)
        {
            SpawnAfterimage();
            nextAfterimageTime = Time.time + afterimageInterval;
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
        bool hasInput = movementInput != Vector2.zero;
        dashDirection = hasInput
            ? movementInput
            : lastMoveDirection;

        // Don't waste the dash on a wall or locked door the player is already pressed against
        // (open doors let the dash carry through, locked ones used to eat it with no movement).
        if (!TryResolveDashDirection(ref dashDirection, hasInput))
        {
            if (dashesUsed == 0)
                chainActive = false;   // nothing spent: no chain, no cooldown
            return;
        }

        isDashing = true;
        dashesUsed++;

        PlayDashSound();

        dashEndTime = Time.time + dashDuration;
        nextAfterimageTime = Time.time;   // first afterimage right where the dash starts

        if (playerHealth != null)
            playerHealth.SetInvulnerable(true);

        Debug.Log(
            $"Dash {dashesUsed}/{maxDashes}"
        );
    }

    [Header("Dash Blocking")]
    [Tooltip("If something solid is closer than this along the dash direction, the dash slides along it, " +
             "turns away from it (no key held), or is not spent at all (dashing straight into it).")]
    [SerializeField, Min(0f)] private float dashBlockedDistance = 0.1f;

    private readonly RaycastHit2D[] dashCastHits = new RaycastHit2D[8];

    /// <summary>
    /// Adjusts the dash direction when the feet are already against something solid in that direction.
    /// Returns false if no useful direction is left (the dash should not be spent).
    /// </summary>
    private bool TryResolveDashDirection(ref Vector2 direction, bool hasInput)
    {
        if (direction.sqrMagnitude < 0.0001f)
            return false;
        direction.Normalize();

        if (!IsDashBlocked(direction, out Vector2 normal))
            return true;

        // Diagonal into the wall/door: slide along it.
        Vector2 slide = direction - Vector2.Dot(direction, normal) * normal;
        if (slide.sqrMagnitude > 0.09f)   // more than ~17 degrees off head-on
        {
            slide.Normalize();
            if (!IsDashBlocked(slide, out _))
            {
                direction = slide;
                return true;
            }
        }

        // No key held: the remembered direction points into the door the player walked up to.
        // Dash away from it instead, which is what the player wants when they just press Space.
        if (!hasInput)
        {
            Vector2 away = normal.normalized;
            if (!IsDashBlocked(away, out _))
            {
                direction = away;
                return true;
            }
        }

        return false;
    }

    private bool IsDashBlocked(Vector2 direction, out Vector2 normal)
    {
        normal = Vector2.zero;
        Collider2D body = feet != null ? feet : null;
        if (body == null || !body.enabled)
            return false;

        ContactFilter2D filter = new ContactFilter2D();
        filter.useTriggers = false;
        filter.SetLayerMask(Physics2D.GetLayerCollisionMask(body.gameObject.layer));

        int count = body.Cast(direction, filter, dashCastHits, dashBlockedDistance, true);
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            RaycastHit2D hit = dashCastHits[i];
            if (hit.collider == null || hit.collider.isTrigger ||
                hit.rigidbody == rb ||
                hit.collider.transform.root == transform.root)
                continue;
            if (Vector2.Dot(hit.normal, direction) >= -0.05f)
                continue;   // surface not actually facing the dash
            if (hit.distance < best)
            {
                best = hit.distance;
                normal = hit.normal;
            }
        }
        return best < float.MaxValue;
    }

    private void SpawnAfterimage()
    {
        if (bodyRenderer == null || bodyRenderer.sprite == null) return;

        // Match the selected skin: same tint shift as the outline, and the same recolour on the copied sprite.
        if (bodyHueShift == null) bodyHueShift = bodyRenderer.GetComponent<SpriteHueShift>();
        Color tint = bodyHueShift != null ? bodyHueShift.ShiftByGlow(afterimageColor) : afterimageColor;

        var go = new GameObject("Dash Afterimage");
        go.transform.SetPositionAndRotation(bodyRenderer.transform.position, bodyRenderer.transform.rotation);
        go.transform.localScale = bodyRenderer.transform.lossyScale;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = bodyRenderer.sprite;
        sr.flipX = bodyRenderer.flipX;
        sr.sharedMaterial = bodyRenderer.sharedMaterial;
        sr.sortingLayerID = bodyRenderer.sortingLayerID;
        sr.sortingOrder = bodyRenderer.sortingOrder - 1;
        sr.color = tint;

        afterimageBlock ??= new MaterialPropertyBlock();
        bodyRenderer.GetPropertyBlock(afterimageBlock);
        sr.SetPropertyBlock(afterimageBlock);

        StartCoroutine(FadeAfterimage(sr, tint));
        Destroy(go, afterimageLife + 0.05f);   // cleans up even if the fade is cut short
    }

    private System.Collections.IEnumerator FadeAfterimage(SpriteRenderer sr, Color tint)
    {
        float t = 0f;
        while (t < afterimageLife && sr != null)
        {
            Color c = tint;
            c.a *= 1f - t / afterimageLife;
            sr.color = c;
            t += Time.deltaTime;
            yield return null;
        }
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
            rb.linearVelocity = dashDirection * CurrentDashSpeed;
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
