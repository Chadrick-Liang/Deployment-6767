using System.Collections;
using UnityEngine;

/// <summary>
/// The phase 3 boss. Retracts when the fight starts and can't be hurt until phase 3, when he drops down and attacks.
/// Retracting and descending are Animator animations (triggers "Retract" and "Descend").
/// He doesn't move; his attacks are DirectorMissileAttack and DirectorLaserAttack on this object.
/// When defeated he plays the Die animation, then rises off the top of the screen and is removed.
/// Phase 3 eye: from the moment he starts descending his eye glows steadily (it's one of the few things lit in the
/// dark room). FlashEye() makes it flash red (e.g. before the missiles); it fades out when he dies.
/// </summary>
public class DirectorBoss : BossController
{
    [Header("Director")]
    [SerializeField] private string retractTrigger = "Retract";
    [SerializeField] private string descendTrigger = "Descend";
    [Tooltip("Length of the Descend animation. He can't be hurt and doesn't attack until it ends.")]
    [SerializeField, Min(0f)] private float descendTime = 2f;
    [Tooltip("Length of the Retract animation (its sound is cut after it). 0 = the length of the 'Retract' clip.")]
    [SerializeField, Min(0f)] private float retractTime = 0f;
    [SerializeField] private AudioClip retractSound;
    [SerializeField] private AudioClip descendSound;

    [Header("Eye (phase 3)")]
    [Tooltip("Steady eye glow during phase 3 (0..1).")]
    [SerializeField, Range(0f, 1f)] private float eyeIdleLevel = 0.6f;
    [Tooltip("Slow breathing of the eye glow (0 = steady).")]
    [SerializeField, Range(0f, 0.5f)] private float eyeBreath = 0.12f;
    [SerializeField, Min(0.05f)] private float eyeBreathSpeed = 0.6f;
    [SerializeField] private Color eyeFlashRingColor = new Color(1f, 0.15f, 0.2f, 0.85f);
    [SerializeField] private AudioClip eyeFlashSound;

    [Header("Defeat")]
    [Tooltip("Name of the death state in the Animator; he starts rising once it finishes (however long the clip is).")]
    [SerializeField] private string dieState = "Dying";
    [Tooltip("Top speed while rising off the screen after death.")]
    [SerializeField, Min(0.1f)] private float riseSpeed = 8f;
    [Tooltip("Seconds to reach top speed.")]
    [SerializeField, Min(0f)] private float riseAccelTime = 0.5f;
    [SerializeField] private AudioClip riseSound;

    public bool Descended { get; private set; }

    private bool descending;

    private DirectorPodPing eye;
    private bool eyeOn;
    private float eyeOverride = -1f;   // >= 0: a flash / fade is driving the eye
    private Vector2 eyeOffset;

    /// <summary>
    /// Flashes the eye red 'flashes' times over 'duration' seconds (a ring pulses out on each flash).
    /// Yield on it to wait for the flashes to finish.
    /// </summary>
    public IEnumerator FlashEye(int flashes, float duration)
    {
        if (eye == null || IsDead) yield break;
        eyeOn = true;
        flashes = Mathf.Max(1, flashes);
        float each = duration / flashes;
        PlaySfxFor(eyeFlashSound, duration);
        for (int i = 0; i < flashes; i++)
        {
            DirectorFx.Ring(EyePos, eyeFlashRingColor, 0.5f, 2.4f, Mathf.Min(0.35f, each * 1.2f));
            for (float t = 0f; t < each; t += Time.deltaTime)
            {
                float k = t / each;
                eyeOverride = k < 0.3f ? 1f : Mathf.Lerp(1f, eyeIdleLevel * 0.5f, (k - 0.3f) / 0.7f);
                yield return null;
            }
        }
        eyeOverride = -1f;
    }

    private Vector2 EyePos
    {
        get
        {
            Transform e = transform.Find("LaserEye");
            return (e != null ? (Vector2)e.position : (Vector2)transform.position) + eyeOffset;
        }
    }

    private void LateUpdate()
    {
        if (!eyeOn || eye == null) return;
        float level = eyeOverride >= 0f
            ? eyeOverride
            : eyeIdleLevel * (1f - eyeBreath * (0.5f + 0.5f * Mathf.Sin(Time.time * eyeBreathSpeed * Mathf.PI * 2f)));
        eye.SetEyeLevel(level, eyeOffset);
    }

