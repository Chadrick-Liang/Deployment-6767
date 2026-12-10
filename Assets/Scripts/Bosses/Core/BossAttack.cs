using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// One stage of an attack (wind-up, dash, impact...) set up in the Inspector. It can:
///   - fire an Animator trigger on the boss
///   - play an effect (a disabled scene object, or a prefab)
///   - invoke UnityEvents (sounds, screen shake...)
/// Attack scripts expose several of these so visuals can change without code.
/// </summary>
[Serializable]
public class AttackFeedback
{
    [Tooltip("Animator trigger fired on the boss' Animator when this stage starts. Leave empty for none.")]
    public string animatorTrigger = "";

    [Tooltip("Effect to play. Either a DISABLED object in the scene (re-enabled so its animation restarts) or a prefab (spawned).")]
    public GameObject effect;

    [Tooltip("Seconds until the effect removes itself. 0 = it lasts until this stage ends.")]
    [Min(0f)] public float effectDuration = 0f;

    [Tooltip("Invoked when this stage starts (sound effects, camera shake...).")]
    public UnityEvent onPlay = new UnityEvent();

    private BossController ownerBoss;
    private GameObject instance;          // the running effect (scene object or spawned copy)
    private Coroutine removeRoutine;

    /// <summary>Call once at startup. Hides scene-object effects until needed.</summary>
    public void Initialize()
    {
        if (effect != null && effect.scene.IsValid())
            effect.SetActive(false);
    }

    /// <summary>
    /// Starts the stage. 'position' is where a spawned effect appears, 'parent' lets it follow the boss,
    /// and 'moveToPosition' also moves a scene-object effect to 'position'.
    /// </summary>
    public void Play(BossController boss, Vector2 position, Transform parent = null, bool moveToPosition = false)
    {
        ownerBoss = boss;

        boss.PlayAnim(animatorTrigger);
        onPlay.Invoke();


        if (effect == null) return;
        RemoveEffect();   // restart cleanly if it's still running

        if (effect.scene.IsValid())
        {
            // Scene object: toggle it off and on so its animation restarts.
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
    /// Ends the stage: removes the effect if it has no duration (timed effects remove themselves).
    /// force = remove it anyway (used when cancelling).
    /// </summary>
    public void Stop(bool force = false)
    {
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
/// Base class for every boss attack. Put attack scripts on the same GameObject as BossController;
/// the controller finds them and picks one each cycle.
///
/// To make a new attack, override Execute() (a coroutine for the whole attack)
/// and Cancel() (clean-up if the boss dies mid-attack).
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
    /// <summary>Call whenever this attack damages a target. Fires onHitTarget.</summary>
    protected void NotifyHit()
    {
        onHitTarget.Invoke();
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
    /// Extra condition for special cases (e.g. "player is in my hit box"). Default: always usable.
    /// If no attack is usable, the boss walks toward the player until one is.
    /// </summary>
    public virtual bool CanUseNow() => true;

    /// <summary>Runs the attack, cuts its sound, then starts its cooldown. Called by BossController.</summary>
    public IEnumerator Run()
    {
        yield return Execute();
        CutAttackSound();
        readyTime = Time.time + cooldown;
    }

    private AudioSource attackSoundSource;

    /// <summary>Plays the attack's sound (replacing any previous one). It fades out quickly when the attack ends or is cancelled.</summary>
    protected void PlayAttackSound(AudioClip clip)
    {
        CutAttackSound();
        attackSoundSource = Boss.PlaySfxFor(clip, 0f);
    }

    /// <summary>Fades out the attack sound now (e.g. when the damaging part ends before the attack does).</summary>
    protected void CutAttackSound()
    {
        if (attackSoundSource != null && attackSoundSource.GetComponent<SfxCutoff>() == null)
            attackSoundSource.gameObject.AddComponent<SfxCutoff>().Init(attackSoundSource, 0.1f, 0.1f);
        attackSoundSource = null;
    }

    protected virtual void Awake()
    {
        Boss = GetComponent<BossController>();
    }

    // Unity calls this in the editor when the component is added. Subclasses use it to set defaults.
    protected virtual void Reset() { }

    /// <summary>The whole attack, written as a coroutine. The controller waits for it to finish.</summary>
    public abstract IEnumerator Execute();

    /// <summary>Called if the attack is interrupted (boss died). Removes telegraphs and effects and undoes state changes.</summary>
    public virtual void Cancel()
    {
        StopAllCoroutines();
        CloseTelegraph();
        CutAttackSound();
    }

    // ------------------------------------------------------------ helpers shared by all attacks

    /// <summary>Calls Initialize() on each feedback slot. Call from your Awake.</summary>
    protected void InitFeedbacks(params AttackFeedback[] feedbacks)
    {
        foreach (AttackFeedback f in feedbacks) f.Initialize();
    }

    /// <summary>Stops every given feedback slot now. Useful in Cancel().</summary>
    protected void ForceStopFeedbacks(params AttackFeedback[] feedbacks)
    {
        foreach (AttackFeedback f in feedbacks) f.Stop(true);
    }

    /// <summary>Spawns a fill telegraph and remembers it so Cancel/CloseTelegraph can remove it.</summary>
    protected Telegraph SpawnFillTelegraph(Vector2 position, float radius, Color color, Transform follow = null, bool showOuter = true)
    {
        CloseTelegraph();
        activeTelegraph = Telegraph.Spawn(position, radius, color, follow, showOuter);
        return activeTelegraph;
    }

    protected void CloseTelegraph()
    {
        if (activeTelegraph != null) activeTelegraph.Close();
        activeTelegraph = null;
    }

    /// <summary>
    /// Grows a telegraph's fill from 0 to 1 over 'duration'.
    /// If trackPlayerTime > 0, it follows the player for that long, then stays put.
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
    /// Damages every IDamageable in the circle once (tracked in alreadyHit).
    /// Only checks the boss' Damage Layers, and never hurts a boss.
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
