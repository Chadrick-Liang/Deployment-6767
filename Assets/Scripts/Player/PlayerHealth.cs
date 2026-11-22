using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Player health. Implements IDamageable, so boss attacks, projectiles and anything else that calls
/// TakeDamage() work with it automatically. Put it on the ROOT of the player (the same object that
/// has the Player tag and sits on the Player layer).
/// </summary>
public class PlayerHealth : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 5;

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
    [SerializeField, Range(0f, 1f)] private float deathAudioVolume = 1f;
    [Tooltip("The player's floor glow, hidden when the death sequence begins.")]
    [SerializeField] private SpriteRenderer floorGlowRenderer;
    [SerializeField] private bool destroyOnDeath = false;
    [SerializeField] private float destroyDelay = 1f;

    [Header("Events")]
    [Tooltip("Invoked with (current health, max health) whenever health changes. Hook up your UI here.")]
    public UnityEvent<int, int> OnHealthChanged = new UnityEvent<int, int>();
    public UnityEvent OnDamaged = new UnityEvent();
    public UnityEvent OnHealed = new UnityEvent();
    public UnityEvent OnDied = new UnityEvent();

    public int Current { get; private set; }
    public int Max => maxHealth;
    private int baseMaxHealth; // for health bonus skill
    public bool IsDead => Current <= 0;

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
        baseMaxHealth = maxHealth;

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
        OnHealthChanged.Invoke(Current, maxHealth);
    }

    /// <summary>Called by anything that hurts the player.</summary>
    public void TakeDamage(int amount)
    {
        if (IsDead || IsInvulnerable || amount <= 0) return;

        Current = Mathf.Max(0, Current - amount);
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
            hurtAudioSource.PlayOneShot(deathAudioClip, deathAudioVolume);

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

        OnDied.Invoke();

        if (destroyOnDeath)
            Destroy(gameObject, destroyDelay);
    }
    
    // to set health bonus skill
    public void SetMaxHealthBonus(float percentage)
{
    percentage = Mathf.Max(0f, percentage);

    // Calculate bonus from ORIGINAL maximum HP
    int bonus = Mathf.CeilToInt(
        baseMaxHealth * percentage
    );

    int newMaxHealth = baseMaxHealth + bonus;

    // Find how much maximum health changed
    int difference = newMaxHealth - maxHealth;

    maxHealth = newMaxHealth;

    // Increase current HP when max HP increases.
    // When max HP decreases, clamp current HP.
    if (!IsDead)
    {
        Current = Mathf.Clamp(
            Current + Mathf.Max(0, difference),
            0,
            maxHealth
        );
    }

    // Update the health UI
    OnHealthChanged.Invoke(Current, maxHealth);

    Debug.Log(
        $"Health: {Current}/{maxHealth}"
    );
}

    
    public bool TryDeflectProjectile(Bullet bullet)
    {
    if (bullet == null)
        return false;

    // Check whether Deflect has been unlocked.
    if (skillManager == null ||
        !skillManager.IsDeflectUnlocked)
        return false;

    // Check whether the Wrench is currently swinging.
    if (weaponShoot == null ||
        !weaponShoot.CanDeflect)
        return false;

    // Redirect the projectile.
    return bullet.Deflect(gameObject);
    }



    private void SetSpriteColor(Color c)
    {
        if (spriteRenderer != null) spriteRenderer.color = c;
    }

    void PlayHurtAudio(){
        if (hurtAudioSource != null)
            hurtAudioSource.Play();
    }
}
