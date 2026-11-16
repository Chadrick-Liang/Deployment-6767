using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public enum BossPhase { One, Two }

/// <summary>
/// The boss' brain. It owns movement, references, phases and death, and runs this loop:
///     idle (walk toward the player)  ->  pick an attack  ->  run it  ->  repeat
///
/// The attacks themselves live in separate scripts (DashAttack, AreaAttack, LeapAttack, HomingAttack...)
/// that inherit from BossAttack and sit on this same GameObject. Add/remove/disable them freely.
///
/// Health, damage flash, tint, XP and the OnHealthChanged / OnDied events come from MobBase.
/// The base "Move Speed" is the walking speed between attacks.
/// </summary>
public class BossController : MobBase
{
    [Header("References")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [Tooltip("Optional. Triggers named in the attack scripts are fired on this Animator (missing triggers are ignored).")]
    [SerializeField] private Animator animator;
    [Tooltip("Tick if your sprite artwork faces right by default.")]
    [SerializeField] private bool spriteFacesRight = true;

    [Header("Targeting")]
    [SerializeField] private string playerTag = "Player";
    [Tooltip("Boss attacks can only hurt objects on these layers. Set this to your Player layer.")]
    [SerializeField] private LayerMask damageLayers = ~0;

    [Header("Movement (between attacks)")]
    [Tooltip("Pause after the fight starts, before the first attack cycle.")]
    [SerializeField] private float startDelay = 1.5f;
    [Tooltip("How long the boss walks around between attacks.")]
    [SerializeField] private float idleTime = 1.2f;
    [Tooltip("The boss stops walking toward the player once it is this close.")]
    [SerializeField] private float idleMinDistance = 3f;

    [Header("Phases")]
    [Tooltip("Phase 2 starts when health drops to this fraction.")]
    [SerializeField, Range(0.05f, 0.95f)] private float phaseTwoHealthPercent = 0.5f;
    [Tooltip("The boss is invulnerable and idle for this long while changing phase.")]
    [SerializeField] private float phaseTransitionTime = 1.5f;
    [Tooltip("Animation / effect / tint / events for the phase change. If no effect is assigned, a simple shockwave flash is shown.")]
    [SerializeField] private AttackFeedback phaseTransitionFeedback = new AttackFeedback { animatorTrigger = "PhaseChange" };
    [SerializeField] private float fallbackShockwaveRadius = 3.5f;
    [SerializeField] private Color fallbackShockwaveColor = new Color(1f, 0.8f, 0.3f, 0.8f);
    public UnityEvent onPhaseTwoStart = new UnityEvent();

    [Header("Death")]
    [SerializeField] private float deathDestroyDelay = 2f;
    [Tooltip("Animation / effect / tint / events when the boss dies.")]
    [SerializeField] private AttackFeedback deathFeedback = new AttackFeedback { animatorTrigger = "Die" };

    // ---------------------------------------------------------------- public API used by attacks

    public Rigidbody2D Body => rb;
    public Transform Player => player;
    public LayerMask DamageLayers => damageLayers;
    public BossPhase Phase => phase;
    public Vector2 Position => rb.position;

    /// <summary>Player position; remembers the last known position if the player object disappears.</summary>
    public Vector2 PlayerPosition
    {
        get
        {
            if (player != null) lastPlayerPos = player.position;
            return lastPlayerPos;
        }
    }

    // ---------------------------------------------------------------- private state

    private Vector2 lastPlayerPos;
    private BossPhase phase = BossPhase.One;
    private bool pendingPhaseTwo;

    private BossAttack[] attacks;
    private BossAttack currentAttack;
    private Collider2D[] bodyColliders;
    private readonly List<BossAttack> candidates = new List<BossAttack>();
    private readonly HashSet<string> animParams = new HashSet<string>();

    // ---------------------------------------------------------------- setup

    protected override void Reset()
    {
        base.Reset();   // rigidbody + collider setup (Awake switches the body to Kinematic at runtime)

        // Boss-flavoured defaults when the component is first added.
        maxHealth = 100;
        xpReward = 10;
        flashCount = 1;
        flashDuration = 0.16f;
    }

    protected override void Awake()
    {
        // Resolved before base.Awake() so the damage flash uses this renderer.
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        base.Awake();

        // Kinematic: we move the boss ourselves (velocity / position), physics never pushes it around.
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        // Remember which animator parameters exist so we never fire a trigger that isn't there.
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
                animParams.Add(p.name);

        attacks = GetComponents<BossAttack>();
        bodyColliders = GetComponentsInChildren<Collider2D>();

        phaseTransitionFeedback.Initialize();
        deathFeedback.Initialize();
    }

    protected override void Start()
    {
        base.Start();
        StartCoroutine(BossLoop());
    }

    // Only flash the main sprite (not attack effects parented under the boss).
    protected override SpriteRenderer[] GetFlashRenderers()
    {
        return spriteRenderer != null ? new[] { spriteRenderer } : new SpriteRenderer[0];
    }

    // The boss is driven by the BossLoop coroutine instead of MobBase's per-FixedUpdate AI.
    protected override void HandleAI() { }

    // ---------------------------------------------------------------- main loop

    private IEnumerator BossLoop()
    {
        // Wait until the player exists in the scene.
        while (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag(playerTag);
            if (p != null) player = p.transform;
            yield return null;
        }

        yield return new WaitForSeconds(startDelay);

        BossAttack last = null;

        while (!isDead)
        {
            // Phase change happens between attacks, never in the middle of one.
            if (phase == BossPhase.One && pendingPhaseTwo)
                yield return PhaseTransition();

            // Walk around for a moment...
            yield return Idle(idleTime);

            // ...then run a randomly chosen attack and wait for it to finish.
            BossAttack attack = PickAttack(last);
            if (attack == null) continue;

            last = attack;
            currentAttack = attack;
            yield return attack.Execute();
            currentAttack = null;
        }
    }

    /// <summary>Weighted random pick among attacks available in the current phase (never the same one twice in a row).</summary>
    private BossAttack PickAttack(BossAttack last)
    {
        candidates.Clear();
        foreach (BossAttack a in attacks)
            if (a != null && a.IsAvailable(phase))
                candidates.Add(a);

        if (candidates.Count > 1 && last != null)
            candidates.Remove(last);

        if (candidates.Count == 0) return null;

        float total = 0f;
        foreach (BossAttack a in candidates) total += a.Weight;

        float roll = Random.value * total;
        foreach (BossAttack a in candidates)
        {
            roll -= a.Weight;
            if (roll <= 0f) return a;
        }
        return candidates[candidates.Count - 1];
    }

    /// <summary>Between attacks the boss slowly walks toward the player (until idleMinDistance).</summary>
    private IEnumerator Idle(float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            Vector2 toPlayer = PlayerPosition - rb.position;
            FaceX(toPlayer.x);

            SetVelocity(toPlayer.magnitude > idleMinDistance
                ? toPlayer.normalized * moveSpeed
                : Vector2.zero);

            t += Time.deltaTime;
            yield return null;
        }
        Stop();
    }

