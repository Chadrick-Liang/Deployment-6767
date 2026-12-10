using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Player health (IDamageable, so anything that calls TakeDamage works with it).
/// Put it on the player's root object (Player tag, Player layer).
/// </summary>
public class PlayerHealth : MonoBehaviour, IDamageable
{
    // Max health and defense are driven by PlayerStats (SetBaseMaxHealth / SetDefense).
    private int maxHealth;
    private float defense;
    private float baseDefense;
    private float defenseMultiplier = 1f;
    
/// <summary>When true, the player takes no damage. Static so it survives scene loads.</summary>
    public static bool GodMode { get; set; }

    [Header("Invulnerability Frames")]
    [Tooltip("After being hit the player can't be hurt for this many seconds (stops multi-hits).")]
    [SerializeField] private float invulnerabilityDuration = 1f;
    [Tooltip("How fast the sprite blinks while invulnerable.")]
    [SerializeField] private float blinkInterval = 0.1f;
    [Tooltip("Sprite alpha during the 'faded' blink frames (0 = invisible, 1 = solid).")]
    [SerializeField, Range(0f, 1f)] private float blinkAlpha = 0.35f;

    [Header("Hit Feedback")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Color hitFlashColor = Color.red;
    [SerializeField] private float flashDuration = 0.1f;

    [Header("Death")]
    [Tooltip("Scripts to switch off when the player dies (movement, weapon...).")]
    [SerializeField] private Behaviour[] disableOnDeath;
    [Tooltip("Sound played once when the death sequence begins.")]
    [SerializeField] private AudioClip deathAudioClip;
    [Tooltip("The player's floor glow, hidden when the death sequence begins.")]
    [SerializeField] private SpriteRenderer floorGlowRenderer;
    [SerializeField] private bool destroyOnDeath = false;
    [SerializeField] private float destroyDelay = 1f;

    [Header("Player Audio")]
    [Tooltip("Hurt sounds, one picked at random per hit. Empty = plays the Hurt Audio Source's own clip.")]
    [SerializeField] private AudioClip[] hurtAudioClips;
    [Tooltip("Plays when the player is healed.")]
    [SerializeField] private AudioClip healAudioClip;

    [Header("Events")]
    [Tooltip("Invoked with (current health, max health) whenever health changes. Hook up your UI here.")]
    public UnityEvent<int, int> OnHealthChanged = new UnityEvent<int, int>();
    public UnityEvent OnDamaged = new UnityEvent();
    public UnityEvent OnHealed = new UnityEvent();
    public UnityEvent OnDied = new UnityEvent();

    public int Current { get; private set; }
    public int Max => maxHealth;
    private bool started; // before Start, max-health changes just fill health to full
    public bool IsDead => Current <= 0;

    private const float DefenseScaling = 5f;
    public float Defense => defense;
    /// <summary>Fraction of incoming damage blocked (0..1): defense / (defense + 5).</summary>
    public float DamageReduction => defense / (defense + DefenseScaling);

    // Health is an int, so the fraction left after defense carries over to the next hit.
    // Otherwise small hits would round to 0 or 1 and defense would do all or nothing.
    private float damageRemainder;

    /// <summary>True during hit invulnerability OR when set externally (e.g. a dodge roll).</summary>
    public bool IsInvulnerable => hitInvulnerable || externalInvulnerable;

    private bool hitInvulnerable;       // from i-frames after a hit
    private bool externalInvulnerable;  // set by other scripts via SetInvulnerable
    private Color originalColor = Color.white;
    private Coroutine hitRoutine;
    private PlayerAnimationController playerAnimation;
    public AudioSource hurtAudioSource;

    private WeaponShoot weaponShoot;
    private PlayerSkillManager skillManager;
    private PlayerMovement playerMovement;
    private PlayerFacing playerFacing;
    private Rigidbody2D body;

    void Awake()
    {
        weaponShoot = GetComponentInChildren<WeaponShoot>(true);
        skillManager = GetComponent<PlayerSkillManager>();
        playerMovement = GetComponent<PlayerMovement>();
        playerFacing = GetComponentInChildren<PlayerFacing>(true);
        body = GetComponent<Rigidbody2D>();

        Current = maxHealth;
        playerAnimation = GetComponent<PlayerAnimationController>();

        // Fallback: the body sprite is the one with the Animator. A plain GetComponentInChildren
        // would grab the first renderer in the hierarchy (the weapon sprite under ArmPivot).
        if (spriteRenderer == null)
        {
            Animator bodyAnimator = GetComponentInChildren<Animator>(true);
            if (bodyAnimator != null) spriteRenderer = bodyAnimator.GetComponent<SpriteRenderer>();
        }
        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
            originalColor = spriteRenderer.color;
    }

    // Tell listeners (health UI) the starting values.
    void Start()
    {
        started = true;
        if (maxHealth <= 0)
            Debug.LogError("[PlayerHealth] Max health is 0. Add a PlayerStats component to the player.", this);

        // Looped from a boss via "Next Stage": keep the HP the player left the last stage with.
        // Done here (not Awake) so max health already includes restored stats and skills.
        RunState progress = CurrentRun.PlayerProgress;
        if (progress != null && progress.currentHealth > 0)
        {
            Current = Mathf.Clamp(progress.currentHealth, 1, maxHealth);
            Debug.Log($"[PlayerHealth] Carried over {Current}/{maxHealth} HP from the last stage.", this);
        }

        OnHealthChanged.Invoke(Current, maxHealth);
    }

    /// <summary>Called by anything that hurts the player.</summary>
    public void TakeDamage(int amount)
    {
        if (IsDead || IsInvulnerable || GodMode || amount <= 0) return;

        // Apply defense and the Glass Cannon damage-taken multiplier.
        float damageMultiplier = skillManager != null
        ? skillManager.DamageTakenMultiplier
        : 1f;
        float reduced = amount * (1f - DamageReduction)
                * damageMultiplier
                + damageRemainder;
        int dealt = Mathf.FloorToInt(reduced + 0.0001f); // epsilon guards float error (0.9999 -> 1)
        damageRemainder = Mathf.Max(0f, reduced - dealt);

        int healthBefore = Current;
        Current = Mathf.Max(0, Current - dealt);
        CurrentRun.RecordDamageTaken(healthBefore - Current);   // HP actually lost (after defense, no overkill)
        Debug.Log("Player health at " + Current.ToString());
        OnHealthChanged.Invoke(Current, maxHealth);

        if (IsDead)
        {
            Debug.Log("Player Died");
            Die();
            return;
        }

        OnDamaged.Invoke();
        PlayHurtAudio();

        if (playerAnimation != null)
            playerAnimation.PlayHit();

        // Flash red, then blink while invulnerable.
        if (hitRoutine != null) StopCoroutine(hitRoutine);
        hitRoutine = StartCoroutine(HitRoutine());
    }

    /// <summary>Restores health (clamped to max). Does nothing if dead.</summary>
    public void Heal(int amount)
    {
        if (IsDead || amount <= 0) return;

        Current = Mathf.Min(maxHealth, Current + amount);
        OnHealthChanged.Invoke(Current, maxHealth);
        OnHealed.Invoke();
        PlayClip(healAudioClip);
    }

    /// <summary>Lets other scripts grant invulnerability (e.g. during a dodge roll).</summary>
    public void SetInvulnerable(bool value)
    {
        externalInvulnerable = value;
    }

    // Red flash, then blink until the i-frames run out.
    private IEnumerator HitRoutine()
    {
        hitInvulnerable = true;

        SetSpriteColor(hitFlashColor);
        yield return new WaitForSeconds(flashDuration);

        float elapsed = flashDuration;
        bool faded = false;
        while (elapsed < invulnerabilityDuration)
        {
            faded = !faded;
            Color c = originalColor;
            if (faded) c.a = originalColor.a * blinkAlpha;
            SetSpriteColor(c);

            yield return new WaitForSeconds(blinkInterval);
            elapsed += blinkInterval;
        }

        SetSpriteColor(originalColor);
        hitInvulnerable = false;
        hitRoutine = null;
    }

    private void Die()
    {
        if (hitRoutine != null) StopCoroutine(hitRoutine);
        hitRoutine = null;
        SetSpriteColor(originalColor);

        // Stop gameplay now, but leave time running so the death animation can play.
        if (playerMovement != null)
            playerMovement.enabled = false;

        // PlayerFacing still runs at timeScale 0, so turn it off or the body keeps
        // turning toward the mouse after Game Over.
        if (playerFacing != null)
            playerFacing.enabled = false;

        if (weaponShoot != null)
            weaponShoot.gameObject.SetActive(false);

        if (floorGlowRenderer != null)
            floorGlowRenderer.enabled = false;


        if (hurtAudioSource != null && deathAudioClip != null)
            hurtAudioSource.PlayOneShot(deathAudioClip);

        if (body != null)
        {
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
            body.simulated = false;
        }

        if (playerAnimation != null)
            playerAnimation.PlayDeath();

        // Switch off controls so the player can't act while dead.
        foreach (Behaviour b in disableOnDeath)
            if (b != null) b.enabled = false;

        CurrentRun.FinishRun(won: false);   // stop the run clock
        OnDied.Invoke();

        if (destroyOnDeath)
            Destroy(gameObject, destroyDelay);
    }

    /// <summary>Sets the base defense stat, driven by PlayerStats.</summary>
public void SetDefense(float value)
{
    baseDefense = Mathf.Max(0f, value);
    ApplyDefense();
}

/// <summary>Sets the defense multiplier from player skills.</summary>
public void SetDefenseMultiplier(float multiplier)
{
    defenseMultiplier = Mathf.Max(0f, multiplier);
    ApplyDefense();
}

private void ApplyDefense()
{
    defense = baseDefense * defenseMultiplier;

    Debug.Log(
        $"[PlayerHealth] Base Defense: {baseDefense:0.##} | " +
        $"Multiplier: x{defenseMultiplier:0.##} | " +
        $"Effective Defense: {defense:0.##} | " +
        $"Damage Reduction: {DamageReduction * 100f:0.#}%"
    );
}

    /// <summary>
    /// Sets max HP (driven by PlayerStats' Health level).
    /// After Start, any increase is also added to current HP.
    /// </summary>
    public void SetBaseMaxHealth(int value, bool playSound = true)
    {
    int newMaxHealth = Mathf.Max(1, value);
    int difference = newMaxHealth - maxHealth;

    maxHealth = newMaxHealth;

    if (!started)
    {
        Current = maxHealth;
    }
    else if (!IsDead)
    {
        // Heal by the amount max HP went up (e.g. Lobby Health upgrades), capped at the new max.
        Current = Mathf.Clamp(
            Current + Mathf.Max(0, difference),
            0,
            maxHealth
        );
    }

    OnHealthChanged.Invoke(Current, maxHealth);

    Debug.Log($"Health: {Current}/{maxHealth}");
    }

    

    /// <summary>
    /// An enemy projectile reached the player: the Wrench stops it if the timing is right.
    /// Full Spin stops anything; a normal swing stops bullets touching its slash arc or inside its guard.
    /// With the Deflect skill it's sent back, otherwise blocked (WeaponShoot.HandleMeleeProjectile).
    /// </summary>
    public bool TryDeflectProjectile(Bullet bullet)
    {
        if (bullet == null || weaponShoot == null)
            return false;

        if (!(weaponShoot.CanDeflect ||
              weaponShoot.IsBulletInSlashArc(bullet) ||
              weaponShoot.IsGuardingAgainst(bullet)))   // bullet is on the side being swung at
            return false;

        return weaponShoot.HandleMeleeProjectile(bullet);
    }



    private void SetSpriteColor(Color c)
    {
        if (spriteRenderer != null) spriteRenderer.color = c;
    }

    void PlayHurtAudio()
    {
        if (hurtAudioSource == null) return;

        AudioClip clip = SfxPlayer.Pick(hurtAudioClips);
        if (clip != null) hurtAudioSource.PlayOneShot(clip);
        else if (hurtAudioSource.clip != null) hurtAudioSource.Play();
    }

    void PlayClip(AudioClip clip)
    {
        if (hurtAudioSource != null && clip != null)
            hurtAudioSource.PlayOneShot(clip);
    }
}
