using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Add a component with this to a boss to add an extra step to its phase changes.
/// Run(newPhase) plays after the phase-change animation, while the boss is still and invulnerable.
/// The new phase starts once it finishes. Check newPhase to act only on the phase you want.
/// </summary>
public interface IPhaseAction
{
    IEnumerator Run(int newPhase);
}

/// <summary>
/// Add a component with this to a boss to play an entrance before the fight (e.g. BossIntroEmerge).
/// It runs when the fight starts. The boss is invulnerable and the health bar hidden until it finishes.
/// </summary>
public interface IBossIntro
{
    IEnumerator Play(BossController boss);
}

/// <summary>One phase change: when it happens and how it looks.</summary>
[System.Serializable]
public class BossPhaseChange
{
    [Tooltip("The next phase starts when health drops to this fraction. Keep the list in descending order.")]
    [Range(0.05f, 0.95f)] public float healthPercent = 0.5f;
    [Tooltip("The boss is invulnerable and idle for this long while changing phase.")]
    public float transitionTime = 1.5f;
    [Tooltip("Animation / effect / events for the phase change.")]
    public AttackFeedback feedback = new AttackFeedback { animatorTrigger = "PhaseChange" };
    [Tooltip("Invoked when the new phase starts.")]
    public UnityEvent onPhaseStart = new UnityEvent();
}

/// <summary>
/// The boss' brain. Handles movement, phases and death, and runs this loop:
///     walk toward the player -> pick an attack -> run it -> repeat
///
/// Each attack is a separate BossAttack script (DashAttack, AreaAttack...) on this same GameObject.
/// Add, remove or disable them freely.
///
/// Health, damage flash, XP and the OnHealthChanged / OnDied events come from MobBase.
/// MobBase's Move Speed is the walking speed between attacks.
/// </summary>
public class BossController : MobBase
{
    [Header("References")]
    [SerializeField] protected SpriteRenderer spriteRenderer;
    [Tooltip("Triggers named in the attack scripts are fired on this Animator (missing triggers are ignored). Found automatically if left empty.")]
    [SerializeField] private Animator animator;
    [Tooltip("Middle of the boss' body relative to its pivot. Leave at 0 if the pivot is already centred; " +
             "if the pivot is at the feet, set Y to about half the boss' height. Attacks aim and measure from here.")]
    [SerializeField] protected Vector2 bodyCenterOffset = Vector2.zero;
    [Tooltip("Hidden until the fight starts (the boss health bar canvas). Found automatically if left empty.")]
    [SerializeField] private GameObject healthBarRoot;

    [Header("Targeting")]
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
    [Tooltip("The boss starts in phase 1; each entry adds one more phase (entry 1 = phase 2, entry 2 = phase 3...).")]
    [SerializeField] private List<BossPhaseChange> phaseChanges = new List<BossPhaseChange> { new BossPhaseChange() };
    [Tooltip("Invoked with the new phase number whenever a phase starts (after phase 1).")]
    public UnityEvent<int> onPhaseStart = new UnityEvent<int>();

    [Header("Footsteps (synced to the walk animation)")]
    [Tooltip("One footstep, played each time a foot lands in the walk animation. When set, it replaces the Move Loop Sound " +
             "(a looping clip can't stay in step with the legs).")]
    [SerializeField] private AudioClip footstepSound;
    [Tooltip("Name of the walk state in the Animator Controller.")]
    [SerializeField] private string walkStateName = "Move";
    [Tooltip("When each foot lands, as a fraction of one walk cycle (0-1). One entry per foot.")]
    [SerializeField] private float[] footstepTimes = { 0.25f, 0.75f };
    [Tooltip("Each footstep fades out after this many seconds so the next one isn't buried. 0 = play the whole clip.")]
    [SerializeField, Min(0f)] private float footstepMaxDuration = 0.45f;

    [Header("Death")]
    [SerializeField] private float deathDestroyDelay = 2f;
    [Tooltip("Animation / effect / events when the boss dies.")]
    [SerializeField] private AttackFeedback deathFeedback = new AttackFeedback { animatorTrigger = "Die" };
    public static event System.Action<BossController> BossDied;

    // ---------------------------------------------------------------- public API used by attacks

    public Rigidbody2D Body => rb;
    public Transform Player => player;
    public LayerMask DamageLayers => damageLayers;
    /// <summary>Current phase, starting at 1.</summary>
    public int Phase => phase;
    public int PhaseCount => phaseChanges.Count + 1;
    /// <summary>The boss' pivot (for Boss 2 that's its feet).</summary>
    public Vector2 Position => rb.position;
    /// <summary>Middle of the boss' body (pivot + Body Center Offset).</summary>
    public Vector2 Center => rb.position + bodyCenterOffset;
    public Vector2 BodyCenterOffset => bodyCenterOffset;
    /// <summary>The boss' main sprite.</summary>
    public SpriteRenderer MainSprite => spriteRenderer;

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
    private int phase = 1;

