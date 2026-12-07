using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Full-screen "NEW SKIN UNLOCKED" popup: the player sprite shown in the unlocked colour variant, its name, and a hint
/// to change it at the lobby Skin Pod. Built in code on its own overlay canvas (nothing to set up in a scene).
/// Shown by the Release cutscene after the final boss; run <see cref="Show"/> as a coroutine, it ends when the player
/// presses a key / clicks (or after <c>autoContinueSeconds</c>) and the popup has faded out.
/// </summary>
public static class SkinUnlockPopup
{
    const float FadeIn = 0.5f;
    const float FadeOut = 0.35f;
    const float MinShowSeconds = 1.2f;     // ignore input briefly so a skip-click doesn't dismiss it instantly
    const float AutoContinueSeconds = 10f;

    /// <param name="variant">The unlocked variant.</param>
    /// <param name="previewSprite">Player sprite to show (e.g. the first Idle frame). Optional.</param>
    /// <param name="hueShader">"Custom/Sprite Hue Shift (UI)", to recolour the preview. Optional (preview shows original colours without it).</param>
    /// <param name="font">Font for the text. Optional.</param>
    /// <param name="parent">Object to build the popup under (destroyed with it).</param>
    public static IEnumerator Show(PlayerColorVariants.Variant variant, Sprite previewSprite, Shader hueShader,
                                   TMP_FontAsset font, Transform parent)
    {
        if (variant == null) yield break;

        // ---- build
        var canvasGo = new GameObject("SkinUnlockPopup", typeof(RectTransform), typeof(Canvas),
                                      typeof(CanvasScaler), typeof(CanvasGroup));
        canvasGo.transform.SetParent(parent, false);
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var group = canvasGo.GetComponent<CanvasGroup>();
        group.alpha = 0f;

        Image backdrop = NewImage("Backdrop", canvasGo.transform, new Color(0.02f, 0.03f, 0.06f, 0.92f));
        Stretch(backdrop.rectTransform);

        Color accent = variant.armor.recolor ? variant.armor.color
                     : variant.glow.recolor ? variant.glow.color
                     : new Color(0.35f, 0.85f, 1f);

        TMP_Text title = NewText("Title", canvasGo.transform, "NEW SKIN UNLOCKED", 64, FontStyles.Bold, font,
                                 new Vector2(0f, 330f), new Vector2(1600f, 100f));
        title.color = new Color(1f, 0.85f, 0.4f);
        title.characterSpacing = 8f;

        // Soft glow disc behind the preview, in the variant's colour.
        Image glow = NewImage("Glow", canvasGo.transform, new Color(accent.r, accent.g, accent.b, 0.45f));
        Sprite glowSprite = RadialSprite();
        glow.sprite = glowSprite;
        glow.rectTransform.anchoredPosition = new Vector2(0f, 40f);
        glow.rectTransform.sizeDelta = new Vector2(560f, 560f);

        Image preview = null;
        Material previewMaterial = null;
        if (previewSprite != null)
        {
            preview = NewImage("Preview", canvasGo.transform, Color.white);
            preview.sprite = previewSprite;
            preview.preserveAspect = true;
            RectTransform pr = preview.rectTransform;
            pr.anchoredPosition = new Vector2(0f, 40f);
            float scale = 380f / Mathf.Max(previewSprite.rect.width, previewSprite.rect.height);
            pr.sizeDelta = previewSprite.rect.size * scale;
            if (hueShader != null)
            {
                previewMaterial = new Material(hueShader) { name = "SkinUnlockPreview" };
                PlayerColorVariants.ApplyTo(previewMaterial, variant);
                preview.material = previewMaterial;
            }
        }

        TMP_Text nameText = NewText("Name", canvasGo.transform, variant.displayName.ToUpperInvariant(), 60, FontStyles.Bold,
                                    font, new Vector2(0f, -230f), new Vector2(1600f, 90f));
        nameText.color = Color.Lerp(accent, Color.white, 0.25f);

        NewText("Hint", canvasGo.transform, "Change your skin at the Skin Pod in the lobby.", 30, FontStyles.Normal, font,
                new Vector2(0f, -305f), new Vector2(1600f, 60f)).color = new Color(0.8f, 0.86f, 0.92f);

        TMP_Text cont = NewText("Continue", canvasGo.transform, "Press any key to continue", 24, FontStyles.Normal, font,
                                new Vector2(0f, -430f), new Vector2(1600f, 50f));

        // ---- animate in
        for (float t = 0f; t < FadeIn; t += Time.unscaledDeltaTime)
        {
            float k = t / FadeIn;
            group.alpha = k;
            if (preview != null) preview.rectTransform.localScale = Vector3.one * Mathf.Lerp(0.75f, 1f, 1f - (1f - k) * (1f - k));
            yield return null;
        }
        group.alpha = 1f;
        if (preview != null) preview.rectTransform.localScale = Vector3.one;

        // ---- wait for input (or time out)
        float shown = 0f;
        while (shown < AutoContinueSeconds)
        {
            shown += Time.unscaledDeltaTime;
            float pulse = 0.5f + 0.5f * Mathf.Sin(shown * 3f);
            cont.alpha = shown < MinShowSeconds ? 0f : Mathf.Lerp(0.35f, 1f, pulse);
            glow.rectTransform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(shown * 2f));

            if (shown >= MinShowSeconds && AnyInput()) break;
            yield return null;
        }

        // ---- animate out
        for (float t = 0f; t < FadeOut; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / FadeOut;
            yield return null;
        }

        Object.Destroy(canvasGo);
        if (previewMaterial != null) Object.Destroy(previewMaterial);
        Object.Destroy(glowSprite.texture);
        Object.Destroy(glowSprite);
    }

    /// <summary>White disc that fades to transparent at the edge.</summary>
    static Sprite RadialSprite()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float r = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float d = Mathf.Sqrt((x - r) * (x - r) + (y - r) * (y - r)) / r;
            float a = Mathf.Clamp01(1f - d);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    static bool AnyInput()
    {
        Keyboard k = Keyboard.current;
        Mouse m = Mouse.current;
        Gamepad g = Gamepad.current;
        return (k != null && k.anyKey.wasPressedThisFrame) ||
               (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame)) ||
               (g != null && (g.buttonSouth.wasPressedThisFrame || g.startButton.wasPressedThisFrame));
    }

    static Image NewImage(string name, Transform parent, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    static TMP_Text NewText(string name, Transform parent, string text, float size, FontStyles style, TMP_FontAsset font,
                            Vector2 position, Vector2 boxSize)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = Color.white;
        tmp.raycastTarget = false;
        RectTransform rt = tmp.rectTransform;
        rt.anchoredPosition = position;
        rt.sizeDelta = boxSize;
        return tmp;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
