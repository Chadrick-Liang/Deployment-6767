using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Warning indicators for line (box) and cone (arc) attacks, generated in code like Telegraph (which does circles).
///   Faint full-size shape = where it will hit; a brighter copy grows from the origin as SetProgress goes 0 -> 1.
/// Matches a HazardArea, so what the player sees is exactly what gets checked for damage.
/// </summary>
public class ShapeTelegraph : MonoBehaviour
{
    private const string SortingLayerName = "Telegraph";

    private static Sprite boxSprite;
    private static readonly Dictionary<int, Sprite> wedgeSprites = new Dictionary<int, Sprite>();

    private SpriteRenderer outer, inner;
    private Color baseColor;

    /// <summary>Box from 'start' along 'direction' (length x width).</summary>
    public static ShapeTelegraph Box(Vector2 start, Vector2 direction, float length, float width, Color color)
    {
        ShapeTelegraph t = Create("LineTelegraph", start, direction);
        t.Build(GetBoxSprite(), new Vector2(length, width), color);
        return t;
    }

    /// <summary>Cone from 'origin' along 'direction', with the given radius and half angle (up to 90 degrees).</summary>
    public static ShapeTelegraph Arc(Vector2 origin, Vector2 direction, float radius, float halfAngle, Color color)
    {
        ShapeTelegraph t = Create("ConeTelegraph", origin, direction);
        // The wedge sprite is 1 unit long and (2 * sin(halfAngle)) units tall, apex at its left-centre.
        t.Build(GetWedgeSprite(halfAngle), new Vector2(radius, radius), color);
        return t;
    }

    /// <summary>Same shape as a HazardArea (box or arc). Circles should use Telegraph instead.</summary>
    public static ShapeTelegraph For(HazardArea area, Color color) =>
        area.shape == HazardShape.Arc
            ? Arc(area.origin, area.direction, area.radius, area.halfAngle, color)
            : Box(area.origin, area.direction, area.length, area.width, color);

    private static ShapeTelegraph Create(string objectName, Vector2 origin, Vector2 direction)
    {
        var go = new GameObject(objectName);
        go.transform.SetPositionAndRotation(origin,
            Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
        return go.AddComponent<ShapeTelegraph>();
    }

    private void Build(Sprite sprite, Vector2 size, Color color)
    {
        baseColor = color;
        outer = MakePart("Outer", sprite, 0);
        inner = MakePart("Inner", sprite, 1);
        outer.transform.localScale = new Vector3(size.x, size.y, 1f);
        inner.transform.localScale = new Vector3(0f, size.y, 1f);
        innerFullScale = new Vector3(size.x, size.y, 1f);
        SetColor(color);
    }

    private Vector3 innerFullScale;

    private SpriteRenderer MakePart(string partName, Sprite sprite, int order)
    {
        var go = new GameObject(partName);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerName = SortingLayerName;
        sr.sortingOrder = order;
        return sr;
    }

    /// <summary>
    /// Draws the telegraph on another sorting layer / order instead of the Telegraph layer (which is above everything),
    /// e.g. just behind a boss whose own body the line starts on.
    /// </summary>
    public void SetSorting(string layerName, int order)
    {
        outer.sortingLayerName = layerName;
        outer.sortingOrder = order;
        inner.sortingLayerName = layerName;
        inner.sortingOrder = order + 1;
    }

    /// <summary>0 = nothing filled, 1 = filled to the end.</summary>
    public void SetProgress(float t)
    {
        t = Mathf.Clamp01(t);
        // Lines fill lengthwise; cones grow outward from the apex.
        bool cone = outer.sprite != boxSprite;
        inner.transform.localScale = cone ? innerFullScale * t : new Vector3(innerFullScale.x * t, innerFullScale.y, 1f);
    }

    /// <summary>Moves / re-aims the telegraph (e.g. while it tracks the player).</summary>
    public void Place(Vector2 origin, Vector2 direction)
    {
        transform.SetPositionAndRotation(origin,
            Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
    }

    public void SetColor(Color color)
    {
        baseColor = color;
        Color o = color; o.a *= 0.35f;
        outer.color = o;
        inner.color = color;
    }

    public void Close()
    {
        if (this != null) Destroy(gameObject);
    }

    // ------------------------------------------------------------ generated sprites

    private static Sprite GetBoxSprite()
    {
        if (boxSprite != null) return boxSprite;
        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[16];
        for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
        tex.SetPixels32(px);
        tex.Apply();
        // 1x1 unit, pivot at the left-centre so scaling X extends it from the origin.
        boxSprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0f, 0.5f), 4);
        return boxSprite;
    }

    private static Sprite GetWedgeSprite(float halfAngle)
    {
        halfAngle = Mathf.Clamp(halfAngle, 1f, 90f);
        int key = Mathf.RoundToInt(halfAngle);
        if (wedgeSprites.TryGetValue(key, out Sprite cached) && cached != null) return cached;

        const int w = 128;
        float halfHeight = Mathf.Sin(key * Mathf.Deg2Rad);          // in units of the radius
        int h = Mathf.Max(2, Mathf.CeilToInt(w * halfHeight * 2f));
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var px = new Color32[w * h];
        float cy = h / 2f;

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f - cy);
                float r = p.magnitude;
                float ang = Mathf.Abs(Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg);
                float edge = Mathf.Clamp01(w - r) * Mathf.Clamp01((key - ang) * 2f);   // soft outer edge + sides
                px[y * w + x] = new Color32(255, 255, 255, (byte)(edge * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();

        // 'w' pixels per unit: the wedge is exactly 1 unit long; the pivot sits at the apex.
        Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0f, 0.5f), w);
        wedgeSprites[key] = s;
        return s;
    }
}
