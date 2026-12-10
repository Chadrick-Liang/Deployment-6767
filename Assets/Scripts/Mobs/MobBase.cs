using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Events;
using UnityEngine.Playables;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]
public abstract class MobBase : MonoBehaviour, IDamageable, IStunnable, IRobotTarget
{
    [Header("Enemy Classification")]
    [Tooltip("Robot targets receive the Electric Wrench level 3 damage bonus.")]
    [SerializeField] private bool isRobot = true;

    [Header("Status Effects")]
    [SerializeField] private Color stunnedTint = new Color(0.35f, 0.85f, 1f, 1f);

    [Header("Stats")]
    [SerializeField] protected int maxHealth = 20;
    [SerializeField] protected float moveSpeed = 1.5f;
    [SerializeField] protected int damage = 5;

    [Header("Rewards")]
    [SerializeField, Min(0)] protected int xpReward = 1;
    public int XpReward => xpReward;
    [SerializeField, Min(0)] protected int ramReward = 0;

    [Header("Damage Flash")]
    [SerializeField] protected Color flashColor = Color.red;
    [Tooltip("Total time the flicker lasts.")]
    [SerializeField] protected float flashDuration = 0.3f;
    [Tooltip("How many times it blinks red during the flicker.")]
    [SerializeField] protected int flashCount = 3;

    [Header("Death")]
    [Tooltip("Played on the mob's Animator when it dies, then the mob is removed. " +
             "Doesn't need a state in the Animator Controller. Leave empty to remove the mob instantly.")]
    [SerializeField] protected AnimationClip deathClip;
    [Tooltip("Material for the body while the death clip plays. The death effect is a bright explosion, so it should " +
             "ignore room lighting. Empty = URP's Sprite-Unlit-Default.")]
    [SerializeField] protected Material deathMaterial;

    [Header("Hit Audio")]
    [Tooltip("Plays each time this enemy takes damage and survives.")]
    [SerializeField] protected AudioClip hurtSound;
    [Tooltip("Optional. Plays when this enemy dies. Leave empty to use Hurt Sound.")]
    [SerializeField] protected AudioClip deathSound;
    [Tooltip("Random pitch +/- this amount so repeated hits don't sound identical. 0 = off.")]
    [SerializeField, Range(0f, 0.5f)] protected float pitchVariation = 0.1f;
    [Tooltip("Hurt sounds closer together than this (seconds) are skipped, e.g. multi-shot volleys.")]
    [SerializeField, Min(0f)] protected float minTimeBetweenHurtSounds = 0.06f;
    [Tooltip("Mixer group every sound from this enemy goes through (Enemies).")]
    [SerializeField] protected UnityEngine.Audio.AudioMixerGroup audioOutput;

    [Header("Behaviour Audio")]
    [Tooltip("Plays once when the enemy wakes up and starts hunting the player.")]
    [SerializeField] protected AudioClip alertSound;
    [Tooltip("Optional loop while the enemy walks (footsteps, skitter, servo hum...).")]
    [SerializeField] protected AudioClip moveLoopSound;
    [Tooltip("Mixer group for the movement loop (Enemy Movement). Empty = Audio Output.")]
    [SerializeField] protected UnityEngine.Audio.AudioMixerGroup moveLoopOutput;

    [Header("Health Events")]
    [Tooltip("Invoked with (current health, max health) after every hit.")]
    public UnityEvent<int, int> OnHealthChanged = new UnityEvent<int, int>();
    [Tooltip("Invoked once when the mob dies.")]
    public UnityEvent OnDied = new UnityEvent();

    // Switched on at runtime by RoomEncounter / SpawnPod / FinalBossEncounter when this enemy should start fighting.
    [HideInInspector] public bool ToggleAI;

    [Tooltip("Tag of the object this mob targets. If the tag is on a child of the player, the object with the player's Rigidbody2D is used.")]
    [SerializeField] protected string playerTag = "Player";

    // get stunned by nailgun using stunned skill
    [Header("Stun")]
    private float stunTimer;

    // get thrown back
    [Header("Knockback")]
    private bool isKnockedBack;
    private Vector2 knockbackDirection;
    private float knockbackRemaining;
    private float mobknockbackSpeed;

