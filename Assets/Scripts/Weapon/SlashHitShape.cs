using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pixel-accurate hit area for the melee slash artwork. The visible glow of a slash
/// SpriteRenderer (its sprite's alpha, after the renderer's position, rotation, scale and
/// flips) is the area that hits enemies and deflects bullets, so what the player sees is
/// exactly what connects. Works for any slash art (normal / Electric Wrench), any number of
/// strokes (Dual Wrench) and any scale (Wrench Range).
///
/// Masks are built once per sprite from the texture (no Read/Write flag needed) and cached.
/// "Whole sheet" masks are the union of every equally-sized frame in the sprite's texture,
/// i.e. the full arc the slash animation sweeps.
/// </summary>
public static class SlashHitShape
{
    // Mask resolution: one cell per CellPx x CellPx texture pixels.
    private const int CellPx = 3;
    private const int MaxSheetTiles = 256;

    private sealed class Mask
    {
        public int cols, rows;
        public bool[] on;
        public Vector2 min;     // sprite-local position of the bottom-left of cell (0, 0)
        public float cell;      // cell size in sprite-local units
        public Vector2[] centres;
        public Vector2 boundsCentre;
        public float boundsRadius;
    }

    private static readonly Dictionary<Texture2D, Color32[]> pixelCache = new();
    private static readonly Dictionary<(Sprite, bool, byte), Mask> maskCache = new();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCaches()
    {
        pixelCache.Clear();
        maskCache.Clear();
    }

    /// <summary>World circle that encloses the stroke's art (for cheap physics pre-queries).</summary>
    public static bool TryGetWorldCircle(
        SpriteRenderer renderer, Sprite sprite, bool wholeSheet, float alphaThreshold,
        out Vector2 centre, out float radius)
    {
        centre = Vector2.zero;
        radius = 0f;
        Mask m = GetMask(sprite, wholeSheet, alphaThreshold);
        if (renderer == null || m == null) return false;

        Transform t = renderer.transform;
        centre = t.TransformPoint(Flip(renderer, m.boundsCentre));
        radius = m.boundsRadius * MaxScale(t);
        return true;
    }

    /// <summary>True if the collider touches the stroke's visible glow.</summary>
    public static bool OverlapsCollider(
        SpriteRenderer renderer, Sprite sprite, bool wholeSheet, float alphaThreshold, Collider2D collider)
    {
        Mask m = GetMask(sprite, wholeSheet, alphaThreshold);
        if (renderer == null || collider == null || m == null) return false;

        Transform t = renderer.transform;
        float cellRadius = m.cell * 0.7072f * MaxScale(t);
        Bounds cb = collider.bounds;
        cb.Expand(cellRadius * 2f);
        float sqr = cellRadius * cellRadius;

        foreach (Vector2 c in m.centres)
        {
            Vector2 w = t.TransformPoint(Flip(renderer, c));
            if (!cb.Contains(new Vector3(w.x, w.y, cb.center.z))) continue;
            if ((collider.ClosestPoint(w) - w).sqrMagnitude <= sqr) return true;
        }
        return false;
    }

    /// <summary>True if a circle (e.g. a bullet) at worldPoint touches the stroke's visible glow.</summary>
    public static bool ContainsCircle(
        SpriteRenderer renderer, Sprite sprite, bool wholeSheet, float alphaThreshold,
        Vector2 worldPoint, float worldRadius)
    {
        Mask m = GetMask(sprite, wholeSheet, alphaThreshold);
        if (renderer == null || m == null) return false;

        Transform t = renderer.transform;
        float scale = Mathf.Max(0.0001f, MaxScale(t));
        Vector2 local = Flip(renderer, t.InverseTransformPoint(worldPoint));
        float reach = Mathf.Max(0f, worldRadius) / scale + m.cell * 0.7072f;

        int x0 = Mathf.FloorToInt((local.x - reach - m.min.x) / m.cell);
        int x1 = Mathf.FloorToInt((local.x + reach - m.min.x) / m.cell);
        int y0 = Mathf.FloorToInt((local.y - reach - m.min.y) / m.cell);
        int y1 = Mathf.FloorToInt((local.y + reach - m.min.y) / m.cell);
        x0 = Mathf.Max(0, x0); y0 = Mathf.Max(0, y0);
        x1 = Mathf.Min(m.cols - 1, x1); y1 = Mathf.Min(m.rows - 1, y1);

        float sqr = reach * reach;
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
        {
            if (!m.on[x + y * m.cols]) continue;
            Vector2 c = m.min + new Vector2((x + 0.5f) * m.cell, (y + 0.5f) * m.cell);
            if ((c - local).sqrMagnitude <= sqr) return true;
        }
        return false;
    }

