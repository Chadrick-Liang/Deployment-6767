using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// One "stage" of an attack (wind-up, dash, impact, ...) that you can dress up from the Inspector:
///   - fire an Animator trigger on the boss
///   - tint the boss sprite
///   - play an effect (a DISABLED scene object, or a prefab)
///   - invoke UnityEvents (sound effects, screen shake, ...)
/// Every attack script exposes several of these, so you can change visuals without touching code.
/// </summary>
[Serializable]
public class AttackFeedback
{
    [Tooltip("Animator trigger fired on the boss' Animator when this stage starts. Leave empty for none.")]
    public string animatorTrigger = "";

    [Tooltip("Tint the boss sprite while this stage is playing.")]
    public bool tintBoss = false;
    public Color tint = Color.white;

    [Tooltip("Effect to play. Either a DISABLED object in the scene (re-enabled so its animation restarts) or a prefab (spawned).")]
    public GameObject effect;

    [Tooltip("Seconds until the effect removes itself. 0 = it lasts until this stage ends.")]
    [Min(0f)] public float effectDuration = 0f;

    [Tooltip("Sound played when this stage starts (goes through the boss' mixer group). Cut off when the stage ends.")]
    public AudioClip sound;
    [Tooltip("Optional loop that plays for as long as this stage lasts (charge hum, dash whoosh, airborne wind...).")]
    public AudioClip loopSound;

    [Tooltip("Invoked when this stage starts (sound effects, camera shake...).")]
    public UnityEvent onPlay = new UnityEvent();

    private BossController ownerBoss;
    private GameObject instance;          // the running effect (scene object or spawned copy)
    private Coroutine removeRoutine;
    private AudioSource loop;
    private AudioSource oneShot;

    /// <summary>Call once at startup: hides scene-object effects until they're needed.</summary>
    public void Initialize()
    {
        if (effect != null && effect.scene.IsValid())
            effect.SetActive(false);
    }

    /// <summary>
    /// Starts the stage. 'position' is where a spawned effect appears; 'parent' lets it follow the boss;
    /// 'moveToPosition' also moves an existing scene-object effect to that position (e.g. slam impact point).
    /// </summary>
    public void Play(BossController boss, Vector2 position, Transform parent = null, bool moveToPosition = false)
    {
        ownerBoss = boss;

        boss.PlayAnim(animatorTrigger);
        if (tintBoss) boss.SetTint(tint);
        onPlay.Invoke();

        oneShot = boss.PlaySfxFor(sound, 0f);
        SfxPlayer.StopLoop(ref loop);
        loop = boss.StartLoopSfx(loopSound);

        if (effect == null) return;
        RemoveEffect();   // restart cleanly if it's still running from before

        if (effect.scene.IsValid())
        {
            // Scene object: toggle it off/on so its animation plays from the start.
            if (moveToPosition) effect.transform.position = position;
            effect.SetActive(false);
            effect.SetActive(true);
            instance = effect;

            if (effectDuration > 0f)
                removeRoutine = boss.StartCoroutine(RemoveAfter(effectDuration));
        }
        else
        {
            // Prefab: spawn a copy.
            instance = UnityEngine.Object.Instantiate(effect, position, Quaternion.identity, parent);

            if (effectDuration > 0f)
                UnityEngine.Object.Destroy(instance, effectDuration);
        }
    }

    /// <summary>
    /// Ends the stage: removes the tint, and removes the effect if it has no timer
    /// (effects with a duration remove themselves). force = remove no matter what (used when cancelling).
    /// </summary>
    public void Stop(bool force = false)
    {
        SfxPlayer.StopLoop(ref loop);

        // The stage is over: don't let its sound run on past it.
        if (oneShot != null)
        {
            if (oneShot.GetComponent<SfxCutoff>() == null)
                oneShot.gameObject.AddComponent<SfxCutoff>().Init(oneShot, 0.08f, 0.08f);
            oneShot = null;
        }

        if (tintBoss && ownerBoss != null)
            ownerBoss.ClearTint();

        if (effectDuration <= 0f || force)
            RemoveEffect();
    }

