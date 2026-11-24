using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public enum BossPhase { One, Two }

/// <summary>
/// Put a component implementing this on a boss to add a step to its phase-2 transition.
/// Run() is played after the phase-change animation, while the boss is still standing still and invulnerable;
/// phase 2 (and attacking) only starts once it finishes.
/// </summary>
public interface IPhaseTwoAction
{
    IEnumerator Run();
}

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
    [Tooltip("Triggers named in the attack scripts are fired on this Animator (missing triggers are ignored). Found automatically if left empty.")]
    [SerializeField] private Animator animator;
    [Tooltip("Tick if your sprite artwork faces right by default.")]
    [SerializeField] private bool spriteFacesRight = true;
    [Tooltip("Middle of the boss' body relative to its pivot. Leave at 0 if the pivot is already centred; " +
             "if the pivot is at the feet, set Y to about half the boss' height. Attacks aim and measure from here.")]
    [SerializeField] private Vector2 bodyCenterOffset = Vector2.zero;
    GameObject canvas;
    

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

    [Header("Boss Audio")]
    [Tooltip("Roar / stinger when the fight starts. Walking loop = Move Loop Sound above; phase change and death sounds are on their feedback slots below.")]
    [SerializeField] private AudioClip introSound;

    [Header("Phases")]
    [Tooltip("Phase 2 starts when health drops to this fraction.")]
    [SerializeField, Range(0.05f, 0.95f)] private float phaseTwoHealthPercent = 0.5f;
    [Tooltip("The boss is invulnerable and idle for this long while changing phase.")]
    [SerializeField] private float phaseTransitionTime = 1.5f;
    [Tooltip("Animation / effect / tint / events for the phase change. If no effect is assigned, a simple shockwave flash is shown.")]
    [SerializeField] private AttackFeedback phaseTransitionFeedback = new AttackFeedback { animatorTrigger = "PhaseChange" };
    [Tooltip("Untick to hide the orange flash shown at the phase change when no effect is assigned.")]
    [SerializeField] private bool useFallbackShockwave = true;
    [SerializeField] private float fallbackShockwaveRadius = 3.5f;
    [SerializeField] private Color fallbackShockwaveColor = new Color(1f, 0.8f, 0.3f, 0.8f);
    public UnityEvent onPhaseTwoStart = new UnityEvent();

    [Header("Death")]
    [SerializeField] private float deathDestroyDelay = 2f;
    [Tooltip("Animation / effect / tint / events when the boss dies.")]
    [SerializeField] private AttackFeedback deathFeedback = new AttackFeedback { animatorTrigger = "Die" };
    public static event System.Action<BossController> BossDied;

    // ---------------------------------------------------------------- public API used by attacks

    public Rigidbody2D Body => rb;
    public Transform Player => player;
    public LayerMask DamageLayers => damageLayers;
    public BossPhase Phase => phase;
    /// <summary>The boss' pivot (for Boss 2 that's its feet).</summary>
    public Vector2 Position => rb.position;
    /// <summary>Middle of the boss' body (pivot + Body Center Offset).</summary>
    public Vector2 Center => rb.position + bodyCenterOffset;
    public Vector2 BodyCenterOffset => bodyCenterOffset;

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

    private const string IsMovingParam = "IsMoving";

    private Vector2 lastPlayerPos;
    private BossPhase phase = BossPhase.One;
    private bool pendingPhaseTwo;

    private BossAttack[] attacks;
    private BossAttack currentAttack;
    private Collider2D[] bodyColliders;
    private readonly List<BossAttack> candidates = new List<BossAttack>();
    private readonly HashSet<string> animParams = new HashSet<string>();
    private bool bossLoopStarted;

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
        if (animator == null) animator = GetComponentInChildren<Animator>();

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
        canvas = gameObject.transform.GetChild(0).gameObject;
        base.Start();
        canvas.SetActive(false);
    }

    protected override void FixedUpdate()
    {
        if (isDead || player == null) return;
        if (ToggleAI && !bossLoopStarted){
            canvas.SetActive(true);
            StartCoroutine(BossLoop());
        }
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
        bossLoopStarted = true;
        // Wait until the player exists in the scene.
        while (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag(playerTag);
            if (p != null) player = p.transform;
            yield return null;
        }

        PlaySfx(introSound);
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

            // Nothing usable yet (player outside every attack's range): keep walking all the way toward them until one is.
            while (attack == null && !isDead && !pendingPhaseTwo)
            {
                WalkTowardPlayer(ChaseStopDistance);
                yield return null;
                attack = PickAttack(last);
            }
            Stop();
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
            if (a != null && a.IsAvailable(phase) && a.CanUseNow())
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
            WalkTowardPlayer();
            t += Time.deltaTime;
            yield return null;
        }
        Stop();
    }

    // While no attack can reach the player, the boss ignores Idle Min Distance and closes in this far.
    private const float ChaseStopDistance = 0.1f;

    /// <summary>One frame of walking toward the player (stops at idleMinDistance, or at minDistance if given).</summary>
    private void WalkTowardPlayer(float minDistance = -1f)
    {
        if (minDistance < 0f) minDistance = idleMinDistance;

        Vector2 toPlayer = PlayerPosition - Center;
        FaceX(toPlayer.x);

        bool walking = toPlayer.magnitude > minDistance;
        SetVelocity(walking ? toPlayer.normalized * moveSpeed : Vector2.zero);
        SetMoveLoop(walking);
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
        phaseTransitionFeedback.Play(this, Center, transform);

        // No effect assigned? Show a simple expanding flash so there's still visible feedback.
        if (useFallbackShockwave && phaseTransitionFeedback.effect == null)
            Telegraph.Burst(Center, fallbackShockwaveRadius, fallbackShockwaveColor, phaseTransitionTime);

        yield return new WaitForSeconds(phaseTransitionTime);
        phaseTransitionFeedback.Stop();

        // Extra phase-change actions on this boss (e.g. the welder spewing fire). The boss waits for each one.
        foreach (IPhaseTwoAction action in GetComponents<IPhaseTwoAction>())
        {
            Stop();
            yield return action.Run();
        }

        phase = BossPhase.Two;
        pendingPhaseTwo = false;
        Invulnerable = false;
        onPhaseTwoStart.Invoke();
    }

    // ---------------------------------------------------------------- death

    // Called by MobBase.Die() after XP is awarded and OnDied fires.
    protected override void OnDeath()
    {
        BossDied?.Invoke(this);
        
        StopAllCoroutines();   // stops the boss loop and any running attack coroutine
        Stop();

        // Let the running attack clean up its telegraphs/effects first, then turn off the body.
        if (currentAttack != null) currentAttack.Cancel();
        currentAttack = null;

        SetBodyColliders(false);
        deathFeedback.Play(this, Center, transform);

        Destroy(gameObject, deathDestroyDelay);
    }

    // ---------------------------------------------------------------- movement helpers (used by attacks)

    /// <summary>Sets the boss' velocity (units per second).</summary>
    public void SetVelocity(Vector2 velocity)
    {
        rb.linearVelocity = velocity;
        if (animator == null) return;

        // "IsMoving" (bool) drives walk/idle. "Speed" (float) is still set for controllers that use it (Boss 1).
        if (animParams.Contains(IsMovingParam))
            animator.SetBool(IsMovingParam, velocity.sqrMagnitude > 0.0001f);
        if (animParams.Contains("Speed"))
            animator.SetFloat("Speed", velocity.magnitude);
    }

    /// <summary>Stops the boss.</summary>
    public void Stop()
    {
        SetVelocity(Vector2.zero);
        SetMoveLoop(false);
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

    /// <summary>True when the boss sprite is currently mirrored (flipX). Use it to mirror attack prefabs to match.</summary>
    public bool SpriteFlipped => spriteRenderer != null && spriteRenderer.flipX;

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
        FaceX(PlayerPosition.x - Center.x);
    }

    /// <summary>Fires an Animator trigger if an Animator exists and has that trigger. Empty names are ignored.</summary>
    public void PlayAnim(string trigger)
    {
        if (animator == null || string.IsNullOrEmpty(trigger)) return;
        if (animParams.Contains(trigger)) animator.SetTrigger(trigger);
    }
}