    // layer mask for the wall to check for nearby walls when thrown back
    private int wallLayerMask;
    [SerializeField, Min(0f)] private float wallPadding = 0.02f;

  // for the homing shot
    public virtual Vector2 AimPoint
    {
        get
        {
            if (aimRenderer == null) aimRenderer = GetComponentInChildren<SpriteRenderer>();
            return aimRenderer != null && aimRenderer.enabled && aimRenderer.sprite != null
                ? (Vector2)aimRenderer.bounds.center
                : (Vector2)transform.position;
        }
    }
    private SpriteRenderer aimRenderer;

    public int Current => currentHealth;
    public int Max => maxHealth;
    public bool IsDead => isDead;
    /// <summary>
    /// Final boss enemies (every phase: clones, hands, Director). They ignore Knockback and Wall Pin,
    /// and their projectiles can't be deflected.
    /// </summary>
    public virtual bool IsFinalBoss => false;
    public bool IsRobot => isRobot;
    public bool IsStunned => stunTimer > 0f;
    /// <summary>True while a knockback push is moving this mob.</summary>
    public bool IsKnockedBack => isKnockedBack;

    // check room
    public RoomController Room { get; private set; }
    public void SetRoom(RoomController room)
    {
        Room = room;
    }

    /// <summary>While true, TakeDamage is ignored.</summary>
    public bool Invulnerable { get; set; }

    protected int currentHealth;
    protected Transform player;
    protected Rigidbody2D rb;
    protected BoxCollider2D body;          // the mob's solid hitbox (bullets hit this)
    protected Collider2D playerBody;       // the player's hurtbox (or its solid collider if it has none)
    protected bool isDead;

    private SpriteRenderer[] renderers;
    private Color[] originalColors;   // colours at startup
    private Color[] restColors;       // colours to return to after a flash (original or tinted)
    private Coroutine flashRoutine;
    private PlayableGraph deathGraph;
    private float nextHurtSoundTime;
    private bool alerted;
    private AudioSource moveLoop;
    private bool stunTintActive;

    /// <summary>Mixer group this enemy's sounds use (attacks can borrow it).</summary>
    public UnityEngine.Audio.AudioMixerGroup AudioOutput => audioOutput;

    /// Editor only: runs when the script is first added (or Reset from the component menu).
    /// Sets up the Rigidbody2D and fits the BoxCollider2D to the sprite, matching the other mobs.
    protected virtual void Reset()
    {
        Rigidbody2D body2D = GetComponent<Rigidbody2D>();
        body2D.bodyType = RigidbodyType2D.Dynamic;
        body2D.gravityScale = 0f;
        body2D.mass = 10f;
        body2D.freezeRotation = true;
        body2D.interpolation = RigidbodyInterpolation2D.Interpolate;
        body2D.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        BoxCollider2D box = GetComponent<BoxCollider2D>();
        box.isTrigger = false;
        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null && sr.sprite != null)
        {
            Bounds b = sr.sprite.bounds;
            box.offset = transform.InverseTransformPoint(sr.transform.TransformPoint(b.center));
            box.size = b.size;
        }

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0) gameObject.layer = enemyLayer;
    }

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        body = GetComponent<BoxCollider2D>();

        wallLayerMask = LayerMask.GetMask("Wall");

