using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Boss 1's reactor core: a steady glow on the chest core for the whole fight.
/// At the meltdown phase the core overloads (white-hot flash, sparks and steam from every joint),
/// then keeps pulsing white-hot, venting steam and throwing sparks until the boss dies.
/// Offsets are measured from the boss' pivot with the boss facing right; they mirror when it faces left.
/// </summary>
public class ReactorCoreFx : MonoBehaviour, IPhaseAction
{
    [Header("Core glow")]
    [SerializeField] private Light2D coreLight;
    [SerializeField] private Vector2 coreOffset = new Vector2(0.13f, 0.08f);
    [SerializeField] private Color coreColor = new Color(1f, 0.35f, 0.12f, 1f);
    [SerializeField] private float coreIntensity = 1.4f;
    [Tooltip("Size of the sharp bright centre shown while the room is pitch black (only the core is visible).")]
    [SerializeField] private float coreSpriteSize = 0.32f;
    [Tooltip("Size of the soft halo around it.")]
    [SerializeField] private float coreHaloSize = 1.3f;

    [Header("Meltdown")]
    [Tooltip("Phase that triggers the overload (2 = the first phase change).")]
    [SerializeField] private int meltdownPhase = 2;
    [Tooltip("Length of the overload burst during the phase change.")]
    [SerializeField, Min(0.1f)] private float overloadTime = 1.2f;
    [SerializeField] private Color hotColor = new Color(1f, 0.95f, 0.85f, 1f);
    [SerializeField] private float hotIntensity = 3.5f;
    [Tooltip("White-hot pulses per second after the overload.")]
    [SerializeField] private float pulseRate = 1.6f;
    [Tooltip("Joints that vent steam and sparks (boss facing right).")]
    [SerializeField] private Vector2[] joints =
    {
        new Vector2(-0.95f, 0.7f), new Vector2(0.9f, 0.45f),     // shoulders
        new Vector2(-0.55f, -0.25f), new Vector2(0.55f, -0.25f), // hips
        new Vector2(-0.62f, -0.64f), new Vector2(0.64f, -0.64f), // knees
    };
    [SerializeField] private Vector2 steamInterval = new Vector2(0.15f, 0.45f);
    [SerializeField] private Vector2 sparkInterval = new Vector2(0.25f, 0.8f);
    [SerializeField] private Color steamColor = new Color(0.85f, 0.85f, 0.9f, 0.75f);
    [Tooltip("Pixel smoke sheet for the steam (e.g. FX_Smoke, 4x4 frames). Empty = soft generated puffs.")]
    [SerializeField] private Texture2D steamSheet;
    [SerializeField] private Color sparkHot = new Color(1f, 0.9f, 0.75f, 1f);
    [SerializeField] private Color sparkCool = new Color(1f, 0.3f, 0.1f, 1f);

    [Header("Audio")]
    [Tooltip("Core overloading at the phase change. Cut when the overload ends.")]
    [SerializeField] private AudioClip overloadSound;

    private BossController boss;
    private ParticleSystem steam, sparks;
    private float level = 1f;          // 0 = core off, 1 = full glow (used by the intro)
    private float spriteLevel;         // unlit glow sprite on the core (intro only)
    private SpriteRenderer coreSprite, coreHalo;

    /// <summary>True for the unlit core glow sprites (intros keep them visible while the boss body is hidden).</summary>
    public bool IsCoreRenderer(Renderer r) => r != null && (r == coreSprite || r == coreHalo);
    private bool meltdown;
    private float nextSteam, nextSpark;
    private Sprite[] steamFrames;

    // Pixel steam puff (sharp) if a sheet is set, otherwise the soft particle version.
    private void Steam(Vector2 at, int count)
    {
        if (steamFrames == null || steamFrames.Length == 0) { ParticleFactory.EmitAt(steam, at, count); return; }
        for (int i = 0; i < Mathf.Max(1, count / 3); i++)
            SpriteAnimFx.Spawn(steamFrames, at + Random.insideUnitCircle * 0.15f, Random.Range(0.18f, 0.28f), 20f, "Enemies", 6,
                               Telegraph.UnlitMaterial, steamColor, new Vector2(Random.Range(-0.3f, 0.3f), Random.Range(0.8f, 1.4f)), 1, 13);
    }

