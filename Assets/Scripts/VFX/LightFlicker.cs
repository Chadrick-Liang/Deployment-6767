using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Random flicker for a Light2D (and optional glow sprites that dim with it).
/// WallLight preset: faint shimmer + occasional bursts of quick, sharp flickers.
/// Object preset: slow drift + occasional soft dips that fade in and out.
/// Every instance is randomly seeded and offset, so lights never flicker in sync.
/// Pick Custom to tune the values by hand.
/// </summary>
[DisallowMultipleComponent]
public class LightFlicker : MonoBehaviour
{
    public enum Preset { WallLight, Object, Custom }

    public Preset preset = Preset.Object;
    public Light2D targetLight;
    [Tooltip("Sprites whose alpha follows the light (e.g. the 'Glow' child).")]
    public SpriteRenderer[] glows;

    [Header("Steady wobble")]
    public float wobbleSpeed = 0.6f;
    [Range(0f, 1f)] public float wobbleAmount = 0.25f;

    [Header("Flicker bursts")]
    [Tooltip("Seconds between bursts (min, max).")]
    public Vector2 burstInterval = new Vector2(5f, 15f);
    [Tooltip("Flickers per burst (min, max).")]
    public Vector2Int flickersPerBurst = new Vector2Int(1, 2);
    [Tooltip("Length of each dip in seconds (min, max).")]
    public Vector2 flickerDuration = new Vector2(0.25f, 0.8f);
    [Tooltip("How dark a dip can get (fraction of normal brightness).")]
    [Range(0f, 1f)] public float flickerMinLevel = 0.3f;
    [Tooltip("How fast the light moves towards a dip / back. High = snappy, low = soft fade.")]
    public float fadeSpeed = 4f;

    [Header("Outages")]
    [Tooltip("Chance (0-1) after each burst that the light dies completely for a moment, then stutters back on.")]
    [Range(0f, 1f)] public float outageChance = 0f;
    [Tooltip("How long an outage lasts in seconds (min, max).")]
    public Vector2 outageDuration = new Vector2(0.8f, 2.5f);

    float baseIntensity;
    float[] baseGlowAlpha;
    float level = 1f, targetLevel = 1f, seed;
    bool captured;

    void Reset()
    {
        targetLight = GetComponentInChildren<Light2D>(true);
        ApplyPreset();
    }

    void OnValidate() => ApplyPreset();

    public void ApplyPreset()
    {
        switch (preset)
        {
            case Preset.WallLight:
                wobbleSpeed = 1.5f; wobbleAmount = 0.35f;
                burstInterval = new Vector2(2f, 6f);
                flickersPerBurst = new Vector2Int(1, 3);
                flickerDuration = new Vector2(0.12f, 0.6f);
                flickerMinLevel = 0f; fadeSpeed = 10f;
                outageChance = 0.2f; outageDuration = new Vector2(0.8f, 2.5f);
                break;
            case Preset.Object:
                wobbleSpeed = 0.6f; wobbleAmount = 0.25f;
                burstInterval = new Vector2(5f, 15f);
                flickersPerBurst = new Vector2Int(1, 2);
                flickerDuration = new Vector2(0.25f, 0.8f);
                flickerMinLevel = 0.3f; fadeSpeed = 4f;
                outageChance = 0f;
                break;
        }
    }

    void Awake()
    {
        if (targetLight == null) targetLight = GetComponentInChildren<Light2D>(true);
        ApplyPreset(); // presets always use the values in this script
        Capture();
    }

    void Capture()
    {
        if (captured) return;
        if (targetLight != null) baseIntensity = targetLight.intensity;
        if (glows == null) glows = new SpriteRenderer[0];
        baseGlowAlpha = new float[glows.Length];
        for (int i = 0; i < glows.Length; i++)
            if (glows[i] != null) baseGlowAlpha[i] = glows[i].color.a;
        captured = true;
    }

    void OnEnable()
    {
        Capture();
        seed = Random.value * 1000f;
        level = targetLevel = 1f;
        StartCoroutine(Bursts());
    }

    void OnDisable()
    {
        StopAllCoroutines();
        Apply(1f);
    }

    IEnumerator Bursts()
    {
        // random start so identical prefabs don't sync up
        yield return new WaitForSeconds(Random.Range(0f, burstInterval.y));
        while (true)
        {
            int n = Random.Range(flickersPerBurst.x, flickersPerBurst.y + 1);
            for (int i = 0; i < n; i++)
            {
                float d = Random.Range(flickerDuration.x, flickerDuration.y);
                targetLevel = Random.Range(flickerMinLevel, Mathf.Lerp(flickerMinLevel, 1f, 0.5f));
                yield return new WaitForSeconds(d);
                targetLevel = 1f;
                yield return new WaitForSeconds(Random.Range(flickerDuration.x, d));
            }
            if (outageChance > 0f && Random.value < outageChance)
            {
                // light dies, then sputters back to life
                targetLevel = 0f;
                yield return new WaitForSeconds(Random.Range(outageDuration.x, outageDuration.y));
                int sputters = Random.Range(1, 4);
                for (int i = 0; i < sputters; i++)
                {
                    targetLevel = Random.Range(0.4f, 0.9f);
                    yield return new WaitForSeconds(Random.Range(0.08f, 0.25f));
                    targetLevel = 0f;
                    yield return new WaitForSeconds(Random.Range(0.1f, 0.4f));
                }
                targetLevel = 1f;
            }
            yield return new WaitForSeconds(Random.Range(burstInterval.x, burstInterval.y));
        }
    }

    void Update()
    {
        level = Mathf.MoveTowards(level, targetLevel, fadeSpeed * Time.deltaTime);
        float wobble = 1f - wobbleAmount * Mathf.PerlinNoise(seed, Time.time * wobbleSpeed);
        Apply(level * wobble);
    }

    void Apply(float k)
    {
        if (!captured) return;
        if (targetLight != null) targetLight.intensity = baseIntensity * k;
        for (int i = 0; i < glows.Length; i++)
        {
            if (glows[i] == null) continue;
            var c = glows[i].color; c.a = baseGlowAlpha[i] * k; glows[i].color = c;
        }
    }
}
