using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Glow for a final-boss hand, the way Boss 1's slash glow works (an unlit glow sprite that follows the frame
/// being shown), so it shines whatever the room lighting is:
///   - Arm pieces: a soft glow over the arm's energy highlights (white for the light hand, purple for the void hand).
///     The arm itself keeps its own lit look.
///   - Effects: every effect the hand spawns (HandAttack.PlayFx) and every projectile it fires is drawn unlit,
///     with a soft glow layer behind it.
/// Glow frames are separate "_Glow" sheets sliced exactly like their art; Sources[i] glows with Glows[i].
/// </summary>
public class HandGlowSet : MonoBehaviour
{
    [Header("Frames")]
    [Tooltip("Art frames that have a glow version (arm sprites and effect frames).")]
    [SerializeField] private Sprite[] sources = new Sprite[0];
    [Tooltip("Same length and order as Sources.")]
    [SerializeField] private Sprite[] glows = new Sprite[0];

    [Header("Arm")]
    [SerializeField] private SpriteRenderer[] armPieces = new SpriteRenderer[0];
    [SerializeField] private Color armGlowTint = new Color(1f, 1f, 1f, 0.8f);
    [Tooltip("Slow breathing of the arm glow (0 = steady).")]
    [Range(0f, 1f)] [SerializeField] private float armPulse = 0.25f;
    [SerializeField] private float armPulseSpeed = 1.6f;

    [Header("Effects")]
    [Tooltip("Unlit material for the effects themselves (Sprite-Unlit-Default), so they don't dim in the dark room.")]
    [SerializeField] private Material effectMaterial;
    [SerializeField] private Color effectGlowTint = new Color(1f, 1f, 1f, 1f);
    [Tooltip("The glow layer is drawn this much bigger than the effect, so it spills past the artwork.")]
    [SerializeField, Min(1f)] private float effectGlowScale = 1.25f;

    [Header("Effect outline (like the player's special attack)")]
    [Tooltip("Adds the player's flame outline (SpriteOutlineGlow) around every effect, coloured from Outline Palette.")]
    [SerializeField] private bool effectOutline = false;
    [Tooltip("Solid-colour unlit material (Assets/Materials/SpriteGlowOutline.mat).")]
    [SerializeField] private Material outlineMaterial;
    [SerializeField] private Color[] outlinePalette =
    {
        new Color(1f, 0.35f, 0.4f, 1f), new Color(1f, 0.7f, 0.3f, 1f), new Color(1f, 0.95f, 0.4f, 1f),
        new Color(0.45f, 1f, 0.55f, 1f), new Color(0.35f, 0.9f, 1f, 1f), new Color(0.55f, 0.5f, 1f, 1f), new Color(1f, 0.45f, 0.9f, 1f),
    };
    [Tooltip("Outline thickness in world units (the same on every effect, whatever its size).")]
    [SerializeField, Min(0.001f)] private float outlineWorldWidth = 0.08f;
    [Range(0f, 1f)] [SerializeField] private float outlineAlpha = 0.9f;

    [Header("Effect outline (shader, crisp)")]
    [Tooltip("Material using Custom/Sprite Rainbow Outline (LightHand_RainbowOutline / VoidHand_GlowOutline). " +
             "When set, effects use it instead of the copy-based outline above.")]
    [SerializeField] private Material rainbowOutlineMaterial;
    [Tooltip("Crisp rim width in world units.")]
    [SerializeField, Min(0.001f)] private float rimWorldWidth = 0.05f;
    [Tooltip("Soft glow width in world units.")]
    [SerializeField, Min(0.001f)] private float glowWorldWidth = 0.22f;

    [Header("Rendering")]
    [Tooltip("Unlit material for the glow layers (Sprite-Unlit-Default).")]
    [SerializeField] private Material glowMaterial;

    private Dictionary<Sprite, Sprite> map;
    private readonly List<Follower> armGlows = new List<Follower>();

    private Dictionary<Sprite, Sprite> Map
    {
        get
        {
            if (map != null) return map;
            map = new Dictionary<Sprite, Sprite>();
            for (int i = 0; i < sources.Length && i < glows.Length; i++)
                if (sources[i] != null && glows[i] != null) map[sources[i]] = glows[i];
            return map;
        }
    }