    private IEnumerator RemoveAfter(float delay)
    {
        yield return new WaitForSeconds(delay);
        removeRoutine = null;
        RemoveEffect();
    }

    private void RemoveEffect()
    {
        if (removeRoutine != null && ownerBoss != null)
        {
            ownerBoss.StopCoroutine(removeRoutine);
            removeRoutine = null;
        }

        if (instance == null) return;

        if (instance == effect) instance.SetActive(false);              // scene object: hide it again
        else UnityEngine.Object.Destroy(instance);                       // spawned copy: delete it
        instance = null;
    }
}

/// <summary>
/// Base class for every boss attack. Put attack scripts on the SAME GameObject as BossController;
/// the controller finds them automatically and picks one each cycle.
///
/// To make a new attack: inherit from this, override Execute() (a coroutine that performs the
/// whole attack) and Cancel() (clean-up if the boss dies mid-attack).
/// </summary>
public abstract class BossAttack : MonoBehaviour
{
    [Header("Selection")]
    [Tooltip("First phase this attack can be chosen in (1 = from the start).")]
    [SerializeField, Min(1)] protected int availableFromPhase = 1;
    [Tooltip("Last phase this attack can be chosen in. 0 = no limit.")]
    [SerializeField, Min(0)] protected int availableUntilPhase = 0;
    [Tooltip("Higher = chosen more often. 0 = never chosen. You can also just untick the component to disable an attack.")]
    [SerializeField, Min(0f)] private float weight = 1f;

    [Header("Range & Cooldown")]
    [Tooltip("Only chosen when the player is at least this far from the boss' centre.")]
    [SerializeField, Min(0f)] protected float minRange = 0f;
    [Tooltip("Only chosen when the player is within this distance of the boss' centre. 0 = no limit.")]
    [SerializeField, Min(0f)] protected float maxRange = 0f;
    [Tooltip("Seconds after this attack finishes before it can be chosen again.")]
    [SerializeField, Min(0f)] protected float cooldown = 0f;

    [Header("Events")]
    [Tooltip("Invoked each time this attack damages a target (hit sound, screen shake...). Not used by attacks that only spawn projectiles.")]
    public UnityEvent onHitTarget = new UnityEvent();
    [Tooltip("Optional. Plays when this attack damages the player.")]
    [SerializeField] protected AudioClip hitTargetSound;

    private float nextHitSoundTime;

    /// <summary>Call whenever this attack damages a target: fires onHitTarget and plays the hit sound (rate-limited).</summary>
    protected void NotifyHit()
    {
        onHitTarget.Invoke();
        if (Time.time < nextHitSoundTime) return;
        nextHitSoundTime = Time.time + 0.25f;
        Boss.PlaySfx(hitTargetSound);
    }

    /// <summary>The boss this attack belongs to.</summary>
    protected BossController Boss { get; private set; }

    /// <summary>The player's position (last known position if the player is gone).</summary>
    protected Vector2 PlayerPos => Boss.PlayerPosition;

    private Telegraph activeTelegraph;

    public float Weight => weight;

    private float readyTime;

    /// <summary>True while the attack is waiting out its cooldown.</summary>
    public bool OnCooldown => Time.time < readyTime;

    /// <summary>True if the attack is enabled, weighted and allowed in this phase (ignores range and cooldown).</summary>
    public bool IsAvailableInPhase(int phase)
    {
        return enabled && weight > 0f && phase >= availableFromPhase
               && (availableUntilPhase <= 0 || phase <= availableUntilPhase);
    }

    /// <summary>True if the controller is allowed to pick this attack right now.</summary>
    public bool IsAvailable(int phase)
    {
        return IsAvailableInPhase(phase) && !OnCooldown && PlayerInAttackRange() && CanUseNow();
    }

