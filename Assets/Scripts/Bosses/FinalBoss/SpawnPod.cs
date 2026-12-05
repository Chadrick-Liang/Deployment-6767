using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Rendering.Universal;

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
///
/// Effects: while powered the pod is "being assembled": its Animator plays a shake that builds up (float parameter
/// Build, 0..1, fed from here), with jolts that throw sparks, clank and flick a small warm light. It flashes white when the pod opens
/// (with a steam burst and a small shake), then glows softly while open. The released clone glitches in
/// (CloneGlitchFx). When the phase ends the encounter calls VentAndPowerDown(): steam, the light dies, the pod dims.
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
    [Tooltip("The clone stands still inside the pod this long (while it glitches in) before it starts moving.")]
    [SerializeField, Min(0f)] private float spawnHoldTime = 0.6f;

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

    [Header("Effects")]
    [Tooltip("Point light on the pod (Default + Enemies sorting layers). Off until the pod powers up.")]
    [SerializeField] private Light2D podLight;
    [Tooltip("Small warm light flickering while the pod is assembled (an accent, not the main effect).")]
    [SerializeField] private Color poweredColor = new Color(1f, 0.55f, 0.25f, 1f);
    [SerializeField, Min(0f)] private float poweredIntensity = 0.9f;

    [Header("Powered: being assembled")]
    [Tooltip("Animator float (0..1) that blends the Powered shake from a light rattle to a violent shake.")]
    [SerializeField] private string buildParameter = "Build";
    [Tooltip("Seconds between jolts at the start / end of the powered time (they get closer together).")]
    [SerializeField] private Vector2 joltInterval = new Vector2(0.45f, 0.1f);
    [SerializeField] private Color sparkHot = new Color(1f, 0.92f, 0.55f, 1f);
    [SerializeField] private Color sparkCool = new Color(1f, 0.4f, 0.1f, 1f);
    [SerializeField, Min(0)] private int sparksPerJolt = 7;
    [Tooltip("Extra light added for a moment on each jolt (welding flash).")]
    [SerializeField, Min(0f)] private float joltLightBoost = 2f;
    [SerializeField, Range(0f, 1f)] private float joltShake = 0.04f;
    [Tooltip("Optional clank / weld sounds, one picked per jolt.")]
    [SerializeField] private AudioClip[] joltSounds = new AudioClip[0];
    [SerializeField] private Color openFlashColor = new Color(1f, 0.92f, 0.96f, 1f);
    [SerializeField, Min(0f)] private float openFlashIntensity = 4.5f;
    [SerializeField, Min(0.01f)] private float openFlashTime = 0.4f;
    [Tooltip("Steady glow while the pod stands open.")]
    [SerializeField] private Color openIdleColor = new Color(1f, 0.3f, 0.35f, 1f);
    [SerializeField, Min(0f)] private float openIdleIntensity = 0.8f;
    [SerializeField, Min(0)] private int openSteam = 18;
    [SerializeField, Range(0f, 1f)] private float openShake = 0.25f;
    [Tooltip("Unlit soft halo behind the pod, so the red still reads on the dark blue floor. 0 = no halo.")]
    [SerializeField, Min(0f)] private float haloSize = 2.8f;
    [SerializeField, Range(0f, 1f)] private float haloAlpha = 0.6f;
    [Tooltip("Shown on the pod while the Director pings it (optional brief flash).")]
    [SerializeField, Min(0f)] private float pingFlashIntensity = 3f;

    [Header("Power down (end of phase)")]
    [SerializeField, Min(0.1f)] private float ventTime = 1.4f;
    [SerializeField] private Color ventedTint = new Color(0.5f, 0.5f, 0.56f, 1f);
    [SerializeField] private AudioClip ventSound;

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

    private SpriteRenderer podRenderer;
    private ParticleSystem sparks;
    private float nextJolt;
    private float joltFlash;
    private int buildHash;
    private bool hasBuildParam;
    private SpriteRenderer halo;
    private ParticleSystem steam;
    private float poweredAt;
    private float openedAt;
    private float pingFlash;
    private float lightFade = 1f;   // 0 once vented
    private bool vented;

    /// <summary>Where the Director's ping beam lands (the middle of the pod sprite).</summary>
    public Vector3 PingTarget => podRenderer != null ? podRenderer.bounds.center : transform.position;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        // The sprite lives on the Visual child, which the Animator shakes (the root and its collider stay put).
        Transform visual = transform.Find("Visual");
        podRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : GetComponent<SpriteRenderer>();
        if (podLight != null) { podLight.intensity = 0f; podLight.enabled = false; }

        if (animator != null && animator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.type == AnimatorControllerParameterType.Trigger) triggers.Add(p.nameHash);
                if (p.type == AnimatorControllerParameterType.Float && p.name == buildParameter) hasBuildParam = true;
            }
            buildHash = Animator.StringToHash(buildParameter);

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
            routine = StartCoroutine(Run(true));
    }

    /// <summary>Like Begin, but skips the start delay (the encounter has already pinged the pod).</summary>
    public void BeginImmediately()
    {
        if (routine == null && State == PodState.Sealed && !HasSpawned)
            routine = StartCoroutine(Run(false));
    }

    /// <summary>A short flash on the pod's light (hit by the Director's ping).</summary>
    public void Ping() => pingFlash = 1f;

    /// <summary>Cancels the pod if it hasn't released its clone yet. A clone already out is left alone.</summary>
    public void Stop()
    {
        if (routine != null) StopCoroutine(routine);
        routine = null;
    }

    // ---------------------------------------------------------------- sequence (runs once)

    private IEnumerator Run(bool useDelay)
    {
        if (useDelay) yield return Wait(startDelay + Jitter());

        State = PodState.Powered;
        poweredAt = Time.time;
        Fire(powerTrigger);
        AudioSource powerSrc = PlaySfx(powerUpSound);
        yield return Wait(poweredTime);
        yield return WaitForShakeRest();   // open on the shake's rest frame, so it lines up with the still pod

        State = PodState.Open;
        openedAt = Time.time;
        Fire(openTrigger);
        SfxPlayer.Cut(powerSrc);   // the power-up sound ends as the pod opens
        float openFor = openTime > 0f ? openTime : OpenClipLength();
        PlaySfx(openSound, openFor);   // cut as the clone comes out
        CameraShaker.Shake(openShake);
        EmitSteam(openSteam);
        yield return Wait(openFor);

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
        // The clone appears inside the pod: ignore the pod's collider until it has walked out,
        // otherwise physics shoves it out underneath.
        StartCoroutine(IgnorePodUntilClear(mob));
        mob.ToggleAI = spawnHoldTime <= 0f;
        if (spawnHoldTime > 0f) StartCoroutine(ReleaseAfter(mob, spawnHoldTime));
        HasSpawned = true;
        CloneGlitchFx glitch = mob.GetComponent<CloneGlitchFx>();
        if (glitch != null) glitch.PlaySpawnIn();
        EmitSteam(openSteam / 2);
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

    /// <summary>
    /// The Powered shake loops start and end on the pod's rest pose. Waits (at most one loop) until the
    /// animation wraps round to that frame, so switching to Open doesn't snap the pod out of a tilted pose.
    /// </summary>
    private IEnumerator WaitForShakeRest()
    {
        if (animator == null || !hasBuildParam) yield break;
        AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
        int loop = Mathf.FloorToInt(info.normalizedTime);
        float timeout = Mathf.Max(0.1f, info.length) + 0.1f;
        while (timeout > 0f)
        {
            info = animator.GetCurrentAnimatorStateInfo(0);
            if (Mathf.FloorToInt(info.normalizedTime) != loop) yield break;   // just wrapped: rest frame
            timeout -= Time.deltaTime;
            yield return null;
        }
    }

    private IEnumerator ReleaseAfter(MobBase mob, float delay)
    {
        yield return Wait(delay);
        if (mob != null && !mob.IsDead) mob.ToggleAI = true;
    }

    private IEnumerator IgnorePodUntilClear(MobBase mob)
    {
        Collider2D[] mine = GetComponentsInChildren<Collider2D>();
        Collider2D[] theirs = mob.GetComponentsInChildren<Collider2D>();
        SetIgnore(mine, theirs, true);
        yield return Wait(0.2f);
        while (mob != null && !mob.IsDead && Overlapping(mine, theirs)) yield return Wait(0.1f);
        if (mob != null) SetIgnore(mine, theirs, false);
    }

    private static void SetIgnore(Collider2D[] a, Collider2D[] b, bool ignore)
    {
        foreach (Collider2D x in a)
            foreach (Collider2D y in b)
                if (x != null && y != null) Physics2D.IgnoreCollision(x, y, ignore);
    }

    private static bool Overlapping(Collider2D[] a, Collider2D[] b)
    {
        foreach (Collider2D x in a)
            foreach (Collider2D y in b)
                if (x != null && y != null && !x.isTrigger && !y.isTrigger && x.bounds.Intersects(y.bounds)) return true;
        return false;
    }

    // ---------------------------------------------------------------- effects

    /// <summary>End of the phase: the pod vents steam, its light dies and it dims. Safe to call more than once.</summary>
    public IEnumerator VentAndPowerDown()
    {
        if (vented) yield break;
        vented = true;
        Stop();
        PlaySfx(ventSound, ventTime);

        Color startTint = podRenderer != null ? podRenderer.color : Color.white;
        float t = 0f, nextPuff = 0f;
        while (t < ventTime)
        {
            t += Time.deltaTime;
            float k = t / ventTime;
            if (t >= nextPuff && k < 0.75f)
            {
                nextPuff = t + UnityEngine.Random.Range(0.12f, 0.28f);
                EmitSteam(UnityEngine.Random.Range(4, 9));
            }
            // The light sputters out.
            lightFade = Mathf.Clamp01(1f - k) * (UnityEngine.Random.value < 0.25f * k + 0.05f ? 0.2f : 1f);
            if (podRenderer != null) podRenderer.color = Color.Lerp(startTint, ventedTint, Mathf.SmoothStep(0f, 1f, k));
            yield return null;
        }
        lightFade = 0f;
    }

    private void Update()
    {
        float build = State == PodState.Powered && poweredTime > 0f ? Mathf.Clamp01((Time.time - poweredAt) / poweredTime) : 0f;
        if (State == PodState.Powered) UpdateAssembly(build);
        if (hasBuildParam && animator != null) animator.SetFloat(buildHash, State == PodState.Powered ? build : 0f);

        if (podLight == null) return;
        float intensity = 0f;
        Color color = poweredColor;
        bool showHalo = false;

        if (State == PodState.Powered)
        {
            // A small warm flicker plus a flash on each jolt.
            intensity = poweredIntensity * (0.6f + 0.4f * Mathf.PerlinNoise(Time.time * 9f, 0.3f)) + joltLightBoost * joltFlash;
            joltFlash = Mathf.MoveTowards(joltFlash, 0f, Time.deltaTime * 8f);
        }
        else if (State == PodState.Open)
        {
            float k = Mathf.Clamp01((Time.time - openedAt) / openFlashTime);
            color = Color.Lerp(openFlashColor, openIdleColor, k);
            intensity = Mathf.Lerp(openFlashIntensity, openIdleIntensity * (0.85f + 0.15f * Mathf.Sin(Time.time * 3f)), k);
            showHalo = true;
        }

        if (pingFlash > 0f)
        {
            intensity = Mathf.Max(intensity, pingFlashIntensity * pingFlash);
            color = Color.Lerp(color, new Color(1f, 0.2f, 0.25f, 1f), pingFlash);   // red, like the beam
            pingFlash = Mathf.MoveTowards(pingFlash, 0f, Time.deltaTime * 4f);
        }

        // Only enabled while lit (a 2D light switched on at intensity 0 doesn't always pick up later changes).
        float final = intensity * lightFade;
        podLight.enabled = final > 0.001f;
        podLight.color = color;
        podLight.intensity = final;
        UpdateHalo(color, showHalo && openFlashIntensity > 0f ? final / openFlashIntensity * 1.5f : 0f);
    }

    // Jolts get closer together as the build completes: sparks from a random edge, a clank, a light flick.
    private void UpdateAssembly(float build)
    {
        if (Time.time < nextJolt) return;
        float gap = Mathf.Lerp(joltInterval.x, joltInterval.y, build * build);
        nextJolt = Time.time + gap * UnityEngine.Random.Range(0.6f, 1.4f);

        joltFlash = 1f;
        CameraShaker.Shake(joltShake * (0.5f + build));
        if (joltSounds != null && joltSounds.Length > 0) PlaySfx(SfxPlayer.Pick(joltSounds), nextJolt - Time.time);   // cut at the next jolt
        if (UnityEngine.Random.value < 0.25f) EmitSteam(2);

        if (sparksPerJolt <= 0 || podRenderer == null) return;
        if (sparks == null)
            sparks = ParticleFactory.Sparks(transform, sparkHot, sparkCool, SortingLayer.IDToName(podRenderer.sortingLayerID), podRenderer.sortingOrder + 6);
        Bounds b = podRenderer.bounds;
        // A point on the left / right edge or the top of the pod.
        float side = UnityEngine.Random.value;
        Vector2 p = side < 0.4f ? new Vector2(b.min.x + 0.1f, UnityEngine.Random.Range(b.min.y + 0.3f, b.max.y - 0.2f))
                  : side < 0.8f ? new Vector2(b.max.x - 0.1f, UnityEngine.Random.Range(b.min.y + 0.3f, b.max.y - 0.2f))
                  : new Vector2(UnityEngine.Random.Range(b.min.x + 0.3f, b.max.x - 0.3f), b.max.y - 0.15f);
        ParticleFactory.EmitAt(sparks, p, Mathf.RoundToInt(sparksPerJolt * (0.6f + build)));
    }

    private void UpdateHalo(Color color, float strength)
    {
        if (haloSize <= 0f || podRenderer == null) return;
        if (halo == null)
        {
            if (strength <= 0.001f) return;
            var go = new GameObject("PodHalo");
            go.transform.SetParent(transform, false);
            halo = go.AddComponent<SpriteRenderer>();
            halo.sprite = ProceduralSprites.SoftCircle;
            halo.sharedMaterial = Telegraph.UnlitMaterial;
            halo.sortingLayerID = podRenderer.sortingLayerID;
            halo.sortingOrder = podRenderer.sortingOrder - 1;
        }
        halo.transform.position = podRenderer.bounds.center;
        Vector3 ls = transform.lossyScale;
        halo.transform.localScale = new Vector3(haloSize / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), haloSize * 1.15f / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), 1f);
        color.a = haloAlpha * Mathf.Clamp01(strength);
        halo.color = color;
        halo.enabled = color.a > 0.001f;
    }

    private void EmitSteam(int count)
    {
        if (count <= 0) return;
        if (steam == null)
        {
            string layer = podRenderer != null ? SortingLayer.IDToName(podRenderer.sortingLayerID) : "Enemies";
            int order = podRenderer != null ? podRenderer.sortingOrder + 5 : 5;
            steam = ParticleFactory.Steam(transform, new Color(0.85f, 0.88f, 0.95f, 0.55f), layer, order);
        }
        Vector3 p = spawnPoint != null ? spawnPoint.position : transform.position;
        ParticleFactory.EmitAt(steam, p, count);
        if (podRenderer != null) ParticleFactory.EmitAt(steam, podRenderer.bounds.center + Vector3.up * podRenderer.bounds.extents.y * 0.6f, count / 2);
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

    // One-shot through Audio Output, faded out after maxDuration (0 = plays to the end).
    private AudioSource PlaySfx(AudioClip clip, float maxDuration = 0f)
    {
        return clip != null ? SfxPlayer.PlayFor(clip, transform.position, audioOutput, maxDuration, 0.05f) : null;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 p = spawnPoint != null ? spawnPoint.position : transform.position;
        Gizmos.color = Color.magenta;
        Gizmos.DrawWireSphere(p, 0.3f);
    }
}