    private void Start()
    {
        foreach (SpriteRenderer piece in armPieces)
            if (piece != null) armGlows.Add(AddGlow(piece, armGlowTint, 0, 1f, inFront: true));
    }

    private void Update()
    {
        if (armPulse <= 0f) return;
        float k = 1f - armPulse * (0.5f + 0.5f * Mathf.Sin(Time.time * armPulseSpeed * Mathf.PI * 2f));
        foreach (Follower f in armGlows) if (f != null) f.Strength = k;
    }

    /// <summary>Draws an effect unlit and gives it a glow layer behind it. Safe to call with null.</summary>
    public void DecorateEffect(SpriteRenderer fx)
    {
        if (fx == null) return;
        if (effectMaterial != null) fx.sharedMaterial = effectMaterial;
        if (rainbowOutlineMaterial != null)
        {
            // Art on the effect itself, outline + glow on a copy just behind it. Every effect's outline sits under
            // every effect's art, so overlapping pieces (the fire wall's segments, a burst over a beam) merge into
            // one shape with a single outline instead of each piece drawing its own edge through its neighbours.
            fx.sharedMaterial = rainbowOutlineMaterial;
            SetFlags(fx, showArt: true, showOutline: false);
            if (fx.GetComponentInChildren<OutlinePass>() == null)
            {
                var go = new GameObject("Outline");
                go.layer = fx.gameObject.layer;
                go.transform.SetParent(fx.transform, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sharedMaterial = rainbowOutlineMaterial;
                go.AddComponent<OutlinePass>().Init(fx, sr, rimWorldWidth, glowWorldWidth);
            }
            return;
        }
        if (effectGlowTint.a > 0.001f) AddGlow(fx, effectGlowTint, -1, effectGlowScale, inFront: false);
        if (effectOutline && outlineMaterial != null && fx.GetComponent<SpriteOutlineGlow>() == null)
        {
            SpriteOutlineGlow o = fx.gameObject.AddComponent<SpriteOutlineGlow>();
            o.source = fx;
            o.glowMaterial = outlineMaterial;
            o.flamePalette = outlinePalette;
            o.color = outlinePalette.Length > 0 ? outlinePalette[0] : Color.white;
            o.flameAlpha = outlineAlpha;
            o.flameFadeTime = 0.01f;
            o.pulseAmount = 0f;
            o.flameColorSpeed = 3.5f;
            o.outerRing = true;
            o.outerScale = 1.8f;
            o.outerAlpha = 0.5f;
            o.SetFlame(true);
            fx.gameObject.AddComponent<WorldOutlineWidth>().Init(o, outlineWorldWidth);
        }
    }

    private Follower AddGlow(SpriteRenderer source, Color tint, int orderOffset, float scale, bool inFront)
    {
        var go = new GameObject("Glow");
        go.layer = source.gameObject.layer;
        go.transform.SetParent(source.transform, false);
        go.transform.localPosition = new Vector3(0f, 0f, inFront ? -0.001f : 0.001f);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sharedMaterial = glowMaterial != null ? glowMaterial : Telegraph.UnlitMaterial;
        sr.sortingLayerID = source.sortingLayerID;
        sr.sortingOrder = source.sortingOrder + orderOffset;
        var f = go.AddComponent<Follower>();
        f.Init(source, sr, Map, tint);
        return f;
    }

    private static readonly int ShowArtId = Shader.PropertyToID("_ShowArt");
    private static readonly int ShowOutlineId = Shader.PropertyToID("_ShowOutline");

    private static void SetFlags(SpriteRenderer sr, bool showArt, bool showOutline)
    {
        var block = new MaterialPropertyBlock();
        sr.GetPropertyBlock(block);
        block.SetFloat(ShowArtId, showArt ? 1f : 0f);
        block.SetFloat(ShowOutlineId, showOutline ? 1f : 0f);
        sr.SetPropertyBlock(block);
    }

    /// <summary>
    /// The outline + glow of an effect, drawn by the rainbow-outline shader one sorting step behind its art.
    /// Follows the effect's frame, flip, colour (fades) and sorting, and keeps the widths constant in world units
    /// (also on stretched effects like the beam).
    /// </summary>
    private class OutlinePass : MonoBehaviour
    {
        private static readonly int OutlineId = Shader.PropertyToID("_OutlinePx");
        private static readonly int GlowId = Shader.PropertyToID("_GlowPx");
        private static readonly int AspectId = Shader.PropertyToID("_AspectX");
        private SpriteRenderer source, sr;
        private float rim, glow;
        private MaterialPropertyBlock block;

        public void Init(SpriteRenderer src, SpriteRenderer r, float rimWorld, float glowWorld)
        {
            source = src; sr = r; rim = rimWorld; glow = glowWorld; block = new MaterialPropertyBlock();
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (source == null) { Destroy(gameObject); return; }
            sr.enabled = source.enabled && source.sprite != null;
            if (!sr.enabled) return;
            sr.sprite = source.sprite;
            sr.flipX = source.flipX;
            sr.flipY = source.flipY;
            sr.color = source.color;
            sr.sortingLayerID = source.sortingLayerID;
            sr.sortingOrder = source.sortingOrder - 1;

            Vector3 ls = source.transform.lossyScale;
            float sx = Mathf.Max(0.0001f, Mathf.Abs(ls.x)), sy = Mathf.Max(0.0001f, Mathf.Abs(ls.y));
            float perWorldY = sr.sprite.pixelsPerUnit / sy;   // texels per world unit along the sprite's Y
            sr.GetPropertyBlock(block);
            block.SetFloat(OutlineId, rim * perWorldY);
            block.SetFloat(GlowId, glow * perWorldY);
            block.SetFloat(AspectId, sy / sx);                 // X texels per Y texel for the same world distance
            block.SetFloat(ShowArtId, 0f);
            block.SetFloat(ShowOutlineId, 1f);
            sr.SetPropertyBlock(block);
        }
    }

    /// <summary>Keeps an outline's thickness constant in world units while the effect is scaled / stretched.</summary>
    private class WorldOutlineWidth : MonoBehaviour
    {
        private SpriteOutlineGlow outline;
        private SpriteRenderer sr;
        private float width;

        public void Init(SpriteOutlineGlow o, float worldWidth)
        {
            outline = o; width = worldWidth; sr = o.source;
            Update();
        }

        private void Update()
        {
            if (outline == null || sr == null || sr.sprite == null) return;
            Vector3 ls = transform.lossyScale;
            float scale = Mathf.Max(0.0001f, (Mathf.Abs(ls.x) + Mathf.Abs(ls.y)) * 0.5f);
            float px = width / scale * sr.sprite.pixelsPerUnit;   // world width -> this sprite's pixels
            outline.thicknessPixels = Mathf.Clamp(px * 0.7f, 0.5f, 400f);
            outline.flameThicknessPixels = px;
            outline.flameSwayPixels = px * 0.5f;
            outline.flameRisePixels = px * 0.6f;
        }
    }

    /// <summary>Keeps a glow sprite in step with its source's current frame.</summary>
    private class Follower : MonoBehaviour
    {
        private SpriteRenderer source, glow;
        private Dictionary<Sprite, Sprite> lookup;
        private Color tint;
        public float Strength = 1f;

        public void Init(SpriteRenderer src, SpriteRenderer g, Dictionary<Sprite, Sprite> m, Color t)
        {
            source = src; glow = g; lookup = m; tint = t;
            LateUpdate();
        }

        private void LateUpdate()
        {
            if (source == null) { Destroy(gameObject); return; }
            Sprite g = null;
            bool show = source.enabled && source.sprite != null && lookup.TryGetValue(source.sprite, out g);
            glow.enabled = show;
            if (!show) return;
            glow.sprite = g;
            glow.flipX = source.flipX;
            glow.flipY = source.flipY;
            Color c = tint; c.a *= source.color.a * Strength;
            glow.color = c;
        }
    }
}
