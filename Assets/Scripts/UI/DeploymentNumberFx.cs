using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

/// <summary>
/// The "deployment number ticks over" effect, shared by the Ending cutscene title and the round banner
/// above the player's head (works on both TextMeshProUGUI and world-space TextMeshPro).
///
/// Same language as the final boss phase 2 -> 3 "signal hijack" (GlitchOverlay), scaled down to the text:
///   - red / cyan colour-split copies of the text jumping around behind it
///   - each line torn sideways by a different amount
///   - short red / cyan / white bars streaking across the text
///   - the text and its glow flicker
/// Everything moves horizontally only, so nothing ever sits above / below the real text.
/// The old number is shown until half-way, the new one after (no flipping back); it then settles with a
/// short white flash and a glow pulse. The Ending cutscene and the round banner use exactly this.
/// </summary>
public static class DeploymentNumberFx
{
    private static readonly Color GlitchRed = new Color(1f, 0.1f, 0.16f, 1f);
    private static readonly Color GlitchCyan = new Color(0.2f, 0.95f, 1f, 1f);
    private static readonly Color GlitchWhite = new Color(1f, 0.9f, 0.92f, 1f);

    private static readonly int GlowPowerId = Shader.PropertyToID("_GlowPower");
    private static readonly int GlowOuterId = Shader.PropertyToID("_GlowOuter");

    private static Sprite whiteSprite;

    /// <param name="text">The text to animate.</param>
    /// <param name="format">Builds the full text from a number string, e.g. n => $"DEPLOYMENT\n{n}".</param>
    /// <param name="from">Number currently shown.</param>
    /// <param name="to">Number to change to.</param>
    /// <param name="baseColor">Normal text colour.</param>
    /// <param name="glitchDuration">How long the glitch lasts. The number swaps half-way through.</param>
    /// <param name="settleDuration">White flash / glow pulse after the glitch.</param>
    public static IEnumerator Change(TMP_Text text, Func<string, string> format, int from, int to, Color baseColor,
                                     float glitchDuration = 0.7f, float settleDuration = 0.4f)
    {
        if (text == null) yield break;

        string oldText = format(from.ToString());
        string newText = format(to.ToString());

        // Glow (only if the material has it).
        Material mat = text.fontMaterial;   // per-text instance, safe to tweak
        bool hasGlow = mat != null && mat.HasProperty(GlowPowerId) && mat.IsKeywordEnabled("GLOW_ON");
        float glowPower = hasGlow ? mat.GetFloat(GlowPowerId) : 0f;
        float glowOuter = hasGlow && mat.HasProperty(GlowOuterId) ? mat.GetFloat(GlowOuterId) : 0f;

        text.text = oldText;
        text.ForceMeshUpdate();
        Bounds bounds = text.textBounds;   // local space of the text
        float h = Mathf.Max(0.0001f, bounds.size.y);
        float w = Mathf.Max(0.0001f, bounds.size.x);

        TMP_Text red = CreateGhost(text, GlitchRed);
        TMP_Text cyan = CreateGhost(text, GlitchCyan);
        var bars = new List<KeyValuePair<GameObject, float>>();
        float[] lineOffsets = new float[8];

        float t = 0f, nextTick = 0f;
        while (t < glitchDuration)
        {
            float k = t / glitchDuration;
            // Ramps up to full strength at the swap, then dies down.
            float intensity = k < 0.5f ? Mathf.Lerp(0.35f, 1f, k / 0.5f) : Mathf.Lerp(1f, 0.3f, (k - 0.5f) / 0.5f);

            if (t >= nextTick)
            {
                nextTick += Random.Range(0.03f, 0.07f);

                // Old number before the half-way point, new one after.
                string s = k >= 0.5f ? newText : oldText;

                // Tear: each line slides sideways by its own amount.
                float tear = w * 0.05f * intensity;
                float shared = Random.value < 0.5f * intensity ? Random.Range(-1f, 1f) * tear : 0f;
                for (int i = 0; i < lineOffsets.Length; i++)
                    lineOffsets[i] = shared + (Random.value < 0.6f * intensity ? Random.Range(-1f, 1f) * tear : 0f);

                text.text = s;
                text.ForceMeshUpdate();
                Displace(text, lineOffsets, 0f);

                // Colour split: red and cyan copies pulled apart in opposite directions.
                float split = h * 0.07f * intensity;
                float ghostAlpha = Random.Range(0.45f, 0.85f) * intensity * text.alpha;
                float redOff = -split * Random.Range(0.4f, 1.6f);
                float cyanOff = split * Random.Range(0.4f, 1.6f);
                UpdateGhost(red, s, GlitchRed, ghostAlpha, lineOffsets, redOff);
                UpdateGhost(cyan, s, GlitchCyan, ghostAlpha, lineOffsets, cyanOff);

                // Flicker.
                float alpha = text.alpha;
                Color c = Random.value < 0.25f * intensity ? GlitchWhite
                        : Random.value < 0.12f * intensity ? GlitchRed
                        : baseColor;
                c.a = alpha;
                text.color = c;

                if (hasGlow)
                    SetGlow(mat, Random.Range(glowPower, Mathf.Min(1f, glowPower + 0.4f * intensity)), glowOuter);

                // Streaks across the text.
                int count = Random.value < intensity ? Random.Range(1, 4) : 0;
                for (int i = 0; i < count; i++)
                    bars.Add(new KeyValuePair<GameObject, float>(CreateBar(text, bounds, intensity), t + Random.Range(0.05f, 0.12f)));
            }

            for (int i = bars.Count - 1; i >= 0; i--)
            {
                if (t < bars[i].Value) continue;
                if (bars[i].Key != null) UnityEngine.Object.Destroy(bars[i].Key);
                bars.RemoveAt(i);
            }

            t += Time.deltaTime;
            yield return null;
        }

        // ---- Clean up and settle on the new number
        foreach (var bar in bars)
            if (bar.Key != null) UnityEngine.Object.Destroy(bar.Key);
        if (red != null) UnityEngine.Object.Destroy(red.gameObject);
        if (cyan != null) UnityEngine.Object.Destroy(cyan.gameObject);

        text.text = newText;
        text.ForceMeshUpdate();   // drops the displaced vertices

        t = 0f;
        while (t < settleDuration)
        {
            float k = Mathf.Clamp01(t / settleDuration);
            float ease = 1f - (1f - k) * (1f - k);
            Color c = Color.Lerp(Color.white, baseColor, ease);
            c.a = text.alpha;
            text.color = c;
            if (hasGlow)
                SetGlow(mat, Mathf.Lerp(1f, glowPower, ease), Mathf.Lerp(Mathf.Min(1f, glowOuter + 0.3f), glowOuter, ease));
            t += Time.deltaTime;
            yield return null;
        }

        Color end = baseColor;
        end.a = text.alpha;
        text.color = end;
        if (hasGlow) SetGlow(mat, glowPower, glowOuter);
    }

