using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One sprite-based health bar for one or more bosses (the final boss's two hands share one bar).
/// The bar shows their combined health: (sum of current HP) / (sum of max HP).
///
/// Setup (screen-space, e.g. under GameUI/Canvas):
///   HandsHealthBar      [this script + CanvasGroup]
///     Empty             Image, your EMPTY bar sprite (Image Type: Simple)
///     Trail (optional)  Image, the FULL sprite tinted white/yellow, Image Type: Filled, Horizontal, Origin Left
///     Fill              Image, your FULL bar sprite, Image Type: Filled, Horizontal, Origin Left
///
/// The bar stays hidden until a boss's phase starts (FinalBossEncounter switches the boss on and turns its
/// AI on) and fades out once they are all dead. No events need wiring. Works for the hands and the Director.
/// Put a single boss in the list to give each hand its own bar instead.
/// </summary>
[RequireComponent(typeof(CanvasGroup))]
public class BossGroupHealthBar : MonoBehaviour
{
    [Tooltip("The bosses this bar tracks. For phase 2: PlasmaHand and FireHand.")]
    [SerializeField] private List<MobBase> bosses = new List<MobBase>();

    [Header("Images")]
    [Tooltip("Image with the FULL bar sprite. Set its Image Type to Filled (Horizontal).")]
    [SerializeField] private Image fill;
    [Tooltip("Optional. Second Filled image behind 'fill' that drains slowly after a hit.")]
    [SerializeField] private Image trail;

    [Header("Bar area inside the sprite (0 = left edge, 1 = right edge)")]
    [Tooltip("Where the bar starts, i.e. just right of the icon. 0 HP fills up to here, so the icon stays visible. " +
             "= icon width in pixels / sprite width in pixels.")]
    [SerializeField, Range(0f, 1f)] private float fillStart = 0f;
    [Tooltip("Where the bar ends (lower it if the sprite has an end cap or frame on the right).")]
    [SerializeField, Range(0f, 1f)] private float fillEnd = 1f;

    [Header("Trail")]
    [SerializeField, Min(0f)] private float trailWait = 0.4f;
    [Tooltip("Bar fractions per second.")]
    [SerializeField, Min(0f)] private float trailSpeed = 0.6f;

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
    // Max HP remembered per boss (same order as 'bosses'), so a boss destroyed after dying still counts as 0 HP.
    private readonly List<int> cachedMax = new List<int>();
    private bool shown;
    private bool finished;
    private float lastFraction = -1f;
    private float trailFraction = 1f;   // the trail's health fraction (0..1), mapped onto the sprite like the fill
    private float trailTimer;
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
        trailFraction = 1f;
        if (fill != null) fill.fillAmount = ToFillAmount(1f);
        if (trail != null) trail.fillAmount = ToFillAmount(1f);
    }

    private void Update()
    {
        if (!shown)
        {
            // Wait for the encounter to start this boss's phase. Before that its HP may not be set up yet.
            if (!AnyBossEngaged()) return;
            shown = true;
        }

        float fraction = ReadFraction();
        if (!Mathf.Approximately(fraction, lastFraction))
        {
            if (fraction < lastFraction) trailTimer = trailWait;   // took damage: hold the trail briefly
            lastFraction = fraction;
            if (fill != null) fill.fillAmount = ToFillAmount(fraction);
        }

        UpdateTrail(fraction);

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
                cachedMax[i] = boss.Max;              // picks up the loop health multiplier too

            max += cachedMax[i];
            if (boss != null && !boss.IsDead && cachedMax[i] > 0)
                current += Mathf.Max(0, boss.Current);
        }
        return max > 0 ? Mathf.Clamp01((float)current / max) : 1f;
    }

    // In the scene AND its AI switched on. The Director is in the scene from the start (he only retracts),
    // so being active isn't enough; FinalBossEncounter turns ToggleAI on when the boss's phase begins.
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

    // The boss died: the bar jolts and greys out (it may stay on screen, dimmed, while the other hand fights).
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

    private void UpdateTrail(float fraction)
    {
        if (trail == null) return;

        if (trailFraction < fraction)                    // healed: no trail
        {
            trailFraction = fraction;
        }
        else if (trailTimer > 0f)
        {
            trailTimer -= Time.deltaTime;
        }
        else
        {
            trailFraction = Mathf.MoveTowards(trailFraction, fraction, trailSpeed * Time.deltaTime);
        }

        trail.fillAmount = ToFillAmount(trailFraction);
    }

    /// <summary>Maps health (0..1) onto the bar area of the sprite, skipping the icon on the left.</summary>
    private float ToFillAmount(float healthFraction) =>
        Mathf.Lerp(fillStart, Mathf.Max(fillStart, fillEnd), healthFraction);

    private void OnValidate()
    {
        if (fill != null && fill.type != Image.Type.Filled)
            Debug.LogWarning("BossGroupHealthBar: set the Fill image's Image Type to 'Filled' or it won't drain.", this);
        if (trail != null && trail.type != Image.Type.Filled)
            Debug.LogWarning("BossGroupHealthBar: set the Trail image's Image Type to 'Filled'.", this);
    }
}
