using System.Collections;
using UnityEngine;

/// <summary>
/// Wall Pin skill (stun only). An enemy touching a wall behind it (along the nail's direction) gets
/// pinned; Bullet.OnTriggerEnter2D decides this (and Knockback otherwise). This component plays the pin: the enemy is stunned and greyed out in place,
/// the nail's impact ring appears on the wall behind it (the grey tint and birds come from the shared
/// StunEffectSettings), and the
/// nail stays stuck on the enemy's body with its glow pulsing for the stun, then fades out.
/// </summary>
[RequireComponent(typeof(Bullet))]
public class NailWallPin : MonoBehaviour
{
    [Header("Trigger")]
    [Tooltip("The enemy counts as touching the wall behind it when the gap is this small or less (world units).")]
    [SerializeField, Min(0f)] private float touchDistance = 0.1f;

    public float TouchDistance => touchDistance;

    [Header("Stun Look")]
    [Tooltip("Shared stunned look (grey tint + birds), also used by the Electric Wrench.")]
    [SerializeField] private StunEffectSettings stunLook;

    [Header("Nail While Pinned")]
    [Tooltip("Draw the pinned nail (and its glow) on top of the enemy instead of behind it.")]
    [SerializeField] private bool drawOnTopOfEnemy = true;
    [Tooltip("Sorting order above the enemy's sprite for the nail (its glow goes one below).")]
    [SerializeField] private int sortingOrderAboveEnemy = 6;
    [Tooltip("How far the nail sinks into the enemy from where it hit (world units, along its direction).")]
    [SerializeField, Min(0f)] private float embedDepth = 0.15f;
    [Tooltip("Seconds between glow pulses while the enemy is pinned.")]
    [SerializeField, Min(0.05f)] private float pulseEvery = 0.4f;
    [Tooltip("Glow size at the peak of each pulse.")]
    [SerializeField, Min(1f)] private float pulseScale = 2.6f;
    [SerializeField, Min(0.05f)] private float pulseDuration = 0.35f;
    [Tooltip("Seconds the nail takes to fade out once the stun is over.")]
    [SerializeField, Min(0.01f)] private float fadeTime = 0.3f;

    [Header("Audio")]
    [Tooltip("Wall Pin: plays on each glow pulse while the enemy is pinned.")]
    [SerializeField] private AudioClip pulseSound;
    [SerializeField, Range(0f, 0.5f)] private float pulsePitchVariation = 0.05f;
    [Tooltip("Mixer group for the pulse sound (Weapon).")]
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

    private Bullet bullet;
    private NailGlow glow;
    private SpriteRenderer nailRenderer;

    private void Awake()
    {
        bullet = GetComponent<Bullet>();
        glow = GetComponent<NailGlow>();
        nailRenderer = GetComponent<SpriteRenderer>();
    }

    /// <summary>Pins 'mob' (already found to have a wall behind it: wallHit). The nail stops here.</summary>
    public void Pin(MobBase mob, Vector2 direction, RaycastHit2D wallHit, float stunDuration)
    {
        if (bullet.IsPinned || mob == null || stunDuration <= 0f)
            return;

        bullet.BeginPin();
        StartCoroutine(PinRoutine(mob, direction.normalized, wallHit, stunDuration));
    }

    private IEnumerator PinRoutine(MobBase mob, Vector2 dir, RaycastHit2D wallHit, float stunDuration)
    {
        if (stunLook != null) stunLook.Apply(mob, stunDuration);
        else mob.Stun(stunDuration);

        if (drawOnTopOfEnemy)
            DrawOnTopOf(mob);

        // The nail stays stuck in the enemy where it hit (a little way in), moving with it.
        Vector2 offset = (Vector2)transform.position + dir * embedDepth - (Vector2)mob.transform.position;
        transform.position = (Vector2)mob.transform.position + offset;

        // Impact ring on the wall behind the enemy (the wall that pinned it).
        bullet.SpawnImpactAt(wallHit.point, wallHit.normal);

        float t = 0f;
        float nextPulse = 0f;
        while (t < stunDuration && mob != null && !mob.IsDead)
        {
            if (t >= nextPulse && glow != null)
            {
                glow.Pulse(pulseScale, pulseDuration);
                SfxPlayer.Play(pulseSound, transform.position, audioOutput, pulsePitchVariation);
                nextPulse += pulseEvery;
            }

            transform.position = (Vector2)mob.transform.position + offset;
            t += Time.deltaTime;
            yield return null;
        }

        // Fade the nail out, then remove it.
        Color glowColor = glow != null ? glow.CurrentColor : Color.white;
        Color nailColor = nailRenderer != null ? nailRenderer.color : Color.white;
        float f = 0f;
        while (f < fadeTime)
        {
            f += Time.deltaTime;
            float k = Mathf.Clamp01(f / fadeTime);
            if (glow != null)
                glow.SetLayer("pinFade", new Color(glowColor.r, glowColor.g, glowColor.b, 0f), k, 1000, GlowBlend.Override);
            if (nailRenderer != null)
                nailRenderer.color = new Color(nailColor.r, nailColor.g, nailColor.b, nailColor.a * (1f - k));
            yield return null;
        }

        Destroy(gameObject);
    }

    // Moves the nail and its glow onto the enemy's sorting layer, just above it.
    private void DrawOnTopOf(MobBase mob)
    {
        SpriteRenderer mobRenderer = mob.GetComponentInChildren<SpriteRenderer>();
        if (mobRenderer == null) return;

        int layer = mobRenderer.sortingLayerID;
        int order = mobRenderer.sortingOrder + sortingOrderAboveEnemy;

        Transform roundGlow = transform.Find("Glow");
        if (roundGlow != null && roundGlow.TryGetComponent(out SpriteRenderer glowRenderer))
        {
            glowRenderer.sortingLayerID = layer;
            glowRenderer.sortingOrder = order - 1;
        }

        if (nailRenderer != null)
        {
            nailRenderer.sortingLayerID = layer;
            nailRenderer.sortingOrder = order;
        }
    }
}
