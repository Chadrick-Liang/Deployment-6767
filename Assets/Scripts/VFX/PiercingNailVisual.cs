using UnityEngine;

/// <summary>
/// Piercing Shot look: a thin trail behind nails that have piercing. It follows the nail's glow
/// colour (so it stacks with other skills) and fades out after the nail is gone.
/// </summary>
[RequireComponent(typeof(Bullet))]
public class PiercingNailVisual : MonoBehaviour
{
    [Tooltip("Unlit material so the trail stays readable in dark rooms.")]
    [SerializeField] private Material material;
    [Tooltip("Trail length in seconds of travel for Piercing level 1, 2, 3 (the last value repeats). " +
             "At nail speed 15, 0.2s is about 3 units.")]
    [SerializeField, Min(0.01f)] private float[] trailTimePerLevel = { 0.2f, 0.26f, 0.32f };
    [Tooltip("Trail width at the nail (world units). It tapers to 0 at the end.")]
    [SerializeField, Min(0.001f)] private float trailWidth = 0.05f;
    [SerializeField, Range(0f, 1f)] private float trailOpacity = 0.85f;
    [Tooltip("Sorting order relative to the nail sprite (negative = behind it).")]
    [SerializeField] private int trailSortingOrderOffset = -2;

    [Header("Trail Glow")]
    [Tooltip("Soft glow around the trail. It starts exactly as tall as the nail's round glow, with the " +
             "same softness and opacity, so the two flow into each other.")]
    [SerializeField] private bool showGlow = true;
    [Tooltip("Glow trail start height as a multiple of the nail's round glow (1 = same height).")]
    [SerializeField, Min(0f)] private float glowHeightScale = 1f;

    private Bullet bullet;
    private NailGlow glow;
    private SpriteRenderer nailRenderer;
    private TrailRenderer trail;
    private TrailRenderer glowTrail;
    private SpriteRenderer nailGlowRenderer;
    private float glowFadeIn; // fraction of the trail covered by the round glow's back half

    private static Material glowMaterial;   // shared: unlit + the round glow's cross-section

    private void Awake()
    {
        bullet = GetComponent<Bullet>();
        glow = GetComponent<NailGlow>();
        nailRenderer = GetComponent<SpriteRenderer>();
    }

    // Start, not Awake: MaxPiercing is only set once RangedWeaponData launches the bullet.
    private void Start()
    {
        if (bullet.MaxPiercing <= 0)
            return;

        CreateTrail();

        if (glow != null)
            glow.Changed += ApplyColor;
        ApplyColor(glow != null ? glow.CurrentColor : Color.white);
    }

    private void LateUpdate()
    {
        if (trail != null)
            trail.transform.position = transform.position;
    }

    private void OnDestroy()
    {
        if (glow != null)
            glow.Changed -= ApplyColor;

        // Let the trail fade out on its own instead of vanishing with the nail.
        if (trail != null)
        {
            trail.emitting = false;
            if (glowTrail != null) glowTrail.emitting = false;
            Destroy(trail.gameObject, trail.time);
        }
    }

