using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Neon outline glow for an animated sprite (e.g. the player), matching the glowing props.
/// Draws unlit, solid-colour copies of the source sprite offset in 8 directions just behind it,
/// so the glow follows every animation frame and flip. Optional gentle pulse.
///
/// Flame mode (special attacks): call <see cref="SetFlame"/>. The outline thickens, each copy
/// sways and licks upward on its own noise, and copies take colours from <see cref="flamePalette"/>
/// so different sides show different coloured patches. A second, fainter outer ring adds flame tips,
/// and the optional <see cref="flameLight"/> flickers warm to match.
/// Put it on the object that has the SpriteRenderer (or assign <see cref="source"/>).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
public class SpriteOutlineGlow : MonoBehaviour
{
    [Tooltip("Sprite to outline. Defaults to the SpriteRenderer on this object.")]
    public SpriteRenderer source;

    [Tooltip("Material using a solid-colour unlit shader (GUI/Text Shader). Assets/Materials/SpriteGlowOutline.mat")]
    public Material glowMaterial;

    [ColorUsage(true, false)]
    public Color color = new Color(0.25f, 0.95f, 1f, 0.85f);

    [Tooltip("Outline thickness in sprite pixels.")]
    [Range(0.5f, 4f)] public float thicknessPixels = 1f;

    [Tooltip("Draw the outline this many sorting orders behind the source sprite.")]
    public int sortingOrderOffset = -1;

    [Header("Pulse")]
    [Range(0f, 1f)] public float pulseAmount = 0.25f;
    public float pulseSpeed = 2f;

    [Header("Flame (special attack)")]
    [Tooltip("Material using Custom/SpriteFlameOutline. Colours sections of the outline from rising noise and ripples the edge. " +
             "Assets/Materials/SpriteFlameOutline.mat. Leave empty to fall back to per-copy colours.")]
    public Material flameMaterial;
    [Tooltip("Tick to preview flame mode in the editor / force it on.")]
    public bool previewFlame;
    [Tooltip("Seconds to fade flame mode in/out.")]
    public float flameFadeTime = 0.25f;
    [Tooltip("Outline thickness (sprite pixels) at full flame.")]
    [Range(0.5f, 6f)] public float flameThicknessPixels = 2.5f;
    [Tooltip("How far each copy wobbles around (sprite pixels).")]
    public float flameSwayPixels = 1.2f;
    [Tooltip("How far copies lick upward (sprite pixels).")]
    public float flameRisePixels = 1.5f;
    public float flameSwaySpeed = 3f;
    [Tooltip("How fast the colour patches shift.")]
    public float flameColorSpeed = 1.2f;
    public Color[] flamePalette =
    {
        new Color(0.25f, 0.95f, 1f, 1f),  // cyan
        new Color(1f, 0.35f, 0.8f, 1f),   // pink
        new Color(1f, 0.9f, 0.3f, 1f),    // yellow
        new Color(1f, 0.5f, 0.15f, 1f),   // orange
    };
    [Range(0f, 1f)] public float flameAlpha = 0.9f;

    [Header("Flame outer ring (tips)")]
    public bool outerRing = true;
    [Tooltip("Outer ring distance / sway / rise as a multiple of the inner ring.")]
    public float outerScale = 2f;
    [Range(0f, 1f)] public float outerAlpha = 0.45f;

    [Header("Flame light")]
    [Tooltip("Optional light that flickers warm during flame mode (e.g. PlayerLight).")]
    public Light2D flameLight;
    [Tooltip("Extra intensity added at full flame (multiplier on the light's base intensity).")]
    public float flameLightBoost = 0.5f;
    [Range(0f, 1f)] public float flameLightFlicker = 0.3f;

    static readonly Vector2[] Dirs =
    {
        new Vector2( 1, 0), new Vector2(-1, 0), new Vector2(0,  1), new Vector2(0, -1),
        new Vector2( 1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1),
    };

    SpriteRenderer[] copies;   // 0..7 inner ring, 8..15 outer ring
    Material flameMatInstance; // private copy so _Flame never touches the asset

