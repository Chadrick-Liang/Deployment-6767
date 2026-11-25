using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows an ability cooldown as a radial pie that fills up.
/// When ready: the pie hides, the slot pops and flashes bright,
/// and the icon returns to full brightness.
/// Source = any component on the Player implementing IAbilityCooldown.
/// </summary>
public class AbilityCooldownUI : MonoBehaviour
{
    [Header("Source")]
    [Tooltip("Component implementing IAbilityCooldown (e.g. PlayerMovement). If empty, found on the Player by type name below.")]
    [SerializeField] private MonoBehaviour cooldownSource;
    [Tooltip("Used when Cooldown Source is empty: class name on the Player, e.g. PlayerMovement.")]
    [SerializeField] private string sourceTypeName = "PlayerMovement";

    [Header("Visuals")]
    [SerializeField] private Image pieFill;
    [SerializeField] private Image flashImage;
    [SerializeField] private SpriteRenderer iconSprite;
    [SerializeField] private Image iconImage;
    [SerializeField] private Transform popTarget;

    [Header("Colors")]
    [SerializeField] private Color pieColor = Color.white;
    [SerializeField] private Color iconDimColor = new Color(0.3f, 0.3f, 0.3f, 1f);
    [SerializeField] private Color iconReadyColor = Color.white;
    [SerializeField] private Color flashColor = new Color(1f, 1f, 0.9f, 0.6f);

    [Header("Ready Flash")]
    [SerializeField] private float flashDuration = 0.4f;
    [SerializeField] private float popScale = 1.12f;
    [Tooltip("Gentle glow pulse while ready. 0 = off.")]
    [SerializeField, Range(0f, 0.5f)] private float readyPulseAlpha = 0f;
    [SerializeField] private float readyPulseSpeed = 3f;

    [Header("Charges (e.g. Dash Chain)")]
    [Tooltip("Pips are created here at runtime, one per charge. Hidden when there is only 1 charge.")]
    [SerializeField] private RectTransform pipContainer;
    [SerializeField] private Sprite pipSprite;
    [SerializeField] private Vector2 pipSize = new Vector2(22f, 8f);
    [SerializeField] private float pipSpacing = 6f;
    [SerializeField] private Color pipOnColor = new Color(0.45f, 0.9f, 1f, 1f);
    [SerializeField] private Color pipOffColor = new Color(0.12f, 0.12f, 0.16f, 0.85f);
    [Tooltip("Small icon pop each time a charge is used (no flash).")]
    [SerializeField] private float usePopScale = 1.06f;
    [SerializeField] private float usePopDuration = 0.15f;

    private IAbilityCooldown source;
    private IAbilityCharges charges;
    private readonly System.Collections.Generic.List<Image> pips = new System.Collections.Generic.List<Image>();
    private int lastRemaining = -1;
    private float popTimer = -1f;
    private float popPeak = 1f;
    private float popDuration = 0.4f;
    private bool wasReady;
    private bool initialized;
    private float flashTimer = -1f;
    private Vector3 popBaseScale = Vector3.one;

    private void Awake()
    {
        if (popTarget != null) popBaseScale = popTarget.localScale;

        if (pieFill != null)
        {
            pieFill.type = Image.Type.Filled;
            pieFill.fillMethod = Image.FillMethod.Radial360;
            pieFill.fillOrigin = (int)Image.Origin360.Top;
            pieFill.fillClockwise = true;
            pieFill.color = pieColor;
            pieFill.raycastTarget = false;
        }
        if (flashImage != null)
        {
            flashImage.raycastTarget = false;
            SetFlashAlpha(0f);
        }
    }

    private void ResolveSource()
    {
        source = cooldownSource as IAbilityCooldown;
        charges = cooldownSource as IAbilityCharges;
        if (source != null) return;

        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        foreach (var mb in player.GetComponentsInChildren<MonoBehaviour>())
        {
            var cd = mb as IAbilityCooldown;
            if (cd == null) continue;
            if (string.IsNullOrEmpty(sourceTypeName) || mb.GetType().Name == sourceTypeName)
            {
                source = cd;
                charges = mb as IAbilityCharges;
                return;
            }
        }
    }

