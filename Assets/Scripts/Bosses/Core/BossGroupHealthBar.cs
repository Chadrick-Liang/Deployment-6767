using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A sprite health bar for one or more bosses, showing their combined health
/// (sum of current HP / sum of max HP).
///
/// Setup (screen-space, e.g. under GameUI/Canvas):
///   HandsHealthBar      [this script + CanvasGroup]
///     Empty             Image, the EMPTY bar sprite (Image Type: Simple)
///     Fill              Image, the FULL bar sprite, Image Type: Filled, Horizontal, Origin Left
///
/// The bar stays hidden until one of its bosses is active with its AI on, and fades out once all are dead.
/// No events need wiring. Put a single boss in the list to give each boss its own bar.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class BossGroupHealthBar : MonoBehaviour
{
    [Tooltip("The bosses this bar tracks. For phase 2: PlasmaHand and FireHand.")]
    [SerializeField] private List<MobBase> bosses = new List<MobBase>();

    [Header("Images")]
    [Tooltip("Image with the FULL bar sprite. Set its Image Type to Filled (Horizontal).")]
    [SerializeField] private Image fill;

    [Header("Bar area inside the sprite (0 = left edge, 1 = right edge)")]
    [Tooltip("Where the bar starts, i.e. just right of the icon. 0 HP fills up to here, so the icon stays visible. " +
             "= icon width in pixels / sprite width in pixels.")]
    [SerializeField, Range(0f, 1f)] private float fillStart = 0f;
    [Tooltip("Where the bar ends (lower it if the sprite has an end cap or frame on the right).")]
    [SerializeField, Range(0f, 1f)] private float fillEnd = 1f;

    [Header("Show / hide")]
    [SerializeField, Min(0.01f)] private float fadeTime = 0.35f;
    [Tooltip("How long the empty bar stays on screen after the last boss dies.")]
    [SerializeField, Min(0f)] private float hideDelay = 0.8f;

    [Header("Dim instead of hiding")]
    [Tooltip("While any of these is still alive, a finished bar stays on screen dimmed (e.g. each hand's bar " +
             "lists the other hand). Empty = hide as soon as this bar's bosses are dead.")]
    [SerializeField] private List<MobBase> keepShownWhileAlive = new List<MobBase>();
    [SerializeField, Range(0f, 1f)] private float dimmedAlpha = 0.4f;
    [Tooltip("Multiplied into every image of the bar when it dims (greys it out).")]
    [SerializeField] private Color dimmedTint = new Color(0.45f, 0.45f, 0.5f, 1f);
    [Tooltip("The bar shakes this many pixels for a moment when its boss dies.")]
    [SerializeField, Min(0f)] private float deathShakePixels = 14f;

    private CanvasGroup group;
    // Last known max HP per boss (same order as 'bosses'), so a destroyed boss still counts toward the total.
    private readonly List<int> cachedMax = new List<int>();
    private bool shown;
    private bool finished;
    private float lastFraction = -1f;
    private float hideTimer;
    private bool dimmed;
    private float shakeTimer;
    private RectTransform rect;
    private Vector2 restPos;

    private void Awake()
    {
        group = GetComponent<CanvasGroup>();
        rect = transform as RectTransform;
        if (rect != null) restPos = rect.anchoredPosition;
        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        foreach (MobBase _ in bosses) cachedMax.Add(0);
        if (fill != null) fill.fillAmount = ToFillAmount(1f);
    }

    private void Update()
    {
        if (!shown)
        {
            // Wait until a boss is engaged; before that its HP may not be set up.
            if (!AnyBossEngaged()) return;
            shown = true;
        }

        float fraction = ReadFraction();
        if (!Mathf.Approximately(fraction, lastFraction))
        {
            lastFraction = fraction;
            if (fill != null) fill.fillAmount = ToFillAmount(fraction);
        }

        if (!finished && AllBossesDead())
        {
            finished = true;
            hideTimer = hideDelay;
        }

        float targetAlpha = 1f;
        if (finished)
        {
            if (!dimmed) { Dim(); dimmed = true; }
            hideTimer -= Time.deltaTime;
            if (hideTimer <= 0f) targetAlpha = AnyKeeperAlive() ? dimmedAlpha : 0f;
        }
        group.alpha = Mathf.MoveTowards(group.alpha, targetAlpha, Time.deltaTime / fadeTime);

        if (rect != null && shakeTimer > 0f)
        {
            shakeTimer -= Time.unscaledDeltaTime;
            float a = deathShakePixels * Mathf.Clamp01(shakeTimer / 0.35f);
            rect.anchoredPosition = restPos + new Vector2(Random.Range(-a, a), Random.Range(-a, a) * 0.5f);
            if (shakeTimer <= 0f) rect.anchoredPosition = restPos;
        }

        if (finished && group.alpha <= 0f) enabled = false;
    }

    // ---------------------------------------------------------------- health

    private float ReadFraction()
    {
        int current = 0, max = 0;
        for (int i = 0; i < bosses.Count; i++)
        {
            MobBase boss = bosses[i];
            if (boss != null && boss.gameObject.activeInHierarchy && boss.Max > 0)
                cachedMax[i] = boss.Max;              // includes the loop health multiplier

            max += cachedMax[i];
            if (boss != null && !boss.IsDead && cachedMax[i] > 0)
                current += Mathf.Max(0, boss.Current);
        }
        return max > 0 ? Mathf.Clamp01((float)current / max) : 1f;
    }

    // Active AND its AI on. Some bosses (the Director) are active from the start, so being active
    // isn't enough; FinalBossEncounter turns ToggleAI on when the boss's phase begins.
    private bool AnyBossEngaged()
    {
        foreach (MobBase boss in bosses)
            if (boss != null && boss.gameObject.activeInHierarchy && boss.ToggleAI) return true;
        return false;
    }

    private bool AllBossesDead()
    {
        foreach (MobBase boss in bosses)
            if (boss != null && !boss.IsDead) return false;
        return true;
    }

    // ---------------------------------------------------------------- visuals

    // All bosses dead: the bar shakes, and greys out if it has Keep Shown While Alive bosses.
    private void Dim()
    {
        shakeTimer = deathShakePixels > 0f ? 0.35f : 0f;
        if (keepShownWhileAlive.Count == 0) return;
        foreach (Image img in GetComponentsInChildren<Image>(true)) img.color *= dimmedTint;
    }

    private bool AnyKeeperAlive()
    {
        foreach (MobBase m in keepShownWhileAlive)
            if (m != null && !m.IsDead) return true;
        return false;
    }

    /// <summary>Maps health (0..1) onto the bar area of the sprite, skipping the icon on the left.</summary>
    private float ToFillAmount(float healthFraction) =>
        Mathf.Lerp(fillStart, Mathf.Max(fillStart, fillEnd), healthFraction);

    private void OnValidate()
    {
        if (fill != null && fill.type != Image.Type.Filled)
            Debug.LogWarning("BossGroupHealthBar: set the Fill image's Image Type to 'Filled' or it won't drain.", this);
    }
}
