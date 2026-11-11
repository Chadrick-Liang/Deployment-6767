using UnityEngine;

/// <summary>
/// Neon outline glow for an animated sprite (e.g. the player), matching the glowing props.
/// Draws unlit, solid-colour copies of the source sprite offset in 8 directions just behind it,
/// so the glow follows every animation frame and flip. Optional gentle pulse.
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

    static readonly Vector2[] Dirs =
    {
        new Vector2( 1, 0), new Vector2(-1, 0), new Vector2(0,  1), new Vector2(0, -1),
        new Vector2( 1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1),
    };

    SpriteRenderer[] copies;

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
    }

    void OnDisable()
    {
        if (copies == null) return;
        foreach (var c in copies) if (c) c.gameObject.SetActive(false);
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

        copies = new SpriteRenderer[Dirs.Length];
        for (int i = 0; i < Dirs.Length; i++)
        {
            var go = new GameObject("Outline" + i);
            go.hideFlags = HideFlags.DontSave | HideFlags.NotEditable;
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = glowMaterial;
            copies[i] = sr;
        }
    }

    void LateUpdate()
    {
        if (source == null || glowMaterial == null) return;
        if (copies == null || copies.Length == 0 || copies[0] == null) Build();

        var sprite = source.sprite;
        float ppu = sprite != null ? sprite.pixelsPerUnit : 32f;
        float d = thicknessPixels / ppu;

        var c = color;
        if (pulseAmount > 0f)
            c.a *= 1f - pulseAmount * (0.5f + 0.5f * Mathf.Sin((Application.isPlaying ? Time.time : 0f) * pulseSpeed * Mathf.PI * 2f));

        bool visible = source.enabled && source.gameObject.activeInHierarchy && sprite != null;
        for (int i = 0; i < copies.Length; i++)
        {
            var sr = copies[i];
            sr.enabled = visible;
            if (!visible) continue;
            sr.sprite = sprite;
            sr.flipX = source.flipX;
            sr.flipY = source.flipY;
            sr.color = c;
            sr.sortingLayerID = source.sortingLayerID;
            sr.sortingOrder = source.sortingOrder + sortingOrderOffset;
            sr.transform.localPosition = (Vector3)(Dirs[i].normalized * d);
        }
    }
}