    private void Update()
    {
        if (source == null || (source is Object && (Object)source == null))
        {
            ResolveSource();
            if (source == null) { ShowIdle(); return; }
        }

        bool ready = source.IsAbilityReady;
        float progress = Mathf.Clamp01(source.CooldownProgress);

        // No flash on the first frame (dash is ready at game start).
        if (!initialized) { initialized = true; wasReady = ready; }
        else if (ready && !wasReady)
        {
            // Read the size fresh each time so the pop never uses a stale scale.
            flashTimer = 0f;
            StartPop(popScale, flashDuration);
        }
        wasReady = ready;

        if (pieFill != null && iconImage != null && pieFill.sprite != iconImage.sprite)
        {
            pieFill.sprite = iconImage.sprite;
            pieFill.preserveAspect = iconImage.preserveAspect;
        }

        if (pieFill != null)
        {
            pieFill.enabled = !ready;
            pieFill.fillAmount = progress;
        }

        Color iconColor = ready ? iconReadyColor : iconDimColor;
        if (iconSprite != null) iconSprite.color = iconColor;
        if (iconImage != null) iconImage.color = iconColor;

        UpdateCharges();
        AnimateFlash(ready);
        AnimatePop();
    }

    private void UpdateCharges()
    {
        if (pipContainer == null) return;
        int max = charges != null ? charges.MaxCharges : 1;
        int remaining = charges != null ? charges.ChargesRemaining : 0;

        bool show = max > 1;
        if (pipContainer.gameObject.activeSelf != show) pipContainer.gameObject.SetActive(show);
        if (!show) { lastRemaining = remaining; return; }

        if (pips.Count != max) BuildPips(max);

        for (int i = 0; i < pips.Count; i++)
            pips[i].color = i < remaining ? pipOnColor : pipOffColor;

        // A charge was spent but some are left: small pop so the player feels it.
        if (lastRemaining >= 0 && remaining < lastRemaining && remaining > 0)
            StartPop(usePopScale, usePopDuration);
        lastRemaining = remaining;
    }

    private void BuildPips(int count)
    {
        foreach (var pip in pips) if (pip != null) Destroy(pip.gameObject);
        pips.Clear();

        float total = count * pipSize.x + (count - 1) * pipSpacing;
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("Pip" + i, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = pipContainer.gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(pipContainer, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = pipSize;
            rt.anchoredPosition = new Vector2(-total * 0.5f + pipSize.x * 0.5f + i * (pipSize.x + pipSpacing), 0f);
            var img = go.GetComponent<Image>();
            img.sprite = pipSprite;
            img.raycastTarget = false;
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            outline.effectDistance = new Vector2(2f, -2f);
            pips.Add(img);
        }
    }

    private void StartPop(float peak, float duration)
    {
        if (popTarget == null) return;
        // Read the size fresh (only when idle) so the pop never uses a stale scale.
        if (popTimer < 0f) popBaseScale = popTarget.localScale;
        popPeak = peak;
        popDuration = Mathf.Max(0.01f, duration);
        popTimer = 0f;
    }

    private void AnimatePop()
    {
        if (popTimer < 0f || popTarget == null) return;
        popTimer += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(popTimer / popDuration);
        float ease = 1f - (1f - t) * (1f - t);
        popTarget.localScale = popBaseScale * Mathf.Lerp(popPeak, 1f, ease);
        if (t >= 1f) { popTimer = -1f; popTarget.localScale = popBaseScale; }
    }

    // No source yet (e.g. special attack not converted): just show as ready, no pulse.
    private void ShowIdle()
    {
        if (pieFill != null) pieFill.enabled = false;
        if (iconSprite != null) iconSprite.color = iconReadyColor;
        if (iconImage != null) iconImage.color = iconReadyColor;
        SetFlashAlpha(0f);
    }

    private void AnimateFlash(bool ready)
    {
        if (flashTimer >= 0f)
        {
            flashTimer += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(flashTimer / flashDuration);

            SetFlashAlpha(Mathf.Lerp(flashColor.a, 0f, t * t));

            if (t >= 1f) flashTimer = -1f;
            return;
        }

        if (ready && readyPulseAlpha > 0f)
            SetFlashAlpha((Mathf.Sin(Time.unscaledTime * readyPulseSpeed) * 0.5f + 0.5f) * readyPulseAlpha);
        else
            SetFlashAlpha(0f);
    }

    private void SetFlashAlpha(float a)
    {
        if (flashImage == null) return;
        Color c = flashColor;
        c.a = a;
        flashImage.color = c;
        flashImage.enabled = a > 0.001f;
    }

    private void OnDisable()
    {
        if (popTarget != null && popTimer >= 0f) popTarget.localScale = popBaseScale;
        popTimer = -1f;
        flashTimer = -1f;
        SetFlashAlpha(0f);
    }
}
