using UnityEngine;

/// <summary>
/// A four-point star "glint" with a soft halo on the tip of the held weapon. Used to tell the
/// player something is ready, e.g. the next wrench swing will be the Full Spin.
/// Put this on the weapon sprite object; the glint is created as a child, so it follows the aim.
/// </summary>
[DisallowMultipleComponent]
public class WeaponGlint : MonoBehaviour
{
    [Header("Placement")]
    [Tooltip("Weapon sprite whose tip the glint sits on. Defaults to the SpriteRenderer on this object.")]
    [SerializeField] private SpriteRenderer weaponRenderer;
    [Tooltip("Where along the sprite the glint sits, from its left (0) to right (1) edge.")]
    [SerializeField, Range(0f, 1f)] private float alongSprite = 0.85f;
    [Tooltip("Extra local offset from that point.")]
    [SerializeField] private Vector2 extraOffset = Vector2.zero;

    [Header("Look")]
    [Tooltip("Use an unlit sprite material so the glint stays bright in dark rooms.")]
    [SerializeField] private Material material;
    [SerializeField] private Color color = new Color(1f, 0.88f, 0.12f, 1f);
    [Tooltip("Star size at the peak of a twinkle.")]
    [SerializeField, Min(0.01f)] private float size = 1.3f;
    [Tooltip("Soft glow behind the star, as a multiple of the star size. 0 = no halo.")]
    [SerializeField, Min(0f)] private float haloSize = 1.1f;
    [SerializeField, Range(0f, 1f)] private float haloOpacity = 0.55f;
    [Tooltip("Seconds per twinkle.")]
    [SerializeField, Min(0.05f)] private float duration = 0.45f;
    [Tooltip("When playing for a while, seconds between twinkles (start to start).")]
    [SerializeField, Min(0.1f)] private float repeatEvery = 0.6f;
    [Tooltip("Degrees the star turns per twinkle.")]
    [SerializeField] private float spin = 90f;
    [SerializeField] private int sortingOrderOffset = 3;

    private SpriteRenderer star;
    private SpriteRenderer halo;
    private float age;
    private float playUntil;
    private bool playing;

    private static Sprite starSprite;
    private static Sprite haloSprite;

    /// <summary>One twinkle.</summary>
    public void Play() => Play(0f);

    /// <summary>Twinkle repeatedly for 'seconds' (at least once). Stop() ends it early.</summary>
    public void Play(float seconds)
    {
        Ensure();
        if (star == null) return;

        Vector3 tip = TipPosition();
        star.transform.localPosition = tip;
        halo.transform.localPosition = tip;
        age = 0f;
        playUntil = Mathf.Max(duration, seconds);
        playing = true;
        star.enabled = true;
        halo.enabled = haloSize > 0f;
        Apply(0f);
    }

    public void Stop()
    {
        playing = false;
        if (star != null) star.enabled = false;
        if (halo != null) halo.enabled = false;
    }

    private void Awake()
    {
        if (weaponRenderer == null) weaponRenderer = GetComponent<SpriteRenderer>();
    }

    private void OnDisable() => Stop();

    private void Update()
    {
        if (!playing) return;

        // Don't float in mid-air if the weapon gets hidden (e.g. thrown, or the Full Spin clip).
        if (weaponRenderer != null && !weaponRenderer.enabled)
        {
            Stop();
            return;
        }

        age += Time.deltaTime;

        float cycle = Mathf.Max(duration, repeatEvery);
        float inCycle = age % cycle;
        bool lastCycleDone = age >= playUntil && inCycle >= duration;
        bool pastEnd = age >= playUntil + cycle;
        if (lastCycleDone || pastEnd)
        {
            Stop();
            return;
        }

        // Between twinkles nothing shows.
        Apply(inCycle < duration ? inCycle / duration : 1f);
    }

    private void Apply(float t)
    {
        // Pops open fast, holds briefly, then shrinks away.
        float s = t < 0.25f
            ? Mathf.SmoothStep(0f, 1f, t / 0.25f)
            : Mathf.SmoothStep(1f, 0f, (t - 0.25f) / 0.75f);

        star.transform.localScale = Vector3.one * (size * s);
        star.transform.localRotation = Quaternion.Euler(0f, 0f, spin * t);
        Color c = color;
        c.a *= Mathf.Clamp01(s * 1.5f);
        star.color = c;

        if (halo != null && halo.enabled)
        {
            halo.transform.localScale = Vector3.one * (size * haloSize * Mathf.Lerp(0.6f, 1f, s));
            Color h = color;
            h.a *= haloOpacity * s;
            halo.color = h;
        }
    }

    private Vector3 TipPosition()
    {
        Vector3 p = Vector3.zero;
        if (weaponRenderer != null && weaponRenderer.sprite != null)
        {
            Bounds b = weaponRenderer.sprite.bounds;
            p = new Vector3(Mathf.Lerp(b.min.x, b.max.x, alongSprite), b.center.y, 0f);
        }
        return p + (Vector3)extraOffset;
    }

    private void Ensure()
    {
        if (star != null) return;

        halo = CreateLayer("Glint Halo", GetHaloSprite(), 0);
        star = CreateLayer("Glint", GetStarSprite(), 1);
    }

    private SpriteRenderer CreateLayer(string name, Sprite sprite, int orderBump)
    {
        GameObject go = new GameObject(name);
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        SpriteRenderer r = go.AddComponent<SpriteRenderer>();
        r.sprite = sprite;
        if (material != null) r.sharedMaterial = material;
        if (weaponRenderer != null)
        {
            r.sortingLayerID = weaponRenderer.sortingLayerID;
            r.sortingOrder = weaponRenderer.sortingOrder + sortingOrderOffset + orderBump;
        }
        r.enabled = false;
        return r;
    }

    // Soft four-point star, generated once so no extra artwork is needed.
    private static Sprite GetStarSprite()
    {
        if (starSprite != null) return starSprite;

        starSprite = MakeSprite("GlintStar", (dx, dy, r) =>
        {
            // Two rays (horizontal + vertical) tapering to points, plus a bright core.
            float rayH = Mathf.Clamp01(1f - dy / (0.12f * (1f - dx) + 0.001f)) * (1f - dx);
            float rayV = Mathf.Clamp01(1f - dx / (0.12f * (1f - dy) + 0.001f)) * (1f - dy);
            float core = Mathf.Clamp01(1f - r / 0.3f);
            return Mathf.Clamp01(Mathf.Max(Mathf.Max(rayH, rayV), core * core) * 1.4f);
        });
        return starSprite;
    }

    // Round soft glow.
    private static Sprite GetHaloSprite()
    {
        if (haloSprite != null) return haloSprite;

        haloSprite = MakeSprite("GlintHalo", (dx, dy, r) =>
        {
            float a = Mathf.Clamp01(1f - r);
            return a * a;
        });
        return haloSprite;
    }

    private static Sprite MakeSprite(string name, System.Func<float, float, float, float> alpha)
    {
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = name
        };

        Color[] px = new Color[n * n];
        float h = (n - 1) * 0.5f;
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = Mathf.Abs(x - h) / h;
            float dy = Mathf.Abs(y - h) / h;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            px[y * n + x] = new Color(1f, 1f, 1f, alpha(dx, dy, r));
        }

        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
    }
}