    protected override void OnDeath()
    {
        base.OnDeath();
        StartCoroutine(EyeOut(0.8f));
    }

    private IEnumerator EyeOut(float time)
    {
        float from = eyeOverride >= 0f ? eyeOverride : eyeIdleLevel;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            eyeOverride = Mathf.Lerp(from, 0f, t / time);
            yield return null;
        }
        eyeOverride = 0f;
        if (eye != null) eye.SetEyeLevel(0f, eyeOffset);
        eyeOn = false;
    }

    protected override void Start()
    {
        base.Start();
        eye = GetComponent<DirectorPodPing>();
        Hide();
    }

    /// <summary>Plays the retract animation. Called by FinalBossEncounter when the fight starts.</summary>
    public void Retract()
    {
        Hide();
        PlayAnim(retractTrigger);
        PlaySfxFor(retractSound, retractTime > 0f ? retractTime : ClipLength("Retract", 0.5f));
    }

    private void Hide()
    {
        Invulnerable = true;
        SetBodyColliders(false);
    }

    // Phase 3 turns the AI on: drop down first, then start the normal boss loop.
    protected override void HandleAI()
    {
        if (Descended) { base.HandleAI(); return; }
        if (descending) return;
        descending = true;
        StartCoroutine(Descend());
    }

    private IEnumerator Descend()
    {
        PlayAnim(descendTrigger);
        PlaySfxFor(descendSound, descendTime);

        // The eye stays lit from the phase transition on, sliding from its retracted spot down with him.
        eyeOn = true;
        Vector2 from = eye != null ? eye.RetractedEyeOffset : Vector2.zero;
        for (float t = 0f; t < descendTime; t += Time.deltaTime)
        {
            eyeOffset = Vector2.Lerp(from, Vector2.zero, Mathf.SmoothStep(0f, 1f, t / descendTime));
            yield return null;
        }
        eyeOffset = Vector2.zero;

        Invulnerable = false;
        SetBodyColliders(true);
        Descended = true;
    }

    // Stays where he is between attacks.
    protected override void WalkTowardPlayer(float minDistance = -1f) => Stop();

    // Defeated: play the Die animation, then rise until he's above the top of the screen, then remove him.
    protected override void RemoveAfterDeath() => StartCoroutine(RiseAway());

    private IEnumerator RiseAway()
    {
        yield return WaitForDieAnimation();

        Body.simulated = false;   // moved by hand from here
        AudioSource riseSrc = PlaySfxFor(riseSound, 0f);   // cut once he is off the screen
        Camera cam = Camera.main;
        float t = 0f;
        while (cam != null && spriteRenderer.bounds.min.y < cam.transform.position.y + cam.orthographicSize)
        {
            t += Time.deltaTime;
            float speed = riseSpeed * (riseAccelTime > 0f ? Mathf.Clamp01(t / riseAccelTime) : 1f);
            transform.position += Vector3.up * speed * Time.deltaTime;
            yield return null;
        }
        SfxPlayer.Cut(riseSrc, 0.3f);
        Destroy(gameObject);
    }

    // Length of an Animator clip by name (fallback if there is none).
    private float ClipLength(string clipName, float fallback)
    {
        Animator anim = GetComponentInChildren<Animator>();
        if (anim != null && anim.runtimeAnimatorController != null)
            foreach (AnimationClip c in anim.runtimeAnimatorController.animationClips)
                if (c != null && c.name == clipName) return c.length;
        return fallback;
    }

    // Waits for the Animator to enter the death state, then for it to play to the end.
    private IEnumerator WaitForDieAnimation()
    {
        Animator anim = GetComponentInChildren<Animator>();
        if (anim == null) yield break;

        float timeout = 0.5f;
        while (!anim.GetCurrentAnimatorStateInfo(0).IsName(dieState) && timeout > 0f)
        {
            timeout -= Time.deltaTime;
            yield return null;
        }
        while (anim.GetCurrentAnimatorStateInfo(0).IsName(dieState) && anim.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f)
            yield return null;
    }
}