if (wallLayerMask == 0)
{
    Debug.LogWarning($"{name}: Wall layer not found. Knockback wall detection is disabled.");
}

        rb.gravityScale = 0f;
        rb.freezeRotation = true;

        // Looped runs: mobs get tougher each time the player takes Next Stage.
        if (CurrentRun.MobHealthMultiplier != 1f)
        {
            int baseHealth = maxHealth;
            maxHealth = CurrentRun.ScaleMobHealth(baseHealth);
            Debug.Log($"[MobBase] {name} HP {baseHealth} -> {maxHealth} " +
                      $"(loop {CurrentRun.LoopCount}, x{CurrentRun.MobHealthMultiplier:0.##})", this);
        }

        currentHealth = maxHealth;

        renderers = GetFlashRenderers();
        originalColors = new Color[renderers.Length];
        restColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            originalColors[i] = renderers[i].color;
            restColors[i] = originalColors[i];
        }
    }

    protected virtual void Start()
    {
        player = FindPlayer();
        if (player == null) Debug.LogWarning($"{name}: no object tagged '{playerTag}' found.");

        if (player != null)
        {
            // Aim at the body (the hurtbox), not the feet collider.
            PlayerMovement pm = player.GetComponent<PlayerMovement>();
            if (pm != null && pm.Hurtbox != null) playerBody = pm.Hurtbox;
            else
                foreach (Collider2D c in player.GetComponentsInChildren<Collider2D>())
                    if (!c.isTrigger) { playerBody = c; break; }
        }
    }

    /// <summary>
    /// The player's root: the object with its Rigidbody2D (and solid collider).
    /// The tag may also sit on a child (e.g. the sprite "Body"), and FindGameObjectWithTag returns any of the
    /// tagged objects, so climb from whichever one we got to the body that owns it.
    /// </summary>
    protected Transform FindPlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag(playerTag);
        if (p == null) return null;

        Rigidbody2D body2D = p.GetComponentInParent<Rigidbody2D>();
        return body2D != null ? body2D.transform : p.transform;
    }

    // middle of this mob's visible body. Sprite pivots are at the feet
    protected Vector2 BodyCenter()
    {
        SpriteRenderer s = GetComponentInChildren<SpriteRenderer>();
        if (s != null && s.sprite != null) return s.bounds.center;
        return ColliderCenter(body != null ? body : GetComponent<Collider2D>(), transform);
    }

    protected Vector2 PlayerCenter()
    {
        return ColliderCenter(playerBody, player);
    }

    // fallback if the collider is missing
    protected static Vector2 ColliderCenter(Collider2D col, Transform fallback)
    {
        if (col != null) return col.bounds.center;
        return fallback != null ? (Vector2)fallback.position : Vector2.zero;
    }

    protected MeleeHitbox CreateContactHitbox(float sizeScale = 1f)
    {
        GameObject go = new GameObject("ContactHitbox");
        go.transform.SetParent(transform, false);

        int hitboxLayer = LayerMask.NameToLayer("EnemyHitbox");
        if (hitboxLayer >= 0) go.layer = hitboxLayer;
        else Debug.LogWarning($"{name}: no 'EnemyHitbox' layer, contact hitbox may not touch the player.");

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        if (body != null)
        {
            box.offset = body.offset;
            box.size = body.size * sizeScale;
        }

        MeleeHitbox hitbox = go.AddComponent<MeleeHitbox>();
        hitbox.Init(damage, transform, LayerMask.GetMask("Player"));

        go.SetActive(false);
        return hitbox;
    }

    protected virtual void FixedUpdate()
{
    if (isDead)
        return;

    // Handle stun before running enemy AI.
    if (IsStunned)
    {
        stunTimer -= Time.fixedDeltaTime;
        rb.linearVelocity = Vector2.zero;
        SetMoveLoop(false);

        if (stunTimer <= 0f)
        {
            stunTimer = 0f;
            if (stunTintActive)
            {
                stunTintActive = false;
                ClearTint();
            }
            OnStunEnded();
        }

        return;
    }

// Handle knockback before normal AI
if (isKnockedBack)
{
    float step = Mathf.Min(
        mobknockbackSpeed * Time.fixedDeltaTime,
        knockbackRemaining
    );

    float allowedStep = step;
    bool hitWall = false;

    if (wallLayerMask != 0 && body != null)
    {
        RaycastHit2D hit = Physics2D.BoxCast(
            body.bounds.center,
            body.bounds.size,
            0f,
            knockbackDirection,
            step,
            wallLayerMask
        );

        if (hit.collider != null)
        {
            hitWall = true;
            allowedStep = Mathf.Max(0f, hit.distance - wallPadding);
        }
    }

    if (allowedStep > 0f)
    {
        rb.MovePosition(
            rb.position + knockbackDirection * allowedStep
        );

        knockbackRemaining -= allowedStep;
    }

    // Stop knockback if a wall blocks the enemy.
    if (hitWall || knockbackRemaining <= 0.001f)
    {
        isKnockedBack = false;
        knockbackRemaining = 0f;
        OnKnockbackEnded();
    }

    return;
}

    if (player == null)
        return;

    if (ToggleAI)
    {
        PlayAlertOnce();
        HandleAI();
    }
}

    /// <summary>Plays the alert sound the first time the AI runs.</summary>
    protected void PlayAlertOnce()
    {
        if (alerted) return;
        alerted = true;
        PlaySfx(alertSound);
    }

    protected abstract void HandleAI();

    /// <summary>The sprites that flash/tint. Defaults to every SpriteRenderer under this object.</summary>
    protected virtual SpriteRenderer[] GetFlashRenderers()
    {
        return GetComponentsInChildren<SpriteRenderer>(true);
    }

    public virtual void TakeDamage(int amount)
    {
        if (isDead || Invulnerable || amount <= 0) return;

        int healthBefore = currentHealth;
        currentHealth = Mathf.Max(0, currentHealth - amount);
        CurrentRun.RecordDamageDealt(healthBefore - currentHealth);   // overkill not counted
        OnHealthChanged.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0)
        {
            // Counted here, not in Die(): an Exploder blowing itself up also calls Die() but isn't a kill.
            CurrentRun.RecordEnemyKilled(this is BossController);
            PlayHitAudio(deathSound != null ? deathSound : hurtSound);
            Die();
            return;
        }

        if (Time.time >= nextHurtSoundTime)
        {
            PlayHitAudio(hurtSound);
            nextHurtSoundTime = Time.time + minTimeBetweenHurtSounds;
        }

        Flash();
    }

    /// <summary>Plays a clip from a short-lived object, so it isn't cut off if this enemy is destroyed.</summary>
    protected void PlayHitAudio(AudioClip clip)
    {
        if (clip == null) return;

        var go = new GameObject("SFX " + clip.name);
        go.transform.position = transform.position;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = 1f;   // loudness is set by the mixer group
        src.spatialBlend = 0f; // 2D: same loudness anywhere on screen
        src.pitch = 1f + Random.Range(-pitchVariation, pitchVariation);
        src.outputAudioMixerGroup = audioOutput;
        src.Play();
        Destroy(go, clip.length / Mathf.Max(0.05f, src.pitch) + 0.1f);
    }

    // ------------------------------------------------------------ general sfx helpers

    /// <summary>Plays a one-shot from this enemy through its mixer group (with slight pitch variation).</summary>
    public void PlaySfx(AudioClip clip)
    {
        SfxPlayer.Play(clip, transform.position, audioOutput, pitchVariation);
    }

    /// <summary>Like PlaySfx, but the sound is faded out and stopped after maxDuration seconds (the length of its effect).</summary>
    public AudioSource PlaySfxFor(AudioClip clip, float maxDuration)
    {
        return SfxPlayer.PlayFor(clip, transform.position, audioOutput, maxDuration, pitchVariation);
    }

    /// <summary>Starts a loop that follows this enemy. Keep the result and stop it with StopLoopSfx.</summary>
    public AudioSource StartLoopSfx(AudioClip clip)
    {
        return SfxPlayer.StartLoop(clip, transform, audioOutput);
    }

    public void StopLoopSfx(ref AudioSource loop) => SfxPlayer.StopLoop(ref loop);

    /// <summary>
    /// Turns the movement loop on/off. Call wherever the enemy sets its IsMoving animation.
    /// Stopping PAUSES the loop and starting again resumes where it was, so long loops don't keep
    /// replaying their (often quiet) beginning every time the enemy takes a step. Removed on death.
    /// </summary>
    protected void SetMoveLoop(bool moving)
    {
        if (moving && !isDead)
        {
            if (moveLoop == null)
                moveLoop = SfxPlayer.StartLoop(moveLoopSound, transform, moveLoopOutput != null ? moveLoopOutput : audioOutput);
            else if (!moveLoop.isPlaying)
                moveLoop.UnPause();
        }
        else if (moveLoop != null)
        {
            if (isDead) SfxPlayer.StopLoop(ref moveLoop);
            else moveLoop.Pause();
        }
    }

    // ------------------------------------------------------------ flash / tint

    protected void Flash()
    {
        if (renderers.Length == 0 || flashCount <= 0) return;

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        float half = flashDuration / (flashCount * 2f);
        WaitForSeconds wait = new WaitForSeconds(half);

        for (int n = 0; n < flashCount; n++)
        {
            foreach (SpriteRenderer r in renderers)
                if (r != null) r.color = flashColor;
            yield return wait;
            ApplyRestColors();
            yield return wait;
        }

        flashRoutine = null;
    }

    /// <summary>Tints the mob's sprites until ClearTint is called. Damage flashes return to this tint.</summary>
    public void SetTint(Color tint)
    {
        for (int i = 0; i < restColors.Length; i++)
            restColors[i] = tint;

        if (flashRoutine == null) ApplyRestColors();
    }

    /// <summary>Restores the sprites' original colours.</summary>
    public void ClearTint()
    {
        for (int i = 0; i < restColors.Length; i++)
            restColors[i] = originalColors[i];

        if (flashRoutine == null) ApplyRestColors();
    }

    private void ApplyRestColors()
    {
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) renderers[i].color = restColors[i];
    }

    // ------------------------------------------------------------ death

    protected void Die()
    {
        if (isDead) return;

        isDead = true;
        stunTimer = 0f;
        stunTintActive = false;
        SetMoveLoop(false);

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
            ApplyRestColors();
        }

        AwardXP();
        AwardRAM();
        OnDied.Invoke();
        OnDeath();
    }

    /// <summary>What happens to the body after death. Default: plays deathClip (if set), then removes the mob.</summary>
    protected virtual void OnDeath()
    {
        Animator animator = GetComponent<Animator>();
        if (deathClip == null || animator == null)
        {
            Destroy(gameObject);
            return;
        }

        // The corpse stops moving and can't be hit or touch the player.
        // Child colliders (e.g. contact hitboxes) are attached to this body, so this turns them off too.
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        // The death clip swaps this body's sprite for an explosion: draw it unlit and untinted
        // (the body's lit material and any hurt / stun tint made it look dark).
        SpriteRenderer body = GetComponent<SpriteRenderer>();
        if (body != null)
        {
            Material unlit = deathMaterial != null ? deathMaterial : DefaultUnlitMaterial;
            if (unlit != null) body.sharedMaterial = unlit;
            body.color = Color.white;
        }

        // Play the clip directly on the Animator, overriding its controller,
        // so every mob can share one clip without a Death state in each controller.
        AnimationPlayableUtilities.PlayClip(animator, deathClip, out deathGraph);
        StartCoroutine(RemoveAfterDeathClip());
    }

    private static Material defaultUnlitMaterial;
    private static Material DefaultUnlitMaterial
    {
        get
        {
            if (defaultUnlitMaterial == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (shader != null) defaultUnlitMaterial = new Material(shader) { name = "Mob Death (Unlit)" };
            }
            return defaultUnlitMaterial;
        }
    }

    private IEnumerator RemoveAfterDeathClip()
    {
        yield return new WaitForSeconds(deathClip.length);
        Destroy(gameObject);
    }

    protected virtual void OnDestroy()
    {
        if (deathGraph.IsValid()) deathGraph.Destroy();
    }

    private void AwardXP()
    {
        if (xpReward <= 0) return;

        if (player == null) player = FindPlayer();
        if (player == null) return;

        PlayerExperience experience = player.GetComponentInParent<PlayerExperience>();
        if (experience == null) experience = player.GetComponentInChildren<PlayerExperience>();

        if (experience != null)
        {
            Debug.Log(
                $"[Mob XP] {gameObject.name} " +
                $"(Instance ID: {GetInstanceID()}) " +
                $"awarding {xpReward} XP.",
                gameObject
            );

            experience.AddXP(xpReward);
        }
        else
        {
            Debug.LogWarning(
                $"{name}: PlayerExperience not found on " +
                $"{player.name} or its parents/children."
            );
        }
    }

    private void AwardRAM()
    {
        if (ramReward <= 0)
            return;

        if (RAMManager.Instance != null)
        {
            RAMManager.Instance.AddRAM(ramReward);
        }
        else
        {
            Debug.LogWarning($"{name}: RAMManager not found!");
        }
    }

    // get stunned by nailgun using stunned skill method
    public void Stun(float duration) => Stun(duration, stunnedTint);

    /// <summary>Stun with a specific tint (e.g. Wall Pin uses grey instead of the default blue).</summary>
    public void Stun(float duration, Color tint)
{
    if (isDead || duration <= 0f)
        return;

    bool wasAlreadyStunned = IsStunned;

    // Refresh the stun if another stun is applied.
    stunTimer = Mathf.Max(stunTimer, duration);

    if (!wasAlreadyStunned)
    {
        rb.linearVelocity = Vector2.zero;
        SetMoveLoop(false);
        OnStunStarted();
    }

    if (!stunTintActive)
    {
        stunTintActive = true;
        SetTint(tint);
    }

    Debug.Log($"{name} stunned for {duration:F1} seconds!");
}
    protected virtual void OnStunStarted() { }
    protected virtual void OnStunEnded() { }


    // check distance between mob and wall
    public bool TryStunNearWall(
    float maxDistance,
    float duration,
    LayerMask wallLayer)
{
    if (isDead || IsFinalBoss || maxDistance <= 0f || duration <= 0f)
        return false;

    if (body == null)
        return false;

    // Search around the enemy for nearby wall colliders.
    Vector2 enemyCenter = body.bounds.center;

    // Include the enemy's size in the search radius.
    float searchRadius = maxDistance + body.bounds.extents.magnitude;

    Collider2D[] nearbyWalls = Physics2D.OverlapCircleAll(
        enemyCenter,
        searchRadius,
        wallLayer
    );

    foreach (Collider2D wall in nearbyWalls)
    {
        if (wall == null)
            continue;

        // Find the closest points between the enemy and wall.
        Vector2 wallPoint = wall.ClosestPoint(enemyCenter);
        Vector2 enemyPoint = body.ClosestPoint(wallPoint);

        float distance = Vector2.Distance(enemyPoint, wallPoint);

        if (distance <= maxDistance)
        {
            Stun(duration);

            Debug.Log(
                $"[Wall Pin] {name} stunned! " +
                $"Wall distance: {distance:F2}"
            );

            return true;
        }
    }

    return false;
}

    // ---- Wall Pin support ----

    /// <summary>Gap knockback leaves between this mob and a wall; closer than this = already at the wall.</summary>
    public float KnockbackWallPadding => wallPadding;

    /// <summary>
    /// Sweeps this mob's hitbox along 'direction' and returns the first wall it would touch within
    /// maxDistance (hit.distance = gap between the mob and that wall). False if none.
    /// </summary>
    public bool TryFindWallAlong(Vector2 direction, float maxDistance, LayerMask walls, out RaycastHit2D wallHit)
    {
        wallHit = default;
        if (isDead || body == null || maxDistance <= 0f || direction.sqrMagnitude < 0.0001f)
            return false;

        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(walls);
        filter.useTriggers = false;

        RaycastHit2D[] hits = new RaycastHit2D[4];
        int count = body.Cast(direction.normalized, filter, hits, maxDistance);
        float best = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance < best)
            {
                best = hits[i].distance;
                wallHit = hits[i];
            }
        }
        return count > 0;
    }

    // get thrown back method
    public void ApplyKnockback(Vector2 direction, float distance)
{
    if (isDead || IsFinalBoss || IsStunned || isKnockedBack ||
        distance <= 0f || direction.sqrMagnitude < 0.0001f)
        return;

    direction.Normalize();

    isKnockedBack = true;
    knockbackDirection = direction;
    knockbackRemaining = distance;
    mobknockbackSpeed = distance / 0.2f;

    rb.linearVelocity = Vector2.zero;

    OnKnockbackStarted();
}
    protected virtual void OnKnockbackStarted()
    {
        
    }
    
    protected virtual void OnKnockbackEnded()
    {
        
    }

}
