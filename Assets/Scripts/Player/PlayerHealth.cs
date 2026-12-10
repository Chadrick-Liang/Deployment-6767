using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Player health. Implements IDamageable, so boss attacks, projectiles and anything else that calls
/// TakeDamage() work with it automatically. Put it on the ROOT of the player (the same object that
/// has the Player tag and sits on the Player layer).
/// </summary>
/// 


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
    /// <summary>
    /// Raised (oldMax, newMax) just before OnHealthChanged when Health Boost raises max HP during play
    /// (not on restore / initial setup). Lets the HUD play its boost effect instead of a damage effect.
    /// </summary>
    public event System.Action<int, int> MaxHealthBoosted;
    public UnityEvent OnDamaged = new UnityEvent();
    public UnityEvent OnHealed = new UnityEvent();
    public UnityEvent OnDied = new UnityEvent();

    public int Current { get; private set; }
    public int Max => maxHealth;
    private int baseMaxHealth; // for health bonus skill
    private float maxHealthBonus; // Health Boost skill percentage (0.2 = +20%)
    private bool started; // before Start, max-health changes just fill health to full
    public bool IsDead => Current <= 0;

    private const float DefenseScaling = 5f;
    public float Defense => defense;
    /// <summary>Fraction of incoming damage blocked (0..1): defense / (defense + 5).</summary>
    public float DamageReduction => defense / (defense + DefenseScaling);

    // Health is an int, so reduced damage keeps its fractional part here and carries it over
    // to the next hit. Without this, 1-damage hits would round to 0 or 1 and defense would
    // either make the player immortal or do nothing.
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

        // Apply defense and Glass Cannon damage multiplier.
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

        // End gameplay immediately, but leave normal time running long enough
        // for the body Animator to finish the death sequence.
        if (playerMovement != null)
            playerMovement.enabled = false;

        // PlayerFacing runs in Update even while timeScale is zero, so stop the
        // corpse from continuing to flip toward the mouse after Game Over.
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

/// <summary>Adds to the base defense stat.</summary>
public void AddDefense(float amount)
{
    baseDefense = Mathf.Max(0f, baseDefense + amount);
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
    /// Sets the max HP before skill bonuses (driven by PlayerStats' Health level).
    /// The Health Boost percentage is re-applied on top.
    /// </summary>
    public void SetBaseMaxHealth(int value, bool playSound = true)
    {
        baseMaxHealth = Mathf.Max(1, value);
        RecalculateMaxHealth(playSound, raiseCurrentWithMax: true);
    }

    // Health Boost skill: raises max HP only. Current HP is kept as-is (no heal).
    public void SetMaxHealthBonus(float percentage, bool playSound = true)
    {
        maxHealthBonus = Mathf.Max(0f, percentage);
        RecalculateMaxHealth(playSound, raiseCurrentWithMax: false);
    }

    private void RecalculateMaxHealth(bool playSound, bool raiseCurrentWithMax)
    {
        // Calculate bonus from the BASE maximum HP
        int bonus = Mathf.CeilToInt(
            baseMaxHealth * maxHealthBonus
        );

        int newMaxHealth = baseMaxHealth + bonus;

        // Find how much maximum health changed
        int difference = newMaxHealth - maxHealth;

        maxHealth = newMaxHealth;

        // Base max HP increases (PlayerStats) also raise current HP by the same amount;
        // Health Boost does not. When max HP decreases, current HP is clamped.
        // Before Start (initial setup from PlayerStats), just begin at full health.
        if (!started)
        {
            Current = maxHealth;
        }
        else if (!IsDead)
        {
            Current = Mathf.Clamp(
                Current + (raiseCurrentWithMax ? Mathf.Max(0, difference) : 0),
                0,
                maxHealth
            );
        }

        if (!raiseCurrentWithMax && started && playSound && difference > 0)
            MaxHealthBoosted?.Invoke(maxHealth - difference, maxHealth);

        // Update the health UI
        OnHealthChanged.Invoke(Current, maxHealth);

        Debug.Log(
            $"Health: {Current}/{maxHealth}"
        );
    }


    /// <summary>
    /// A hostile projectile reached the player: the Wrench stops it if the timing is right.
    /// Same timing for Block and Deflect: Full Spin stops anything that reaches the player; a normal
    /// swing stops bullets touching its drawn slash arc. With the Deflect skill it's sent back,
    /// otherwise it's blocked (WeaponAttackController.HandleMeleeProjectile).
    /// </summary>
    public bool TryDeflectProjectile(Bullet bullet)
    {
        if (bullet == null || weaponShoot == null)
            return false;

        if (!(weaponShoot.CanDeflect ||
              weaponShoot.IsBulletInSlashArc(bullet) ||
              weaponShoot.IsGuardingAgainst(bullet)))   // swing's guard: close range / gap inside the arc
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
