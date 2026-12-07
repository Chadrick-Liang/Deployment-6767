using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player's colour variants (skins), which ones are unlocked, and which one is selected. Saved in SaveData.
///
/// - Beating the final boss unlocks a random variant the player doesn't own yet (FinalBossVictory); the Release cutscene shows it in a popup.
/// - The lobby Skin Change Pod (SkinChangePod) cycles the selected variant through the unlocked ones.
/// - SpriteHueShift on the player's Body applies the selected variant in every scene.
///
/// To add a variant, add a line to <see cref="All"/>. Ids are what the save file stores: don't rename them once shipped.
/// Colours: only the hue of each colour is used (the art's shading is kept); Saturation / Brightness scale the rest.
/// </summary>
public static class PlayerColorVariants
{
    /// <summary>How one hue band (armor or glow) looks in a variant.</summary>
    public readonly struct BandLook
    {
        public readonly bool recolor;
        public readonly Color color;
        public readonly float saturation;
        public readonly float brightness;

        public BandLook(Color color, float saturation = 1f, float brightness = 1f)
        {
            recolor = true;
            this.color = color;
            this.saturation = saturation;
            this.brightness = brightness;
        }

        /// <summary>Leave the band at its original colour.</summary>
        public static readonly BandLook Original = default;

        /// <summary>Keep the band's original hue but change its saturation / brightness (e.g. grey or white armor).</summary>
        public static BandLook Tone(float bandHueDeg, float saturation, float brightness) =>
            new BandLook(Color.HSVToRGB(bandHueDeg / 360f, 1f, 1f), saturation, brightness);
    }

    public sealed class Variant
    {
        public readonly string id;
        public readonly string displayName;
        public readonly BandLook armor;
        public readonly BandLook glow;

        public Variant(string id, string displayName, BandLook armor, BandLook glow)
        {
            this.id = id;
            this.displayName = displayName;
            this.armor = armor;
            this.glow = glow;
        }
    }

    public const string DefaultId = "default";
    const float ArmorHue = 222f; // matches SpriteHueShift's default Armor band

    /// <summary>Every variant, in the order the Skin Change Pod cycles them. The first is the original look, always owned.</summary>
    public static readonly IReadOnlyList<Variant> All = new[]
    {
        new Variant(DefaultId,  "Default", BandLook.Original, BandLook.Original),
        new Variant("crimson",  "Crimson",   new BandLook(new Color(0.90f, 0.12f, 0.18f)), new BandLook(new Color(1f, 0.55f, 0.15f))),
        new Variant("emerald",  "Emerald",   new BandLook(new Color(0.10f, 0.75f, 0.35f)), new BandLook(new Color(0.60f, 1f, 0.30f))),
        new Variant("violet",   "Violet",    new BandLook(new Color(0.55f, 0.20f, 0.95f)), new BandLook(new Color(1f, 0.40f, 0.85f))),
        new Variant("gold",     "Gold",      new BandLook(new Color(1f, 0.75f, 0.10f), 0.9f), new BandLook(new Color(1f, 0.95f, 0.50f))),
        new Variant("tangerine","Tangerine", new BandLook(new Color(1f, 0.45f, 0.05f)), BandLook.Original),
        new Variant("rose",     "Rose",      new BandLook(new Color(1f, 0.30f, 0.60f)), new BandLook(new Color(1f, 0.75f, 0.90f), 0.6f)),
        new Variant("toxic",    "Toxic",     new BandLook(new Color(0.45f, 0.90f, 0.10f)), new BandLook(new Color(0.85f, 0.20f, 1f))),
        new Variant("stealth",  "Stealth",   BandLook.Tone(ArmorHue, 0.15f, 0.7f), new BandLook(new Color(1f, 0.15f, 0.15f))),
        new Variant("arctic",   "Arctic",    BandLook.Tone(ArmorHue, 0.2f, 1.25f), BandLook.Original),
    };

    /// <summary>Raised when the selected variant changes (SpriteHueShift re-applies it).</summary>
    public static event Action<Variant> SelectionChanged;

    /// <summary>
    /// Variant just unlocked by beating the final boss, waiting for the Release cutscene's "Skin Unlocked" popup.
    /// Not saved (the unlock itself is); the cutscene clears it once shown.
    /// </summary>
    public static Variant PendingUnlockPopup { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        PendingUnlockPopup = null;
        SelectionChanged = null;
    }