    private void Awake()
    {
        boss = GetComponent<BossController>();
        steam = ParticleFactory.Steam(transform, steamColor, "Enemies", 6);
        if (steamSheet != null) steamFrames = SpriteSheet.Grid(steamSheet, 4, 4, 70f, new Vector2(0.5f, 0.3f));
        sparks = ParticleFactory.Sparks(transform, sparkHot, sparkCool, "Enemies", 7);
        if (coreLight != null) coreLight.color = coreColor;

        coreHalo = MakeCoreSprite("CoreHalo", ProceduralSprites.SoftCircle, coreHaloSize, 20);
        coreSprite = MakeCoreSprite("CoreSprite", ProceduralSprites.Disc, coreSpriteSize, 21);
    }

    private SpriteRenderer MakeCoreSprite(string name, Sprite sprite, float size, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        float s = Mathf.Max(0.0001f, Mathf.Abs(transform.lossyScale.x));
        go.transform.localScale = Vector3.one * size / s;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        if (Telegraph.UnlitMaterial != null) sr.sharedMaterial = Telegraph.UnlitMaterial;
        sr.sortingLayerName = "Enemies";
        sr.sortingOrder = order;
        sr.color = new Color(1f, 1f, 1f, 0f);
        return sr;
    }

    /// <summary>Sets the unlit core glow sprite from 0 (hidden) to 1 (bright). Used by the intro in total darkness.</summary>
    public void SetCoreSpriteLevel(float k) => spriteLevel = Mathf.Clamp01(k);

    /// <summary>Sets the core glow from 0 (off) to 1 (normal). Used by the intro.</summary>
    public void SetCoreLevel(float k) => level = Mathf.Max(0f, k);

    private float Facing => boss != null && !boss.FacingRight ? -1f : 1f;

    private Vector2 Point(Vector2 offset) => (Vector2)transform.position + new Vector2(offset.x * Facing, offset.y);

    private void LateUpdate()
    {
        if (coreSprite != null)
        {
            coreSprite.transform.position = Point(coreOffset);
            Color sc = Color.Lerp(coreColor, Color.white, 0.75f);   // white-hot centre
            sc.a = spriteLevel;
            coreSprite.color = sc;
        }
        if (coreHalo != null)
        {
            coreHalo.transform.position = Point(coreOffset);
            Color hc = coreColor;
            hc.a = spriteLevel * 0.75f;
            coreHalo.color = hc;
        }
        if (coreLight == null) return;
        coreLight.transform.position = Point(coreOffset);

        if (boss != null && boss.IsDead) { coreLight.intensity = Mathf.MoveTowards(coreLight.intensity, 0f, Time.deltaTime * 2f); return; }
        if (!meltdown)
        {
            coreLight.color = coreColor;
            coreLight.intensity = coreIntensity * level;
            return;
        }

        // White-hot pulse.
        float p = 0.5f + 0.5f * Mathf.Sin(Time.time * pulseRate * Mathf.PI * 2f);
        coreLight.color = Color.Lerp(coreColor, hotColor, p);
        coreLight.intensity = Mathf.Lerp(coreIntensity * 1.3f, hotIntensity, p);

        if (Time.time >= nextSteam)
        {
            nextSteam = Time.time + Random.Range(steamInterval.x, steamInterval.y);
            Steam(Point(joints[Random.Range(0, joints.Length)]), Random.Range(3, 6));
        }
        if (Time.time >= nextSpark)
        {
            nextSpark = Time.time + Random.Range(sparkInterval.x, sparkInterval.y);
            ParticleFactory.EmitAt(sparks, Point(joints[Random.Range(0, joints.Length)]), Random.Range(6, 14));
        }
    }

    public IEnumerator Run(int newPhase)
    {
        if (newPhase != meltdownPhase) yield break;

        if (boss != null) boss.PlaySfxFor(overloadSound, overloadTime);
        foreach (Vector2 j in joints)
        {
            ParticleFactory.EmitAt(sparks, Point(j), 18);
            Steam(Point(j), 6);
        }

        for (float t = 0f; t < overloadTime; t += Time.deltaTime)
        {
            float k = t / overloadTime;
            if (coreLight != null)
            {
                coreLight.transform.position = Point(coreOffset);
                coreLight.color = Color.Lerp(coreColor, hotColor, Mathf.Clamp01(k * 3f));
                float flicker = Random.value < 0.25f ? 0.4f : 1f;
                coreLight.intensity = hotIntensity * 1.6f * flicker * (1f - 0.4f * k);
            }
            if (Random.value < 0.15f) ParticleFactory.EmitAt(sparks, Point(joints[Random.Range(0, joints.Length)]), 8);
            if (Random.value < 0.2f) Steam(Point(joints[Random.Range(0, joints.Length)]), 3);
            yield return null;
        }
        meltdown = true;
    }
}
