using System.Collections;
using UnityEngine;

/// <summary>
/// Circle attack indicators, generated in code (no sprite needed).
///   Spawn() - filled disc: faint outer disc = full area, inner disc grows to fill it.
/// No collider, so bullets and the player ignore them.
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

    private SpriteRenderer outer;   // faint disc
    private SpriteRenderer inner;   // growing disc
    private SpriteRenderer edge;    // crisp outline of the full area (filled telegraphs)

    /// <summary>Colour of the thin outline drawn around filled telegraphs.</summary>
    public static Color OutlineColor = new Color(1f, 1f, 1f, 0.85f);
    private Color baseColor;
    private Transform follow;
    private bool hasFollow;

    // ------------------------------------------------------------ spawning

    /// <summary>Filled telegraph. Pass 'follow' to stick to a transform; showOuter=false hides the faint full-size disc.</summary>
    public static Telegraph Spawn(Vector2 position, float radius, Color color, Transform follow = null, bool showOuter = true, bool showOutline = true)
    {
        Telegraph t = Create("Telegraph", position, radius);
        t.Init(color, follow, showOuter, showOutline);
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

    /// <summary>0 = empty, 1 = fully filled.</summary>
    public void SetProgress(float t)
    {
        if (inner != null)
            inner.transform.localScale = Vector3.one * Mathf.Clamp01(t);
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
}
