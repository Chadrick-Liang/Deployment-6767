using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>One enemy the pod can release.</summary>
[Serializable]
public class PodSpawnEntry
{
    public MobBase prefab;
    [Tooltip("Relative chance of being picked.")]
    [Min(0f)] public float weight = 1f;
}

/// <summary>
/// Final boss, phase 1: a pod that powers up, opens and releases ONE player clone, then stays open.
///
///   Idle (sealed)  --(Start Delay)-->  Powered  --(Powered Time)-->  Open  --(Open Time)-->  spawn (done)
///
/// Animator (Pod.controller) triggers:
///   Power : Idle -> Powered
///   Open  : Powered -> Open (the Open clip plays the opening frames and holds on the open sprite)
///
/// Call Begin() from the encounter to start it, or tick Auto Start to test it on its own.
/// </summary>
public class SpawnPod : MonoBehaviour
{
    public enum PodState { Sealed, Powered, Open }

    [Header("Spawning")]
    [SerializeField] private List<PodSpawnEntry> spawns = new List<PodSpawnEntry>();
    [Tooltip("Where the clone appears. Empty = the pod's position.")]
    [SerializeField] private Transform spawnPoint;
    [Tooltip("The spawned clone is parented here. Empty = no parent (scene root).")]
    [SerializeField] private Transform spawnParent;

    [Header("Timing (seconds)")]
    [Tooltip("Start by itself when the scene starts (for testing). Off = wait for Begin().")]
    [SerializeField] private bool autoStart = false;
    [Tooltip("Sealed time before the first power-up.")]
    [SerializeField, Min(0f)] private float startDelay = 1f;
    [Tooltip("How long it glows powered before opening.")]
    [SerializeField, Min(0f)] private float poweredTime = 1.5f;
    [Tooltip("Time from the Open trigger until the clone comes out. 0 = the length of the 'Open' animation clip.")]
    [SerializeField, Min(0f)] private float openTime = 0f;
    [Tooltip("Random extra time (0..this) added to the start delay, so pods don't open in sync.")]
    [SerializeField, Min(0f)] private float randomJitter = 0.5f;

    [Header("Animation")]
    [Tooltip("Found on this object if empty.")]
    [SerializeField] private Animator animator;
    [SerializeField] private string powerTrigger = "Power";
    [SerializeField] private string openTrigger = "Open";
    [Tooltip("Name of the opening clip, used when Open Time is 0.")]
    [SerializeField] private string openClipName = "Open";

    [Header("Audio")]
    [SerializeField] private AudioClip powerUpSound;
    [SerializeField] private AudioClip openSound;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

    [Header("Events")]
    public UnityEvent<MobBase> onSpawned = new UnityEvent<MobBase>();

    /// <summary>Raised when the pod releases its clone (the encounter uses it to track the wave).</summary>
    public event Action<SpawnPod, MobBase> Spawned;

    public PodState State { get; private set; } = PodState.Sealed;
    public bool Running => routine != null;
    /// <summary>True once the pod has released its clone.</summary>
    public bool HasSpawned { get; private set; }
    /// <summary>The clone this pod released (null before it spawns, or once it's destroyed).</summary>
    public MobBase SpawnedMob { get; private set; }

    private readonly HashSet<int> triggers = new HashSet<int>();
    private Coroutine routine;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in animator.parameters)
                if (p.type == AnimatorControllerParameterType.Trigger) triggers.Add(p.nameHash);

            foreach (string t in new[] { powerTrigger, openTrigger })
                if (!triggers.Contains(Animator.StringToHash(t)))
                    Debug.LogWarning($"{name}: the Animator has no '{t}' trigger, so that step won't animate.", this);
        }
        else
        {
            Debug.LogWarning($"{name}: no Animator with a controller, the pod won't animate.", this);
        }
    }

    private void Start()
    {
        if (autoStart) Begin();
    }

    // ---------------------------------------------------------------- control

    /// <summary>Powers up, opens and releases the clone. Does nothing if the pod has already been used.</summary>
    public void Begin()
    {
        if (routine == null && State == PodState.Sealed && !HasSpawned)
            routine = StartCoroutine(Run());
    }

    /// <summary>Cancels the pod if it hasn't released its clone yet. A clone already out is left alone.</summary>
    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
    }

    // ---------------------------------------------------------------- sequence (runs once)

    private IEnumerator Run()
    {
        yield return Wait(startDelay + Jitter());

        State = PodState.Powered;
        Fire(powerTrigger);
        PlaySfx(powerUpSound);
        yield return Wait(poweredTime);

        State = PodState.Open;
        Fire(openTrigger);
        PlaySfx(openSound);
        yield return Wait(openTime > 0f ? openTime : OpenClipLength());

        SpawnOne();   // the pod stays open from here on
        routine = null;
    }

    private MobBase SpawnOne()
    {
        MobBase prefab = PickPrefab();
        if (prefab == null)
        {
            Debug.LogWarning($"{name}: no spawn entries with a prefab and a weight above 0.", this);
            return null;
        }

        Vector3 pos = spawnPoint != null ? spawnPoint.position : transform.position;
        pos.z = prefab.transform.position.z;

        MobBase mob = Instantiate(prefab, pos, prefab.transform.rotation, spawnParent);
        mob.name = prefab.name;
        mob.ToggleAI = true;
        HasSpawned = true;
        SpawnedMob = mob;

        onSpawned.Invoke(mob);
        Spawned?.Invoke(this, mob);
        return mob;
    }

    private MobBase PickPrefab()
    {
        float total = 0f;
        foreach (PodSpawnEntry e in spawns)
            if (e != null && e.prefab != null) total += e.weight;
        if (total <= 0f) return null;

        float roll = UnityEngine.Random.value * total;
        MobBase last = null;
        foreach (PodSpawnEntry e in spawns)
        {
            if (e == null || e.prefab == null || e.weight <= 0f) continue;
            last = e.prefab;
            roll -= e.weight;
            if (roll <= 0f) return e.prefab;
        }
        return last;
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Fires one trigger and clears the others, so a stale trigger can't skip a step later.</summary>
    private void Fire(string trigger)
    {
        if (animator == null) return;
        foreach (string t in new[] { powerTrigger, openTrigger })
            if (t != trigger && triggers.Contains(Animator.StringToHash(t))) animator.ResetTrigger(t);
        if (triggers.Contains(Animator.StringToHash(trigger))) animator.SetTrigger(trigger);
    }

    private float OpenClipLength()
    {
        if (animator != null && animator.runtimeAnimatorController != null)
            foreach (AnimationClip clip in animator.runtimeAnimatorController.animationClips)
                if (clip != null && clip.name == openClipName) return clip.length;
        return 0.3f;
    }

    private static WaitForSeconds Wait(float seconds) => new WaitForSeconds(seconds);

    private float Jitter() => randomJitter > 0f ? UnityEngine.Random.Range(0f, randomJitter) : 0f;

    private void PlaySfx(AudioClip clip)
    {
        if (clip != null) SfxPlayer.Play(clip, transform.position, audioOutput, 0.05f);
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 p = spawnPoint != null ? spawnPoint.position : transform.position;
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(p, 0.3f);
    }
}