    /// <summary>True when the player is between Min Range and Max Range.</summary>
    protected bool PlayerInAttackRange()
    {
        if (minRange <= 0f && maxRange <= 0f) return true;
        float dist = Vector2.Distance(Boss.Center, PlayerPos);
        return dist >= minRange && (maxRange <= 0f || dist <= maxRange);
    }

    /// <summary>
    /// Extra per-frame condition for special cases (e.g. "player is in my hit box"). Default: always usable.
    /// If no attack can be used, the boss keeps walking toward the player until one can.
    /// </summary>
    public virtual bool CanUseNow() => true;

    /// <summary>Runs the attack, then starts its cooldown. Called by BossController.</summary>
    public IEnumerator Run()
    {
        yield return Execute();
        readyTime = Time.time + cooldown;
    }

    protected virtual void Awake()
    {
        Boss = GetComponent<BossController>();
    }

    // Unity calls this in the editor when the component is added; subclasses use it to set sensible defaults.
    protected virtual void Reset() { }

    /// <summary>The whole attack, written as a coroutine. The controller waits for it to finish.</summary>
    public abstract IEnumerator Execute();

    /// <summary>Called if the attack is interrupted (boss died). Remove telegraphs/effects and undo any state changes.</summary>
    public virtual void Cancel()
    {
        StopAllCoroutines();
        CloseTelegraph();
    }

    // ------------------------------------------------------------ helpers shared by all attacks

    /// <summary>Calls Initialize() on each feedback slot. Call from your Awake.</summary>
    protected void InitFeedbacks(params AttackFeedback[] feedbacks)
    {
        foreach (AttackFeedback f in feedbacks) f.Initialize();
    }

    /// <summary>Stops every given feedback slot immediately. Handy inside Cancel().</summary>
    protected void ForceStopFeedbacks(params AttackFeedback[] feedbacks)
    {
        foreach (AttackFeedback f in feedbacks) f.Stop(true);
    }

    /// <summary>Spawns a filled telegraph (and remembers it so Cancel/CloseTelegraph can remove it).</summary>
    protected Telegraph SpawnFillTelegraph(Vector2 position, float radius, Color color, Transform follow = null, bool showOuter = true)
    {
        CloseTelegraph();
        activeTelegraph = Telegraph.Spawn(position, radius, color, follow, showOuter);
        return activeTelegraph;
    }

    /// <summary>Spawns a ring-only telegraph (range outline).</summary>
    protected Telegraph SpawnOutlineTelegraph(Vector2 position, float radius, Color color, Transform follow = null)
    {
        CloseTelegraph();
        activeTelegraph = Telegraph.SpawnOutline(position, radius, color, follow);
        return activeTelegraph;
    }

    protected void CloseTelegraph()
    {
        if (activeTelegraph != null) activeTelegraph.Close();
        activeTelegraph = null;
    }

    /// <summary>
    /// Grows a telegraph's fill from 0 to 1 over 'duration'.
    /// If trackPlayerTime > 0 the telegraph follows the player for that long, then stays locked.
    /// </summary>
    protected IEnumerator FillTelegraph(Telegraph telegraph, float duration, float trackPlayerTime = 0f)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            telegraph.SetProgress(t / duration);

            if (t < trackPlayerTime)
                telegraph.transform.position = PlayerPos;

            yield return null;
        }
        telegraph.SetProgress(1f);
    }

    /// <summary>
    /// Damages every IDamageable inside the circle, once each (tracked in alreadyHit).
    /// Only objects on the boss' Damage Layers are considered, and the boss never hurts itself.
    /// </summary>
    protected void DealAreaDamage(Vector2 center, float radius, int damage, HashSet<IDamageable> alreadyHit)
    {
        Collider2D[] cols = Physics2D.OverlapCircleAll(center, radius, Boss.DamageLayers);
        foreach (Collider2D col in cols)
        {
            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target == null || target is BossController || alreadyHit.Contains(target)) continue;

            alreadyHit.Add(target);
            target.TakeDamage(damage);
            NotifyHit();
        }
    }
}