    // ---------------------------------------------------------------- phases

    // Flags phase 2 as soon as health drops under the threshold.
    public override void TakeDamage(int amount)
    {
        base.TakeDamage(amount);

        if (!isDead && phase == BossPhase.One && (float)currentHealth / maxHealth <= phaseTwoHealthPercent)
            pendingPhaseTwo = true;
    }

    private IEnumerator PhaseTransition()
    {
        Stop();
        Invulnerable = true;
        phaseTransitionFeedback.Play(this, rb.position, transform);

        // No effect assigned? Show a simple expanding flash so there's still visible feedback.
        if (phaseTransitionFeedback.effect == null)
            Telegraph.Burst(rb.position, fallbackShockwaveRadius, fallbackShockwaveColor, phaseTransitionTime);

        yield return new WaitForSeconds(phaseTransitionTime);

        phaseTransitionFeedback.Stop();
        phase = BossPhase.Two;
        pendingPhaseTwo = false;
        Invulnerable = false;
        onPhaseTwoStart.Invoke();
    }

    // ---------------------------------------------------------------- death

    // Called by MobBase.Die() after XP is awarded and OnDied fires.
    protected override void OnDeath()
    {
        StopAllCoroutines();   // stops the boss loop and any running attack coroutine
        Stop();

        // Let the running attack clean up its telegraphs/effects first, then turn off the body.
        if (currentAttack != null) currentAttack.Cancel();
        currentAttack = null;

        SetBodyColliders(false);
        deathFeedback.Play(this, rb.position, transform);

        Destroy(gameObject, deathDestroyDelay);
    }

    // ---------------------------------------------------------------- movement helpers (used by attacks)

    /// <summary>Sets the boss' velocity (units per second).</summary>
    public void SetVelocity(Vector2 velocity)
    {
        rb.linearVelocity = velocity;
        if (animator != null && animParams.Contains("Speed"))
            animator.SetFloat("Speed", velocity.magnitude);
    }

    /// <summary>Stops the boss.</summary>
    public void Stop()
    {
        SetVelocity(Vector2.zero);
    }

    /// <summary>Instantly moves the boss.</summary>
    public void Teleport(Vector2 position)
    {
        rb.position = position;
    }

    /// <summary>Enables/disables the boss' colliders (e.g. while airborne during the leap).</summary>
    public void SetBodyColliders(bool enabled)
    {
        foreach (Collider2D c in bodyColliders)
            if (c != null) c.enabled = enabled;
    }

    // ---------------------------------------------------------------- visual helpers (used by attacks)

    /// <summary>True when the boss is looking right (last direction passed to FaceX).</summary>
    public bool FacingRight { get; private set; } = true;

    /// <summary>Flips the sprite to look toward a horizontal direction (dx &lt; 0 = left).</summary>
    public void FaceX(float dx)
    {
        if (Mathf.Abs(dx) < 0.05f) return;
        FacingRight = dx > 0f;
        if (spriteRenderer != null)
            spriteRenderer.flipX = spriteFacesRight ? !FacingRight : FacingRight;
    }

    public void FacePlayer()
    {
        FaceX(PlayerPosition.x - rb.position.x);
    }

    /// <summary>Fires an Animator trigger if an Animator exists and has that trigger. Empty names are ignored.</summary>
    public void PlayAnim(string trigger)
    {
        if (animator == null || string.IsNullOrEmpty(trigger)) return;
        if (animParams.Contains(trigger)) animator.SetTrigger(trigger);
    }
}