    // ------------------------------------------------------------ ghosts (colour split)

    private static TMP_Text CreateGhost(TMP_Text source, Color color)
    {
        bool ui = source is TextMeshProUGUI;
        var go = new GameObject(ui ? "GlitchGhost" : "GlitchGhost", typeof(RectTransform));
        TMP_Text ghost;

        if (ui)
        {
            // Sibling just before the source, so it draws behind it.
            var srcRt = source.rectTransform;
            var rt = (RectTransform)go.transform;
            rt.SetParent(srcRt.parent, false);
            rt.SetSiblingIndex(srcRt.GetSiblingIndex());
            rt.anchorMin = srcRt.anchorMin;
            rt.anchorMax = srcRt.anchorMax;
            rt.pivot = srcRt.pivot;
            rt.anchoredPosition = srcRt.anchoredPosition;
            rt.sizeDelta = srcRt.sizeDelta;
            rt.localRotation = srcRt.localRotation;
            rt.localScale = srcRt.localScale;
            ghost = go.AddComponent<TextMeshProUGUI>();
            ghost.raycastTarget = false;
        }
        else
        {
            // Child of the source (follows it), sorted just behind it.
            var rt = (RectTransform)go.transform;
            rt.SetParent(source.transform, false);
            // Anchor on the parent's pivot so the copy sits exactly on the source
            // (the default centre anchor would push it up by half the rect height).
            rt.anchorMin = rt.anchorMax = source.rectTransform.pivot;
            rt.pivot = source.rectTransform.pivot;
            rt.sizeDelta = source.rectTransform.sizeDelta;
            rt.anchoredPosition = Vector2.zero;
            var tmp = go.AddComponent<TextMeshPro>();
            var srcRenderer = source.GetComponent<MeshRenderer>();
            var renderer = tmp.GetComponent<MeshRenderer>();
            if (srcRenderer != null)
            {
                renderer.sortingLayerID = srcRenderer.sortingLayerID;
                renderer.sortingOrder = srcRenderer.sortingOrder - 1;
            }
            ghost = tmp;
        }

        ghost.font = source.font;
        ghost.fontSharedMaterial = source.font != null ? source.font.material : source.fontSharedMaterial;   // no glow on the copies
        ghost.fontSize = source.fontSize;
        ghost.enableAutoSizing = source.enableAutoSizing;
        ghost.fontSizeMin = source.fontSizeMin;
        ghost.fontSizeMax = source.fontSizeMax;
        ghost.fontStyle = source.fontStyle;
        ghost.alignment = source.alignment;
        ghost.richText = source.richText;
        ghost.textWrappingMode = source.textWrappingMode;
        ghost.characterSpacing = source.characterSpacing;
        ghost.lineSpacing = source.lineSpacing;
        ghost.margin = source.margin;
        Color c = color;
        c.a = 0f;
        ghost.color = c;
        ghost.text = source.text;
        return ghost;
    }