    private BossAttack[] attacks;
    private BossAttack currentAttack;
    private Collider2D[] bodyColliders;
    private readonly List<BossAttack> candidates = new List<BossAttack>();
    private readonly HashSet<string> animParams = new HashSet<string>();
    private bool bossLoopStarted;
    private int walkStateHash;
    private float lastWalkCycleTime = -1f;

    // ---------------------------------------------------------------- setup

    protected override void Reset()
    {
        base.Reset();   // rigidbody + collider setup (Awake makes the body Kinematic at runtime)

        // Boss defaults when the component is first added.
        maxHealth = 100;
        xpReward = 10f;
        flashCount = 1;
        flashDuration = 0.16f;
    }

    protected override void Awake()
    {
        // Resolved before base.Awake() so the damage flash uses this renderer.
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        base.Awake();

        // Kinematic: the code moves the boss, physics never pushes it.
        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.gravityScale = 0f;

        // Remember which animator parameters exist so missing ones are skipped.
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (AnimatorControllerParameter p in animator.parameters)
                animParams.Add(p.name);

        // A footstep clip replaces the move loop sound.
        walkStateHash = Animator.StringToHash(walkStateName);
        if (footstepSound != null) moveLoopSound = null;

        attacks = GetComponents<BossAttack>();
        bodyColliders = GetComponentsInChildren<Collider2D>();

        foreach (BossPhaseChange change in phaseChanges) change.feedback.Initialize();
        deathFeedback.Initialize();

        if (healthBarRoot == null)
        {
            Canvas c = GetComponentInChildren<Canvas>(true);
            if (c != null) healthBarRoot = c.gameObject;
        }
    }

    protected override void Start()
    {
        base.Start();
        if (healthBarRoot != null) healthBarRoot.SetActive(false);
    }

    protected virtual void Update() => UpdateFootsteps();

    // Plays a footstep each time the walk cycle passes one of the Footstep Times.
    private void UpdateFootsteps()
    {
        if (footstepSound == null || animator == null || isDead || footstepTimes == null || footstepTimes.Length == 0)
        {
            lastWalkCycleTime = -1f;
            return;
        }

        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        if (state.shortNameHash != walkStateHash)
        {
            lastWalkCycleTime = -1f;
            return;
        }

        float now = state.normalizedTime;   // counts up across loops: 1.25 = a quarter into the second loop
        if (lastWalkCycleTime < 0f || now < lastWalkCycleTime)
        {
            lastWalkCycleTime = now;
            return;
        }

        foreach (float t in footstepTimes)
        {
            if (Mathf.Floor(now - t) > Mathf.Floor(lastWalkCycleTime - t))
            {
                SfxPlayer.PlayFor(footstepSound, transform.position,
                    moveLoopOutput != null ? moveLoopOutput : audioOutput, footstepMaxDuration, pitchVariation);
                break;   // at most one step per frame
            }
        }
        lastWalkCycleTime = now;
    }

    // Bosses can't be stunned or knocked back.
    public override bool ImmuneToCrowdControl => true;

    // Only flash the main sprite (not attack effects parented under the boss).
    protected override SpriteRenderer[] GetFlashRenderers()
    {
        return spriteRenderer != null ? new[] { spriteRenderer } : new SpriteRenderer[0];
    }

    protected override void HandleAI()
    {
        if (bossLoopStarted) return;
        bossLoopStarted = true;
        StartCoroutine(BossLoop());
    }

    // ---------------------------------------------------------------- main loop
    private IEnumerator BossLoop()
    {
        // Play the intro, if any. With an intro, the intro decides when the room alarm starts.
        BossArenaAlarm alarm = GetComponent<BossArenaAlarm>();
        IBossIntro intro = GetComponent<IBossIntro>();
        if (intro == null && alarm != null) alarm.Begin();

        if (intro != null)
        {
            Stop();
            Invulnerable = true;
            yield return intro.Play(this);
            Invulnerable = false;
        }

        if (healthBarRoot != null) healthBarRoot.SetActive(true);
        yield return new WaitForSeconds(startDelay);

        BossAttack last = null;

        while (!isDead)
        {
            // Phase changes only happen between attacks, one phase at a time (even if a hit skipped several).
            while (PhaseChangeDue)
                yield return PhaseTransition();

            yield return Idle(idleTime);

            BossAttack attack = PickAttack(last);

            // No attack usable yet. If one is just on cooldown, keep walking as normal;
            // otherwise the player is out of range of every attack, so close in until one is usable.
            while (attack == null && !isDead && !PhaseChangeDue)
            {
                WalkTowardPlayer(AnyAttackOffCooldown() ? ChaseStopDistance : -1f);
                yield return null;
                attack = PickAttack(last);
            }
            Stop();
            if (attack == null) continue;

            last = attack;
            currentAttack = attack;
            yield return attack.Run();
            currentAttack = null;
        }
    }