    private void ApplyColor(Color c)
    {
        if (trail == null) return;

        c.a = 1f;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.25f), 0f), new GradientColorKey(c, 1f) },
            new[] { new GradientAlphaKey(trailOpacity, 0f), new GradientAlphaKey(0f, 1f) });
        trail.colorGradient = g;

        if (glowTrail != null)
        {
            // Matches the round glow. Fades in over the round glow's back half so the overlap
            // doesn't look doubled, then fades out to the tail.
            float a = glow != null ? glow.CurrentColor.a : 1f;
            Gradient gg = new Gradient();
            gg.SetKeys(
                new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(a, glowFadeIn), new GradientAlphaKey(0f, 1f) });
            glowTrail.colorGradient = gg;
        }
    }

    private void CreateTrail()
    {
        // Not a child of the nail, so the trail can outlive it and fade out.
        GameObject go = new GameObject("Piercing Trail");
        go.layer = gameObject.layer;
        go.transform.position = transform.position;

        int level = Mathf.Clamp(bullet.MaxPiercing, 1, Mathf.Max(1, trailTimePerLevel.Length));
        float time = trailTimePerLevel != null && trailTimePerLevel.Length > 0
            ? trailTimePerLevel[level - 1]
            : 0.2f;

        trail = AddTrail(go, time, trailWidth, material, trailSortingOrderOffset);

        Transform roundGlow = transform.Find("Glow");
        nailGlowRenderer = roundGlow != null ? roundGlow.GetComponent<SpriteRenderer>() : null;

        if (showGlow && glowHeightScale > 0f && nailGlowRenderer != null && nailGlowRenderer.sprite != null)
        {
            Sprite gs = nailGlowRenderer.sprite;
            float height = gs.bounds.size.y * nailGlowRenderer.transform.lossyScale.y * glowHeightScale;

            // Trail length in world units, used to size the fade-in over the round glow.
            Rigidbody2D body = GetComponent<Rigidbody2D>();
            float speed = body != null ? body.linearVelocity.magnitude : 0f;
            float length = Mathf.Max(0.001f, speed * time);
            glowFadeIn = Mathf.Clamp(height * 0.5f / length, 0.001f, 0.5f);

            // Wider soft trail behind the core line.
            GameObject glowGo = new GameObject("Glow");
            glowGo.layer = gameObject.layer;
            glowGo.transform.SetParent(go.transform, false);
            glowTrail = AddTrail(glowGo, time, height,
                GetGlowMaterial(nailGlowRenderer), trailSortingOrderOffset - 1);
        }
    }

    private TrailRenderer AddTrail(GameObject go, float time, float width, Material mat, int orderOffset)
    {
        TrailRenderer t = go.AddComponent<TrailRenderer>();
        t.time = time;
        t.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
        t.widthMultiplier = width;
        t.minVertexDistance = 0.04f;
        t.numCapVertices = 0;
        t.numCornerVertices = 1;
        t.textureMode = LineTextureMode.Stretch;
        t.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        t.receiveShadows = false;
        if (mat != null) t.sharedMaterial = mat;
        if (nailRenderer != null)
        {
            t.sortingLayerID = nailRenderer.sortingLayerID;
            t.sortingOrder = nailRenderer.sortingOrder + orderOffset;
        }
        t.Clear();
        return t;
    }

    // The round glow's material, textured with a 1-pixel column through its sprite's centre,
    // so the trail's cross-section matches the round glow.
    private static Material GetGlowMaterial(SpriteRenderer roundGlow)
    {
        if (glowMaterial != null) return glowMaterial;

        Sprite sprite = roundGlow.sprite;
        Rect r = sprite.textureRect;
        int h = Mathf.Max(2, Mathf.RoundToInt(r.height));
        int cx = Mathf.RoundToInt(r.x + r.width * 0.5f);
        Color[] column = ReadColumn(sprite.texture, cx, Mathf.RoundToInt(r.y), h);

        Texture2D tex = new Texture2D(1, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "TrailGlowProfile"
        };
        tex.SetPixels(column);
        tex.Apply();

        glowMaterial = new Material(roundGlow.sharedMaterial) { name = "PiercingTrailGlow", mainTexture = tex };
        return glowMaterial;
    }

    // Works even if the texture isn't readable (copies it through the GPU).
    private static Color[] ReadColumn(Texture2D source, int x, int y, int height)
    {
        if (source.isReadable)
            return source.GetPixels(x, y, 1, height);

        RenderTexture rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Linear);
        Graphics.Blit(source, rt);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = rt;
        Texture2D copy = new Texture2D(1, height, TextureFormat.RGBA32, false, true);
        copy.ReadPixels(new Rect(x, y, 1, height), 0, 0);
        copy.Apply();
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);

        Color[] result = copy.GetPixels();
        if (Application.isPlaying) Destroy(copy); else DestroyImmediate(copy);
        return result;
    }
}
