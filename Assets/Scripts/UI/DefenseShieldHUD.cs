using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Defense Boost on the player HUD: a polished steel plate behind the whole HUD (level badge,
/// health bar, XP bar) with a soft silver glow on its edges and a shine that sweeps across it.
/// The plate gets taller at levels 1, 2 and 3 (it grows up and down evenly). Hidden at level 0.
/// It sits behind every HUD piece, so the bars, the HP glow and the XP Boost arrow draw on top.
/// All art (chrome gradient + bevel, glow, shine) is generated at runtime; no shader needed.
/// </summary>
public class DefenseShieldHUD : MonoBehaviour
{
    [Header("Skill")]
    [SerializeField] private SkillData skill;
    [Tooltip("Found automatically if empty.")]
    [SerializeField] private PlayerSkillManager skillManager;
    [Tooltip("Play mode testing: -1 = use the skill's level, 0-3 = force that level.")]
    [SerializeField, Range(-1, 3)] private int debugLevelOverride = -1;

    [Header("HUD Pieces (the plate covers all of them)")]
    [SerializeField] private RectTransform[] pieces;

    [Header("Plate")]
    [Tooltip("Tint over the generated steel (white = as generated).")]
    [SerializeField] private Color plateTint = Color.white;
    [Tooltip("Space added left and right of the HUD (UI units). Stays the same at every level.")]
    [SerializeField, Min(0f)] private float sidePadding = 12f;
    [Tooltip("Space added above AND below the HUD per level (UI units), so the plate gets taller.")]
    [SerializeField] private float[] verticalPaddingPerLevel = { 8f, 14f, 20f };
    [Tooltip("UI units per steel texture pixel (bevel/rim chunkiness).")]
    [SerializeField, Min(0.5f)] private float steelPixelSize = 2.5f;

    [Header("Edge Glow")]
    [SerializeField] private Color glowColor = new Color(0.82f, 0.88f, 1f, 0.75f);
    [Tooltip("How far the glow reaches past the plate's edges (UI units).")]
    [SerializeField, Min(0f)] private float glowSize = 20f;

    [Header("Shine")]
    [SerializeField] private Color shineColor = new Color(1f, 1f, 1f, 0.9f);
    [SerializeField, Min(1f)] private float shineWidth = 64f;
    [SerializeField] private float shineAngle = -22f;
    [Tooltip("Seconds between shine sweeps.")]
    [SerializeField, Min(0.1f)] private float shineInterval = 3.5f;
    [Tooltip("Seconds one sweep takes to cross the plate.")]
    [SerializeField, Min(0.05f)] private float shineDuration = 0.8f;

    private const int SteelW = 32, SteelH = 64, SteelBorder = 3;

    private RectTransform container;
    private Image plate;
    private Image glow;
    private RectTransform shineMask;
    private RectTransform shine;
    private int shownLevel = -1;
    private readonly Vector3[] corners = new Vector3[4];

    private static Sprite glowSprite, steelSprite, shineSprite;

    private void Update()
    {
        int level = debugLevelOverride >= 0 ? debugLevelOverride : ReadSkillLevel();
        if (level != shownLevel)
        {
            shownLevel = level;
            if (level > 0) EnsureVisuals();
            if (container != null) container.gameObject.SetActive(level > 0);
        }
    }

    private void LateUpdate()
    {
        if (shownLevel <= 0 || container == null) return;
        Layout();
        AnimateShine();
    }

    private int ReadSkillLevel()
    {
        if (skill == null) return 0;
        if (skillManager == null)
        {
            skillManager = FindFirstObjectByType<PlayerSkillManager>();
            if (skillManager == null) return 0;
        }
        return skillManager.GetSkillLevel(skill);
    }

    private void EnsureVisuals()
    {
        if (container != null) return;

        container = new GameObject("Defense Shield", typeof(RectTransform)).GetComponent<RectTransform>();
        container.SetParent(transform, false);
        container.SetAsFirstSibling(); // behind every HUD piece
        container.anchorMin = Vector2.zero;
        container.anchorMax = Vector2.one;
        container.offsetMin = container.offsetMax = Vector2.zero;

        glow = CreateImage("Edge Glow", container, glowColor);
        glow.sprite = GetGlowSprite();
        glow.type = Image.Type.Sliced;

        plate = CreateImage("Steel Plate", container, plateTint);
        plate.sprite = GetSteelSprite();
        plate.type = Image.Type.Sliced;

        // Shine: a soft diagonal stripe, clipped to the plate by a RectMask2D.
        shineMask = new GameObject("Shine Mask", typeof(RectTransform), typeof(RectMask2D))
            .GetComponent<RectTransform>();
        shineMask.SetParent(container, false);
        shineMask.anchorMin = shineMask.anchorMax = new Vector2(0.5f, 0.5f);
        Image stripe = CreateImage("Shine", shineMask, shineColor);
        stripe.sprite = GetShineSprite();
        shine = stripe.rectTransform;
        shine.localEulerAngles = new Vector3(0f, 0f, shineAngle);
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        var img = go.GetComponent<Image>();
        img.raycastTarget = false;
        img.color = color;
        return img;
    }

    private void Layout()
    {
        bool any = false;
        Rect r = new Rect();
        foreach (RectTransform piece in pieces)
        {
            if (piece == null || !piece.gameObject.activeInHierarchy) continue;
            piece.GetWorldCorners(corners);
            foreach (Vector3 w in corners)
            {
                Vector2 p = container.InverseTransformPoint(w);
                if (!any) { r = new Rect(p, Vector2.zero); any = true; }
                else r = Rect.MinMaxRect(Mathf.Min(r.xMin, p.x), Mathf.Min(r.yMin, p.y),
                                         Mathf.Max(r.xMax, p.x), Mathf.Max(r.yMax, p.y));
            }
        }
        if (!any) return;

        float vertical = verticalPaddingPerLevel != null && verticalPaddingPerLevel.Length > 0
            ? verticalPaddingPerLevel[Mathf.Clamp(shownLevel - 1, 0, verticalPaddingPerLevel.Length - 1)]
            : 8f;

        Vector2 size = new Vector2(r.width + sidePadding * 2f, r.height + vertical * 2f);
        float refPpu = CanvasRefPpu();

        RectTransform p0 = plate.rectTransform;
        p0.sizeDelta = size;
        p0.anchoredPosition = r.center;
        plate.pixelsPerUnitMultiplier = refPpu / 100f / steelPixelSize; // 1 steel px = steelPixelSize units

        RectTransform g = glow.rectTransform;
        g.sizeDelta = size + Vector2.one * glowSize * 2f;
        g.anchoredPosition = r.center;
        float glowEdge = glowSprite.border.x * refPpu / glowSprite.pixelsPerUnit;
        glow.pixelsPerUnitMultiplier = glowEdge / Mathf.Max(0.01f, glowSize);

        // Shine stays inside the rim.
        float rim = steelPixelSize;
        shineMask.sizeDelta = size - Vector2.one * rim * 2f;
        shineMask.anchoredPosition = r.center;
        shine.sizeDelta = new Vector2(shineWidth, size.y * 2f);
    }

    private void AnimateShine()
    {
        float t = Time.unscaledTime % shineInterval;
        bool sweeping = t < shineDuration;
        shine.gameObject.SetActive(sweeping);
        if (!sweeping) return;

        float half = shineMask.sizeDelta.x * 0.5f + shineWidth * 1.5f;
        float x = Mathf.Lerp(-half, half, Mathf.SmoothStep(0f, 1f, t / shineDuration));
        shine.anchoredPosition = new Vector2(x, 0f);
    }

    private float CanvasRefPpu()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        return canvas != null ? canvas.referencePixelsPerUnit : 100f;
    }

    // ---------- generated art ----------

    // Chrome steel, 9-sliced: bright top lip and lit left edge, shadowed bottom and right edge,
    // a 1px dark rim with clipped corners, and a vertical chrome gradient in the middle.
    private static Sprite GetSteelSprite()
    {
        if (steelSprite != null) return steelSprite;

        Color dark = new Color(0.27f, 0.30f, 0.35f);
        Color mid = new Color(0.60f, 0.64f, 0.70f);
        Color light = new Color(0.93f, 0.96f, 1.00f);
        Color rimColor = new Color(0.07f, 0.08f, 0.10f);

        var tex = NewTexture("DefenseShieldSteel", SteelW, SteelH, FilterMode.Point);
        var px = new Color32[SteelW * SteelH];
        for (int y = 0; y < SteelH; y++)
        for (int x = 0; x < SteelW; x++)
        {
            Color c;
            bool rim = x == 0 || y == 0 || x == SteelW - 1 || y == SteelH - 1;
            bool corner = (x == 0 || x == SteelW - 1) && (y == 0 || y == SteelH - 1);
            if (corner) { px[y * SteelW + x] = new Color32(0, 0, 0, 0); continue; }

            if (rim) c = rimColor;
            else if (y >= SteelH - SteelBorder) c = Color.Lerp(light, Color.white, 0.6f);      // top lip
            else if (y < SteelBorder) c = Color.Lerp(dark, rimColor, 0.45f);                  // bottom shadow
            else
            {
                float ny = (y - SteelBorder) / (float)(SteelH - SteelBorder * 2 - 1);
                c = Color.Lerp(dark, mid, Mathf.SmoothStep(0f, 1f, ny / 0.6f));
                float band = Mathf.Exp(-Mathf.Pow((ny - 0.74f) / 0.1f, 2f));
                c = Color.Lerp(c, light, band);
                float darkLine = Mathf.Exp(-Mathf.Pow((ny - 0.52f) / 0.05f, 2f));
                c *= 1f - darkLine * 0.35f;
                if (x < SteelBorder) c = Color.Lerp(c, light, 0.35f);                         // lit left edge
                else if (x >= SteelW - SteelBorder) c *= 0.72f;                               // shaded right edge
            }
            c.a = 1f;
            px[y * SteelW + x] = c;
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);

        steelSprite = Sprite.Create(tex, new Rect(0, 0, SteelW, SteelH), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(SteelBorder, SteelBorder, SteelBorder, SteelBorder));
        steelSprite.name = "DefenseShieldSteel";
        return steelSprite;
    }

    // White glow with a soft falloff, 9-sliced so it stretches cleanly around any rectangle.
    private static Sprite GetGlowSprite()
    {
        if (glowSprite != null) return glowSprite;

        const int size = 64;
        const float radius = size * 0.5f;
        var tex = NewTexture("DefenseShieldGlow", size, size, FilterMode.Bilinear);
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f - radius) / radius;
            float dy = (y + 0.5f - radius) / radius;
            float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
            float a = (1f - d) * (1f - d);
            px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);

        glowSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(31, 31, 31, 31));
        glowSprite.name = "DefenseShieldGlow";
        return glowSprite;
    }

    // Soft vertical stripe: bright centre fading to clear at both sides.
    private static Sprite GetShineSprite()
    {
        if (shineSprite != null) return shineSprite;

        const int w = 32, h = 4;
        var tex = NewTexture("DefenseShieldShine", w, h, FilterMode.Bilinear);
        var px = new Color32[w * h];
        for (int x = 0; x < w; x++)
        {
            float d = Mathf.Abs((x + 0.5f) / w * 2f - 1f);
            byte a = (byte)Mathf.RoundToInt(Mathf.Pow(1f - d, 2f) * 255f);
            for (int y = 0; y < h; y++) px[y * w + x] = new Color32(255, 255, 255, a);
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);

        shineSprite = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
        shineSprite.name = "DefenseShieldShine";
        return shineSprite;
    }

    private static Texture2D NewTexture(string name, int w, int h, FilterMode filter) =>
        new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            name = name,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = filter
        };
}