    private bool AnyAttackOffCooldown()
    {
        foreach (BossAttack a in attacks)
            if (a != null && a.IsAvailableInPhase(phase) && !a.OnCooldown)
                return true;
        return false;
    }

    /// <summary>Weighted random pick among the usable attacks. Avoids repeating the last one if there is another choice.</summary>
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

    /// <summary>Between attacks the boss walks toward the player (stopping at idleMinDistance).</summary>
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

    /// <summary>
    /// One frame of walking toward the player (stops at idleMinDistance, or minDistance if given).
    /// Override to change how the boss moves between attacks.
    /// </summary>
    protected virtual void WalkTowardPlayer(float minDistance = -1f)
    {
        if (minDistance < 0f) minDistance = idleMinDistance;

        Vector2 toPlayer = PlayerPosition - Center;
        FaceX(toPlayer.x);

        bool walking = toPlayer.magnitude > minDistance;
        SetVelocity(walking ? toPlayer.normalized * moveSpeed : Vector2.zero);
        SetMoveLoop(walking);
    }

    // ---------------------------------------------------------------- phases

    /// <summary>True when health has dropped to the next phase's threshold.</summary>
    private bool PhaseChangeDue =>
        !isDead && phase < PhaseCount && (float)currentHealth / maxHealth <= phaseChanges[phase - 1].healthPercent;

    private IEnumerator PhaseTransition()
    {
        BossPhaseChange change = phaseChanges[phase - 1];
        int newPhase = phase + 1;

        Stop();
        Invulnerable = true;
        change.feedback.Play(this, Center, transform);

        yield return new WaitForSeconds(change.transitionTime);
        change.feedback.Stop();

        // Run any extra phase-change actions (e.g. the welder's fires), one after another.
        foreach (IPhaseAction action in GetComponents<IPhaseAction>())
        {
            Stop();
            yield return action.Run(newPhase);
        }

        phase = newPhase;
        Invulnerable = false;
        change.onPhaseStart.Invoke();
        onPhaseStart.Invoke(newPhase);
    }

    // ---------------------------------------------------------------- death

    // Called by MobBase.Die() after XP is awarded and OnDied fires.
    protected override void OnDeath()
    {
        BossDied?.Invoke(this);

        StopAllCoroutines();   // stops the boss loop and any running attack coroutine
        Stop();

        // Cancel every attack, not just the running one: earlier attacks can leave hazards behind
        // (e.g. the welder's fires). Then turn off the body and drop RAM.
        foreach (BossAttack a in attacks)
            if (a != null) a.Cancel();
        currentAttack = null;

        SetBodyColliders(false);
        deathFeedback.Play(this, Center, transform);
        BossRamDrop ramDrop = GetComponent<BossRamDrop>();
        if (ramDrop != null)
            ramDrop.DropRAM(Center);

        RemoveAfterDeath();
    }

    /// <summary>Removes the boss once it has died. Override to remove it some other way (e.g. the Director flying off).</summary>
    protected virtual void RemoveAfterDeath() => Destroy(gameObject, deathDestroyDelay);

    // ---------------------------------------------------------------- movement helpers (used by attacks)

    /// <summary>Sets the boss' velocity (units per second).</summary>
    public void SetVelocity(Vector2 velocity)
    {
        rb.linearVelocity = velocity;
        if (animator == null) return;

        // "IsMoving" drives walk/idle. "Speed" is also set for controllers that use it.
        if (animParams.Contains(IsMovingParam))
            animator.SetBool(IsMovingParam, velocity.sqrMagnitude > 0.0001f);
        if (animParams.Contains("Speed"))
            animator.SetFloat("Speed", velocity.magnitude);
    }

    /// <summary>Stops the boss and its move sound.</summary>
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

    /// <summary>True when the boss sprite is mirrored (flipX). Use it to mirror attack prefabs to match.</summary>
    public bool SpriteFlipped => spriteRenderer != null && spriteRenderer.flipX;

    /// <summary>Flips the sprite to look toward a horizontal direction (dx &lt; 0 = left).</summary>
    public void FaceX(float dx)
    {
        if (Mathf.Abs(dx) < 0.05f) return;
        FacingRight = dx > 0f;
        if (spriteRenderer != null)
            spriteRenderer.flipX = !FacingRight;   // artwork faces right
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

    /// <summary>Sets an Animator bool if the Animator has it. Empty names are ignored.</summary>
    public void SetAnimBool(string name, bool value)
    {
        if (animator == null || string.IsNullOrEmpty(name)) return;
        if (animParams.Contains(name)) animator.SetBool(name, value);
    }
}
