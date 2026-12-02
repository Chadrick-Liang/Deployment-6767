using System.Collections;
using UnityEngine;

/// <summary>
/// Circle attack indicators, generated in code (no sprite needed). Two kinds:
///   Spawn()        - filled disc: faint outer disc = full area, inner disc grows to fill it.
///   SpawnOutline() - thin ring only (used to show the swing range while a slash is happening).
/// Neither has a collider, so bullets and the player ignore them.
/// </summary>
public class Telegraph : MonoBehaviour
{
    // Dedicated sorting layer so telegraphs render above room floors/props.
    // Create this layer in Project Settings > Tags and Layers (added automatically by tooling).
    private const string SortingLayerName = "Telegraph";

    // Relative draw order WITHIN the Telegraph layer (higher = on top).
    private const int SortingOrderOuter = 0;
    private const int SortingOrderInner = 1;
    private const int SortingOrderOutline = 2;

    // Ring thickness as a fraction of the radius.
    private const float RingThickness = 0.06f;

    private static Sprite circleSprite;
    private static Sprite ringSprite;

    private SpriteRenderer outer;   // faint disc (or the ring, for outlines)
    private SpriteRenderer inner;   // growing disc (null for outlines)
    private SpriteRenderer edge;    // crisp outline of the full area (filled telegraphs)

    /// <summary>Colour of the thin outline drawn around filled telegraphs.</summary>
    public static Color OutlineColor = new Color(1f, 1f, 1f, 0.85f);
    private Color baseColor;
    private Transform follow;
    private bool hasFollow;
    private bool outlineOnly;

    // ------------------------------------------------------------ spawning

    /// <summary>Filled telegraph. Pass 'follow' to stick to a transform; showOuter=false hides the faint full-size disc.</summary>
    public static Telegraph Spawn(Vector2 position, float radius, Color color, Transform follow = null, bool showOuter = true, bool showOutline = true)
    {
        Telegraph t = Create("Telegraph", position, radius);
        t.Init(color, follow, showOuter, showOutline);
        return t;
    }

    /// <summary>Thin ring showing an attack's range.</summary>
    public static Telegraph SpawnOutline(Vector2 position, float radius, Color color, Transform follow = null)
    {
        Telegraph t = Create("TelegraphOutline", position, radius);
        t.InitOutline(color, follow);
        return t;
    }

    /// <summary>Quick filled flash that fades out (use for impact moments).</summary>
    public static void Burst(Vector2 position, float radius, Color color, float duration = 0.25f)
    {
        Telegraph t = Spawn(position, radius, color, null, true, false);
        t.SetProgress(1f);
        t.StartCoroutine(t.FadeAndDie(duration));
    }

    private static Telegraph Create(string objectName, Vector2 position, float radius)
    {
        GameObject go = new GameObject(objectName);
        go.transform.position = position;
        // Sprites are exactly 1 unit wide, so scale = diameter.
        go.transform.localScale = Vector3.one * radius * 2f;
        return go.AddComponent<Telegraph>();
    }

    // ------------------------------------------------------------ public controls

    /// <summary>0 = empty, 1 = fully filled. Does nothing for outlines.</summary>
    public void SetProgress(float t)
    {
        if (inner != null)
            inner.transform.localScale = Vector3.one * Mathf.Clamp01(t);
    }

    public void SetColor(Color color)
    {
        baseColor = color;
        SetAlpha(1f);
    }

    public void Close()
    {
        Destroy(gameObject);
    }

    // ------------------------------------------------------------ internals

    private void Init(Color color, Transform followTarget, bool showOuter, bool showOutline)
    {
        baseColor = color;
        follow = followTarget;
        hasFollow = followTarget != null;

        // Crisp, hard-edged pixel discs (match the pixel art) plus a thin white outline of the full area.
        outer = CreateDisc("Outer", SortingOrderOuter, ProceduralSprites.PixelDisc);
        inner = CreateDisc("Inner", SortingOrderInner, ProceduralSprites.PixelDisc);
        outer.enabled = showOuter;
        if (showOutline) edge = CreateDisc("Outline", SortingOrderOutline, ProceduralSprites.PixelRing);

        SetAlpha(1f);
        SetProgress(0f);
    }

    private void InitOutline(Color color, Transform followTarget)
    {
        baseColor = color;
        follow = followTarget;
        hasFollow = followTarget != null;
        outlineOnly = true;

        outer = CreateDisc("Ring", SortingOrderOutline, GetRingSprite());
        SetAlpha(1f);
    }

    // Keeps the telegraph attached to its follow target (e.g. the boss).
    void LateUpdate()
    {
        if (!hasFollow) return;

        if (follow == null)
        {
            Destroy(gameObject);
            return;
        }

        transform.position = follow.position;
    }

    private SpriteRenderer CreateDisc(string discName, int order, Sprite sprite)
    {
        GameObject go = new GameObject(discName);
        go.transform.SetParent(transform, false);

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        // Unlit: the Telegraph sorting layer has no 2D light, so the default lit material would render it black.
        if (UnlitMaterial != null) sr.sharedMaterial = UnlitMaterial;
        sr.sortingLayerName = SortingLayerName;
        sr.sortingOrder = order;
        return sr;
    }

    private void SetAlpha(float multiplier)
    {
        if (outlineOnly)
        {
            Color c = baseColor; c.a = baseColor.a * multiplier;
            outer.color = c;
            return;
        }

        Color o = baseColor; o.a = baseColor.a * 0.35f * multiplier;
        Color i = baseColor; i.a = baseColor.a * multiplier;
        outer.color = o;
        inner.color = i;
        if (edge != null) { Color e = OutlineColor; e.a = OutlineColor.a * multiplier; edge.color = e; }
    }

    private IEnumerator FadeAndDie(float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            SetAlpha(1f - t / duration);
            yield return null;
        }
        Destroy(gameObject);
    }

    // ------------------------------------------------------------ shared material

    private static Material unlitMaterial;

    /// <summary>Unlit sprite material for markers and placeholder sprites, so they keep their colour in dark rooms.</summary>
    public static Material UnlitMaterial
    {
        get
        {
            if (unlitMaterial == null)
            {
                Shader s = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
                if (s != null) unlitMaterial = new Material(s) { name = "Telegraph Unlit (runtime)" };
            }
            return unlitMaterial;
        }
    }

    // ------------------------------------------------------------ generated sprites

    /// <summary>A soft-edged white disc, 1 unit wide. Shared by everything that needs a circle.</summary>
    public static Sprite GetCircleSprite()
    {
        if (circleSprite != null) return circleSprite;

        const int size = 128;
        Texture2D tex = NewTexture(size);
        float r = size / 2f;
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                byte a = (byte)(Mathf.Clamp01(r - d) * 255f);   // 1px anti-aliased edge
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return circleSprite;
    }

    /// <summary>A thin white ring, 1 unit wide.</summary>
    private static Sprite GetRingSprite()
    {
        if (ringSprite != null) return ringSprite;

        const int size = 256;
        Texture2D tex = NewTexture(size);
        float outerR = size / 2f;
        float innerR = outerR * (1f - RingThickness);
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(outerR, outerR));
                // visible only between innerR and outerR, with anti-aliased edges
                float a = Mathf.Clamp01(outerR - d) * Mathf.Clamp01(d - innerR);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        ringSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return ringSprite;
    }

    private static Texture2D NewTexture(int size)
    {
        return new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
    }
}