    static SaveData Data => SaveManager.GetOrCreate().Data;

    public static Variant Get(string id)
    {
        foreach (Variant v in All) if (v.id == id) return v;
        return null;
    }

    public static bool IsUnlocked(string id) =>
        id == DefaultId || (Data.unlockedColorVariants != null && Data.unlockedColorVariants.Contains(id));

    /// <summary>Unlocked variants, in <see cref="All"/> order (always starts with the default).</summary>
    public static List<Variant> Unlocked()
    {
        var list = new List<Variant>();
        foreach (Variant v in All) if (IsUnlocked(v.id)) list.Add(v);
        return list;
    }

    /// <summary>The selected variant (falls back to the default if the save names one that's missing or locked).</summary>
    public static Variant Selected
    {
        get
        {
            Variant v = Get(Data.selectedColorVariant);
            return v != null && IsUnlocked(v.id) ? v : All[0];
        }
    }

    /// <summary>Unlocks a random variant the player doesn't own yet and saves. Returns null if all are already unlocked.</summary>
    public static Variant UnlockRandom()
    {
        var locked = new List<Variant>();
        foreach (Variant v in All) if (!IsUnlocked(v.id)) locked.Add(v);
        if (locked.Count == 0) return null;

        Variant pick = locked[UnityEngine.Random.Range(0, locked.Count)];
        Unlock(pick.id);
        return pick;
    }

    public static void Unlock(string id)
    {
        if (Get(id) == null || IsUnlocked(id)) return;
        Data.unlockedColorVariants ??= new List<string>();
        Data.unlockedColorVariants.Add(id);
        SaveManager.Instance.SaveGame();
    }

    /// <summary>Selects an unlocked variant, saves, and recolours the player.</summary>
    public static void Select(string id)
    {
        Variant v = Get(id);
        if (v == null || !IsUnlocked(id)) return;
        Data.selectedColorVariant = id;
        SaveManager.Instance.SaveGame();
        SelectionChanged?.Invoke(v);
    }

    /// <summary>Selects the next (or previous, with step -1) unlocked variant, wrapping around. Returns it.</summary>
    public static Variant Cycle(int step = 1)
    {
        List<Variant> unlocked = Unlocked();
        int i = unlocked.IndexOf(Selected);
        Variant next = unlocked[(i + step % unlocked.Count + unlocked.Count) % unlocked.Count];
        Select(next.id);
        return next;
    }

    /// <summary>Applies a variant's colours to a SpriteHueShift (band hue ranges are left as tuned on the component).</summary>
    public static void ApplyTo(SpriteHueShift target, Variant v)
    {
        if (target == null || v == null) return;
        Set(target.armor, v.armor);
        Set(target.glow, v.glow);
        target.Apply();
    }

    /// <summary>
    /// Applies a variant's colours to a material using a Sprite Hue Shift shader (e.g. the UI preview in the Skin Unlocked
    /// popup). Uses the band hues set on the material, which default to the same values as SpriteHueShift.
    /// </summary>
    public static void ApplyTo(Material target, Variant v)
    {
        if (target == null || v == null) return;
        SetMaterialBand(target, "_Band1", v.armor);
        SetMaterialBand(target, "_Band2", v.glow);
    }

    static void SetMaterialBand(Material m, string prefix, BandLook look)
    {
        float shift = 0f;
        if (look.recolor)
        {
            Color.RGBToHSV(look.color, out float h, out _, out _);
            shift = Mathf.DeltaAngle(m.GetFloat(prefix + "Hue"), h * 360f);
        }
        m.SetFloat(prefix + "Shift", shift);
        m.SetFloat(prefix + "Saturation", look.recolor ? look.saturation : 1f);
        m.SetFloat(prefix + "Brightness", look.recolor ? look.brightness : 1f);
    }

    static void Set(SpriteHueShift.Band band, BandLook look)
    {
        band.recolor = look.recolor;
        if (!look.recolor) return;
        band.accent = look.color;
        band.saturation = look.saturation;
        band.brightness = look.brightness;
    }

    // ---- testing helpers (also used by SkinChangePod's context menu)

    public static void UnlockAll()
    {
        foreach (Variant v in All) Unlock(v.id);
    }

    public static void ResetUnlocks()
    {
        Data.unlockedColorVariants?.Clear();
        Data.selectedColorVariant = DefaultId;
        SaveManager.Instance.SaveGame();
        SelectionChanged?.Invoke(All[0]);
    }
}