    static readonly int FlameId = Shader.PropertyToID("_Flame");
    static readonly int[] PaletteIds =
    {
        Shader.PropertyToID("_Color0"), Shader.PropertyToID("_Color1"),
        Shader.PropertyToID("_Color2"), Shader.PropertyToID("_Color3"),
    };

    Material CopyMaterial()
    {
        if (flameMaterial == null) return glowMaterial;
        if (flameMatInstance == null || flameMatInstance.shader != flameMaterial.shader)
        {
            flameMatInstance = new Material(flameMaterial) { name = flameMaterial.name + " (Instance)", hideFlags = HideFlags.DontSave };
        }
        return flameMatInstance;
    }

    void OnDestroy()
    {
        if (flameMatInstance == null) return;
        if (Application.isPlaying) Destroy(flameMatInstance); else DestroyImmediate(flameMatInstance);
    }
    bool flameRequested;
    float flame;               // 0..1 current blend
    Color lightBaseColor;
    float lightBaseIntensity;
    bool lightCached;

    public bool IsFlameOn => flameRequested;

    /// <summary>Turn flame mode on/off. Safe to call every frame.</summary>
    public void SetFlame(bool on) => flameRequested = on;

    void Awake()
    {
        if (source == null) source = GetComponent<SpriteRenderer>();
    }

    void OnEnable()
    {
        if (source == null) source = GetComponent<SpriteRenderer>();
        if (source == null || glowMaterial == null) return;
        if (copies == null) Build();
        foreach (var c in copies) if (c) c.gameObject.SetActive(true);
        CacheLight();
    }

    void OnDisable()
    {
        RestoreLight();
        if (copies == null) return;
        foreach (var c in copies) if (c) c.gameObject.SetActive(false);
    }

    void CacheLight()
    {
        if (flameLight == null || lightCached) return;
        lightBaseColor = flameLight.color;
        lightBaseIntensity = flameLight.intensity;
        lightCached = true;
    }

    void RestoreLight()
    {
        if (flameLight == null || !lightCached) return;
        flameLight.color = lightBaseColor;
        flameLight.intensity = lightBaseIntensity;
    }

    void Build()
    {
        // Remove leftovers (e.g. after a script reload in the editor).
        var old = source.transform.Find("OutlineGlow");
        if (old != null)
        {
            if (Application.isPlaying) Destroy(old.gameObject); else DestroyImmediate(old.gameObject);
        }

        var root = new GameObject("OutlineGlow").transform;
        root.SetParent(source.transform, false);
        root.gameObject.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;

        copies = new SpriteRenderer[Dirs.Length * 2];
        for (int i = 0; i < copies.Length; i++)
        {
            var go = new GameObject(i < Dirs.Length ? "Outline" + i : "FlameTip" + (i - Dirs.Length));
            go.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = CopyMaterial();
            copies[i] = sr;
        }
    }

    Color SamplePalette(float t)
    {
        if (flamePalette == null || flamePalette.Length == 0) return color;
        if (flamePalette.Length == 1) return flamePalette[0];
        float f = Mathf.Clamp01(t) * (flamePalette.Length - 1);
        int a = Mathf.FloorToInt(f);
        int b = Mathf.Min(a + 1, flamePalette.Length - 1);
        return Color.Lerp(flamePalette[a], flamePalette[b], f - a);
    }

