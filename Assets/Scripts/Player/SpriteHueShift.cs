using System;
using UnityEngine;

/// <summary>
/// Recolours a sprite that uses the "Custom/Sprite Hue Shift (Lit/Unlit)" shaders: pixels whose hue falls in a band
/// are rotated to the band's accent colour, keeping their original shading. Everything else is left alone.
/// Writes a MaterialPropertyBlock, so each instance can be a different variant while sharing one material, and the
/// colours survive material swaps on the same renderer (e.g. the Full Spin unlit body material).
/// Put it on the object with the SpriteRenderer (the player's Body).
/// </summary>
[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
public class SpriteHueShift : MonoBehaviour
{
    [Serializable]
    public class Band
    {
        [Tooltip("Turn this band's recolour on. Off = the band keeps its original colours.")]
        public bool recolor;
        [Tooltip("Colour to turn the band into. Only its hue is used; use Saturation / Brightness to adjust the rest.")]
        public Color accent = Color.red;
        [Range(0f, 2f)] public float saturation = 1f;
        [Range(0f, 2f)] public float brightness = 1f;

        [Header("Which pixels (set once for the art)")]
        [Tooltip("Centre hue of the original colour this band picks out, in degrees.")]
        [Range(0f, 360f)] public float hue;
        [Tooltip("Pixels within +/- this many degrees of Hue are fully recoloured.")]
        [Range(0f, 90f)] public float range;
        [Tooltip("Fade-out width past Range, in degrees, so band edges don't show a hard seam.")]
        [Range(0f, 45f)] public float softness = 6f;

        public Band(float hue, float range) { this.hue = hue; this.range = range; }

        /// <summary>Hue rotation in degrees (-180..180) that takes the band's hue to the accent's hue.</summary>
        public float Shift
        {
            get
            {
                if (!recolor) return 0f;
                Color.RGBToHSV(accent, out float h, out _, out _);
                return Mathf.DeltaAngle(hue, h * 360f);
            }
        }
    }

    static readonly int ShowBandsId = Shader.PropertyToID("_ShowBands");
    static readonly int MinSatId = Shader.PropertyToID("_MinSaturation");
    static readonly int[] HueId = { Shader.PropertyToID("_Band1Hue"), Shader.PropertyToID("_Band2Hue") };
    static readonly int[] RangeId = { Shader.PropertyToID("_Band1Range"), Shader.PropertyToID("_Band2Range") };
    static readonly int[] SoftId = { Shader.PropertyToID("_Band1Softness"), Shader.PropertyToID("_Band2Softness") };
    static readonly int[] ShiftId = { Shader.PropertyToID("_Band1Shift"), Shader.PropertyToID("_Band2Shift") };
    static readonly int[] SatId = { Shader.PropertyToID("_Band1Saturation"), Shader.PropertyToID("_Band2Saturation") };
    static readonly int[] BrightId = { Shader.PropertyToID("_Band1Brightness"), Shader.PropertyToID("_Band2Brightness") };

    [Tooltip("Armor / helmet blue (measured ~205-240 deg in the player art).")]
    public Band armor = new Band(222f, 14f);
    [Tooltip("Visor + slash / ring effects cyan (measured ~175-200 deg in the player art).")]
    public Band glow = new Band(188f, 12f);

    [Tooltip("Pixels less saturated than this (whites, greys) are never recoloured.")]
    [Range(0f, 1f)] public float minSaturation = 0.08f;

    [Tooltip("Debug: draw band 1 (armor) red and band 2 (glow) green to tune Hue / Range.")]
    public bool showBands;

    [Header("Outline")]
    [Tooltip("Optional: shifts this outline's colour along with the Glow band so it matches the variant.")]
    public SpriteOutlineGlow outline;
    [Tooltip("The outline's original (un-shifted) colour. The shifted colour is written to the outline from this.")]
    public Color outlineBaseColor = new Color(0.25f, 0.95f, 1f, 0.85f);

    [Header("Saved skin")]
    [Tooltip("In play mode, use the colour variant the player picked at the lobby Skin Change Pod (overrides Recolor / Accent above). " +
             "Leave on for the player's Body; turn off for anything you colour by hand or from code.")]
    public bool useSavedVariant = true;

    SpriteRenderer sr;
    MaterialPropertyBlock block;

    void OnEnable()
    {
        Apply();
        if (Application.isPlaying && useSavedVariant)
            PlayerColorVariants.SelectionChanged += OnSelectionChanged;
    }

    void OnDisable() => PlayerColorVariants.SelectionChanged -= OnSelectionChanged;

    void Start()
    {
        if (Application.isPlaying && useSavedVariant)
            PlayerColorVariants.ApplyTo(this, PlayerColorVariants.Selected);
    }

    void OnSelectionChanged(PlayerColorVariants.Variant v) => PlayerColorVariants.ApplyTo(this, v);

    void OnValidate() => Apply();

    /// <summary>Recolour the armor and glow bands. Pass null to leave a band at its original colour.</summary>
    public void SetVariant(Color? armorColor, Color? glowColor)
    {
        armor.recolor = armorColor.HasValue;
        if (armorColor.HasValue) armor.accent = armorColor.Value;
        glow.recolor = glowColor.HasValue;
        if (glowColor.HasValue) glow.accent = glowColor.Value;
        Apply();
    }

    public void Apply()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (sr == null) return;
        block ??= new MaterialPropertyBlock();

        sr.GetPropertyBlock(block);
        Write(0, armor);
        Write(1, glow);
        block.SetFloat(MinSatId, minSaturation);
        block.SetFloat(ShowBandsId, showBands ? 1f : 0f);
        sr.SetPropertyBlock(block);

        if (outline != null)
            outline.color = ShiftColor(outlineBaseColor, glow);
    }

    void Write(int i, Band b)
    {
        block.SetFloat(HueId[i], b.hue);
        block.SetFloat(RangeId[i], b.range);
        block.SetFloat(SoftId[i], b.softness);
        block.SetFloat(ShiftId[i], b.Shift);
        block.SetFloat(SatId[i], b.recolor ? b.saturation : 1f);
        block.SetFloat(BrightId[i], b.recolor ? b.brightness : 1f);
    }

    /// <summary>Shifts a colour the same way as the Glow band (like the outline), so effects match the skin.</summary>
    public Color ShiftByGlow(Color c) => ShiftColor(c, glow);

    static Color ShiftColor(Color c, Band b)
    {
        if (!b.recolor) return c;
        Color.RGBToHSV(c, out float h, out float s, out float v);
        h = Mathf.Repeat(h + b.Shift / 360f, 1f);
        Color o = Color.HSVToRGB(h, Mathf.Clamp01(s * b.saturation), Mathf.Clamp01(v * b.brightness));
        o.a = c.a;
        return o;
    }
}