    private static void UpdateGhost(TMP_Text ghost, string s, Color color, float alpha, float[] lineOffsets, float offset)
    {
        if (ghost == null) return;
        ghost.text = s;
        color.a = alpha;
        ghost.color = color;
        ghost.ForceMeshUpdate();
        Displace(ghost, lineOffsets, offset);
    }

    // ------------------------------------------------------------ vertex displacement

    /// <summary>Shifts each line sideways by its own amount (plus a shared offset).</summary>
    private static void Displace(TMP_Text text, float[] lineOffsets, float offset)
    {
        TMP_TextInfo info = text.textInfo;
        if (info == null) return;

        for (int i = 0; i < info.characterCount; i++)
        {
            TMP_CharacterInfo ch = info.characterInfo[i];
            if (!ch.isVisible) continue;

            float dx = offset + (ch.lineNumber < lineOffsets.Length ? lineOffsets[ch.lineNumber] : 0f);

            Vector3[] verts = info.meshInfo[ch.materialReferenceIndex].vertices;
            Vector3 d = new Vector3(dx, 0f, 0f);
            for (int v = 0; v < 4; v++)
                verts[ch.vertexIndex + v] += d;
        }

        text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }

    // ------------------------------------------------------------ streak bars

    private static GameObject CreateBar(TMP_Text text, Bounds bounds, float intensity)
    {
        float w = bounds.size.x, h = bounds.size.y;
        float barW = w * Random.Range(0.3f, 1.25f);
        float barH = h * Random.Range(0.02f, 0.09f) * Mathf.Lerp(0.6f, 1f, intensity);
        Vector3 pos = new Vector3(
            bounds.center.x + Random.Range(-0.35f, 0.35f) * w,
            bounds.center.y + Random.Range(-0.5f, 0.5f) * h,
            0f);
        float r = Random.value;
        Color c = r < 0.2f ? GlitchWhite : r < 0.6f ? GlitchRed : GlitchCyan;
        c.a = Random.Range(0.55f, 0.95f) * text.alpha;

        var go = new GameObject("GlitchBar");
        if (text is TextMeshProUGUI)
        {
            var rt = go.AddComponent<RectTransform>();
            rt.SetParent(text.transform, false);
            rt.sizeDelta = new Vector2(barW, barH);
            rt.localPosition = pos;
            var img = go.AddComponent<Image>();
            img.raycastTarget = false;
            img.color = c;
        }
        else
        {
            go.transform.SetParent(text.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(barW, barH, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = WhiteSprite();
            sr.color = c;
            var src = text.GetComponent<MeshRenderer>();
            if (src != null)
            {
                sr.sortingLayerID = src.sortingLayerID;
                sr.sortingOrder = src.sortingOrder + 1;
            }
        }
        return go;
    }

    /// <summary>1 x 1 world unit white sprite.</summary>
    private static Sprite WhiteSprite()
    {
        if (whiteSprite != null) return whiteSprite;
        Texture2D tex = Texture2D.whiteTexture;
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        return whiteSprite;
    }

    private static void SetGlow(Material mat, float power, float outer)
    {
        mat.SetFloat(GlowPowerId, power);
        if (mat.HasProperty(GlowOuterId)) mat.SetFloat(GlowOuterId, outer);
    }
}