    void LateUpdate()
    {
        if (source == null || glowMaterial == null) return;
        if (copies == null || copies.Length != Dirs.Length * 2 || copies[0] == null) Build();

        float time = Application.isPlaying ? Time.time : Time.realtimeSinceStartup;
        float dt = Application.isPlaying ? Time.deltaTime : 1f / 60f;

        // Fade flame in/out.
        float target = (flameRequested || previewFlame) ? 1f : 0f;
        flame = flameFadeTime > 0f ? Mathf.MoveTowards(flame, target, dt / flameFadeTime) : target;

        var sprite = source.sprite;
        float ppu = sprite != null ? sprite.pixelsPerUnit : 32f;
        float px = 1f / ppu;
        float d = Mathf.Lerp(thicknessPixels, flameThicknessPixels, flame) * px;

        // Normal (non-flame) colour with gentle pulse.
        var baseCol = color;
        if (pulseAmount > 0f)
            baseCol.a *= 1f - pulseAmount * (0.5f + 0.5f * Mathf.Sin((Application.isPlaying ? Time.time : 0f) * pulseSpeed * Mathf.PI * 2f));

        // Shader-driven flame: one value + palette for all copies.
        Material mat = CopyMaterial();
        bool shaderFlame = flameMaterial != null;
        if (shaderFlame)
        {
            mat.SetFloat(FlameId, flame);
            if (flamePalette != null)
                for (int p = 0; p < PaletteIds.Length && flamePalette.Length > 0; p++)
                    mat.SetColor(PaletteIds[p], flamePalette[Mathf.Min(p, flamePalette.Length - 1)]);
        }

        bool visible = source.enabled && source.gameObject.activeInHierarchy && sprite != null;
        for (int i = 0; i < copies.Length; i++)
        {
            var sr = copies[i];
            bool outer = i >= Dirs.Length;
            int k = outer ? i - Dirs.Length : i;

            bool show = visible && (!outer || (outerRing && flame > 0.001f));
            sr.enabled = show;
            if (!show) continue;

            if (sr.sharedMaterial != mat) sr.sharedMaterial = mat;
            sr.sprite = sprite;
            sr.flipX = source.flipX;
            sr.flipY = source.flipY;
            sr.sortingLayerID = source.sortingLayerID;
            sr.sortingOrder = source.sortingOrder + sortingOrderOffset - (outer ? 1 : 0);

            float scale = outer ? outerScale : 1f;
            Vector2 offset = Dirs[k].normalized * d * scale;
            Color c = baseCol;

            if (flame > 0f)
            {
                // Per-copy seeds so every side moves and colours independently.
                float seed = k * 1.73f + (outer ? 11.3f : 0f);
                float st = time * flameSwaySpeed;
                float nx = Mathf.PerlinNoise(st + seed, 0.37f) - 0.5f;
                float ny = Mathf.PerlinNoise(0.71f, st + seed * 1.31f) - 0.5f;
                float rise = Mathf.PerlinNoise(st * 1.4f + seed * 2.1f, 3.3f); // 0..1, flickering upward lick

                offset += flame * scale * px *
                          (new Vector2(nx, ny) * 2f * flameSwayPixels + Vector2.up * rise * flameRisePixels);

                // Colour: the shader colours sections itself; otherwise one palette colour per copy.
                Color fc = baseCol;
                if (!shaderFlame)
                {
                    float ct = Mathf.PerlinNoise(time * flameColorSpeed + seed, 7.9f);
                    fc = SamplePalette(Mathf.InverseLerp(0.2f, 0.8f, ct));
                }
                float flicker = 0.75f + 0.25f * Mathf.PerlinNoise(time * 8f + seed, 1.9f);
                fc.a = (outer ? outerAlpha : flameAlpha) * flicker;

                c = outer ? new Color(fc.r, fc.g, fc.b, fc.a * flame) : Color.Lerp(baseCol, fc, flame);
            }

            sr.color = c;
            sr.transform.localPosition = (Vector3)offset;
        }

        // Light flicker (play mode only so the saved prefab value is never changed).
        if (flameLight != null && Application.isPlaying)
        {
            CacheLight();
            if (flame > 0f)
            {
                float n = Mathf.PerlinNoise(time * 6f, 4.2f);
                Color warm = SamplePalette(Mathf.PerlinNoise(time * flameColorSpeed, 9.1f));
                flameLight.color = Color.Lerp(lightBaseColor, warm, flame * 0.7f);
                flameLight.intensity = lightBaseIntensity *
                    (1f + flame * (flameLightBoost + flameLightFlicker * (n - 0.5f) * 2f));
            }
            else
            {
                RestoreLight();
            }
        }
    }
}