    /// <summary>World positions of the glow cells (debug gizmos).</summary>
    public static float CollectWorldCells(
        SpriteRenderer renderer, Sprite sprite, bool wholeSheet, float alphaThreshold, List<Vector3> into)
    {
        Mask m = GetMask(sprite, wholeSheet, alphaThreshold);
        if (renderer == null || m == null) return 0f;
        Transform t = renderer.transform;
        foreach (Vector2 c in m.centres)
            into.Add(t.TransformPoint(Flip(renderer, c)));
        return m.cell * MaxScale(t);
    }

    private static Vector2 Flip(SpriteRenderer r, Vector2 p)
    {
        if (r.flipX) p.x = -p.x;
        if (r.flipY) p.y = -p.y;
        return p;
    }

    private static float MaxScale(Transform t)
    {
        Vector3 s = t.lossyScale;
        return Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));
    }

    private static Mask GetMask(Sprite sprite, bool wholeSheet, float alphaThreshold)
    {
        if (sprite == null || sprite.texture == null) return null;

        byte thr = (byte)Mathf.Clamp(Mathf.RoundToInt(alphaThreshold * 255f), 1, 255);
        var key = (sprite, wholeSheet, thr);
        if (maskCache.TryGetValue(key, out Mask cached)) return cached;

        Mask m = Build(sprite, wholeSheet, thr);
        maskCache[key] = m;
        return m;
    }

    private static Mask Build(Sprite sprite, bool wholeSheet, byte thr)
    {
        Texture2D tex = sprite.texture;
        Color32[] px = ReadPixels(tex);
        if (px == null) return null;

        Rect tr;
        try { tr = sprite.textureRect; }
        catch { tr = sprite.rect; }           // tight-packed sprites have no textureRect

        int w = Mathf.Max(1, Mathf.RoundToInt(tr.width));
        int h = Mathf.Max(1, Mathf.RoundToInt(tr.height));
        int rx = Mathf.RoundToInt(tr.x);
        int ry = Mathf.RoundToInt(tr.y);
        Vector2 offset = sprite.textureRectOffset;
        float ppu = sprite.pixelsPerUnit;

        var m = new Mask
        {
            cols = Mathf.CeilToInt(w / (float)CellPx),
            rows = Mathf.CeilToInt(h / (float)CellPx),
            cell = CellPx / ppu,
            min = (offset - sprite.pivot) / ppu
        };
        m.on = new bool[m.cols * m.rows];

        // Tiles to fold together: just this frame, or every same-size frame on the sheet.
        var tiles = new List<Vector2Int>();
        if (wholeSheet && !sprite.packed)
        {
            for (int ty = ry % h; ty + h <= tex.height; ty += h)
            for (int tx = rx % w; tx + w <= tex.width; tx += w)
                tiles.Add(new Vector2Int(tx, ty));
            if (tiles.Count > MaxSheetTiles) tiles.Clear();
        }
        if (tiles.Count == 0) tiles.Add(new Vector2Int(rx, ry));

        foreach (Vector2Int tile in tiles)
        for (int y = 0; y < h; y++)
        {
            int row = (tile.y + y) * tex.width;
            int cy = (y / CellPx) * m.cols;
            for (int x = 0; x < w; x++)
            {
                if (px[row + tile.x + x].a >= thr)
                    m.on[x / CellPx + cy] = true;
            }
        }

        var centres = new List<Vector2>();
        Vector2 lo = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 hi = new Vector2(float.MinValue, float.MinValue);
        for (int y = 0; y < m.rows; y++)
        for (int x = 0; x < m.cols; x++)
        {
            if (!m.on[x + y * m.cols]) continue;
            Vector2 c = m.min + new Vector2((x + 0.5f) * m.cell, (y + 0.5f) * m.cell);
            centres.Add(c);
            lo = Vector2.Min(lo, c);
            hi = Vector2.Max(hi, c);
        }
        m.centres = centres.ToArray();
        if (centres.Count == 0) return m;

        m.boundsCentre = (lo + hi) * 0.5f;
        m.boundsRadius = (hi - lo).magnitude * 0.5f + m.cell;
        return m;
    }

    private static Color32[] ReadPixels(Texture2D tex)
    {
        if (pixelCache.TryGetValue(tex, out Color32[] px)) return px;

        if (tex.isReadable)
        {
            try { px = tex.GetPixels32(); }
            catch { px = null; }
        }

        if (px == null)
        {
            // Not Read/Write enabled (or compressed): copy through the GPU once.
            RenderTexture rt = RenderTexture.GetTemporary(
                tex.width, tex.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            Graphics.Blit(tex, rt);
            RenderTexture.active = rt;
            var copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false, true);
            copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            copy.Apply(false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(rt);
            px = copy.GetPixels32();
            if (Application.isPlaying) Object.Destroy(copy);
            else Object.DestroyImmediate(copy);
        }

        pixelCache[tex] = px;
        return px;
    }
}
