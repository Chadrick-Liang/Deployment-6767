using UnityEngine;

/// <summary>
/// Small generated sprites for placeholder effects (1 world unit wide, pivot in the centre).
/// Swap them for real art whenever you like.
/// </summary>
public static class ProceduralSprites
{
    private static Sprite softCircle, disc, ring, square, thinRing, pixelDisc, pixelRing;

    /// <summary>Round blob that fades out towards the edge (shadows, scorch marks, glows).</summary>
    public static Sprite SoftCircle => softCircle != null ? softCircle : (softCircle = Make("SoftCircle", 128, d =>
    {
        float a = Mathf.Clamp01(1f - d);
        return a * a * (3f - 2f * a);
    }));

    /// <summary>Solid circle with a slightly soft edge (holes, plates).</summary>
    public static Sprite Disc => disc != null ? disc : (disc = Make("Disc", 128, d => Mathf.Clamp01((1f - d) / 0.06f)));

    /// <summary>Thin glowing ring on the outer edge (hot cut edges).</summary>
    public static Sprite Ring => ring != null ? ring : (ring = Make("Ring", 128, d =>
    {
        float x = Mathf.Abs(d - 0.88f) / 0.12f;
        float a = Mathf.Clamp01(1f - x);
        return a * a;
    }));

    /// <summary>Crisp thin outline circle (area markers, no glow).</summary>
    public static Sprite ThinRing => thinRing != null ? thinRing : (thinRing = Make("ThinRing", 256, d => Mathf.Clamp01(1f - Mathf.Abs(d - 0.985f) / 0.012f) > 0.5f ? 1f : 0f));

    /// <summary>Hard-edged pixel circle (point filtered) for crisp warning fills.</summary>
    public static Sprite PixelDisc => pixelDisc != null ? pixelDisc : (pixelDisc = Make("PixelDisc", 96, d => d <= 1f ? 1f : 0f, false, true));

    /// <summary>Hard-edged pixel ring outline (point filtered), about 3% of the radius thick.</summary>
    public static Sprite PixelRing => pixelRing != null ? pixelRing : (pixelRing = Make("PixelRing", 128, d => d <= 1f && d >= 0.955f ? 1f : 0f, false, true));

    /// <summary>Plain white square (masks).</summary>
    public static Sprite Square => square != null ? square : (square = Make("Square", 8, d => 1f, true));

    private static Sprite Make(string name, int size, System.Func<float, float> alpha, bool square = false, bool pixel = false)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = square || pixel ? FilterMode.Point : FilterMode.Bilinear
        };

        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f;
                float dy = (y + 0.5f) / size * 2f - 1f;
                float d = square ? 0f : Mathf.Sqrt(dx * dx + dy * dy);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(d)) * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);

        Sprite s = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        s.name = name;
        return s;
    }
}
