using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerHealthUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerHealth playerHealth;
    [Tooltip("Red bar (Hud_Lifebar A_2), Image Type = Filled / Horizontal / Left")]
    [SerializeField] private Image healthFill;
    [Tooltip("Pale bar behind the fill (Title A) that drains after a hit")]
    [SerializeField] private Image damageTrail;
    [SerializeField] private TMP_Text healthText;

    [Header("Damage Trail")]
    [SerializeField] private float trailDelay = 0.35f;   // pause before the trail starts draining
    [SerializeField] private float trailSpeed = 1.0f;    // fill amount per second (1 = whole bar)
    [SerializeField] private float healSpeed = 1.5f;     // how fast the red bar refills when healing

    [Header("Hit Flash")]
    [SerializeField] private Color hitFlashColor = Color.white;
    [SerializeField] private float hitFlashTime = 0.08f;

    [Header("Health Boost Effect")]
    [Tooltip("The soft glow behind the bar is created at runtime (a generated 9-sliced sprite), fitted to one section " +
             "of the fill at a time: the current HP for the red pop, the added HP for the yellow pop. " +
             "How far the glow reaches past the section's edges once settled (UI units).")]
    [SerializeField, Min(0f)] private float barGlowPadding = 42f;
    [Tooltip("Glow reach at the start of each pop, as a multiple of the padding; it eases back to 1 while " +
             "fading (like NailGlow.Pulse, but grown outward so a long section doesn't stretch sideways).")]
    [SerializeField, Min(1f)] private float barGlowPopScale = 2f;
    [Tooltip("Pause after the game resumes (skill panel closed) before the effect starts, so the eye is back on the HUD.")]
    [SerializeField, Min(0f)] private float boostStartDelay = 0.35f;
    [SerializeField] private Color boostWarnColor = new Color(1f, 0.22f, 0.18f, 0.95f);
    [SerializeField, Min(0.01f)] private float boostWarnPulseTime = 1f;
    [Tooltip("Seconds the fill takes to shrink to its new ratio after the red pop.")]
    [SerializeField, Min(0.01f)] private float boostShrinkTime = 0.9f;
    [Tooltip("Colour of the newly added slice at the right end of the bar (created at runtime from the Damage Trail).")]
    [SerializeField] private Color newSpaceColor = new Color(1f, 0.84f, 0.22f, 1f);
    [SerializeField] private Color boostGlowColor = new Color(1f, 0.84f, 0.25f, 0.95f);
    [SerializeField, Min(0.01f)] private float boostGlowPulseTime = 1.1f;
    [Tooltip("Seconds the new slice stays yellow before fading back to the normal empty bar.")]
    [SerializeField, Min(0f)] private float newSpaceHold = 1f;
    [SerializeField, Min(0.01f)] private float newSpaceFade = 0.6f;
    [Tooltip("Health Boost: plays when the new space turns yellow (with the yellow glow).")]
    [SerializeField] private AudioClip boostSound;
    [Tooltip("Mixer group for the Health Boost sound (UI).")]
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup boostSoundOutput;

    private Image barGlow;       // created at runtime behind the bar
    private Image newSpaceFill;  // created at runtime from the Damage Trail
    private Coroutine trailRoutine;
    private Coroutine flashRoutine;
    private Coroutine boostRoutine;
    private Color fillBaseColor = Color.white;
    private bool initialised;
    private int initialisedFrame = -1;
    // Updates this many frames after the first one still snap: PlayerHealth sends its real starting HP
    // (e.g. HP carried over from the last stage) in its own Start, which can run after ours.
    private const int SnapFrames = 2;
    private bool boostPending;
    private bool boostDeferred; // boost arrived while the HUD was inactive: play it on enable
    private float boostDeferredFrom;
    private float boostDeferredGain;
    private float boostFromFill;
    private float boostGain;
    private int boostOldMax;
    private float boostTargetFill;
    private static Sprite generatedGlowSprite;
    private float glowEdgeUnits = 1f;
    private readonly Vector3[] fillCorners = new Vector3[4];

    void Start()
    {
        if (healthFill != null) fillBaseColor = healthFill.color;

        // Automatically find the player if not assigned (lets this live in a prefab)
        if (playerHealth == null)
            playerHealth = FindFirstObjectByType<PlayerHealth>();

        if (playerHealth == null)
        {
            Debug.LogError("[PlayerHealthUI] PlayerHealth not found!");
            return;
        }

        playerHealth.MaxHealthBoosted += OnMaxHealthBoosted;
        playerHealth.OnHealthChanged.AddListener(UpdateHealthUI);
        UpdateHealthUI(playerHealth.Current, playerHealth.Max);
    }

    private void UpdateHealthUI(int current, int max)
    {
        float target = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;

        if (healthText != null)
            healthText.text = $"{current} / {max}";

        if (healthFill == null)
            return;

        // First update(s) after the scene loads: snap everything, no animation
        if (!initialised || Time.frameCount - initialisedFrame <= SnapFrames)
        {
            if (!initialised) initialisedFrame = Time.frameCount;
            initialised = true;
            boostPending = false;
            healthFill.fillAmount = target;
            if (damageTrail != null) damageTrail.fillAmount = target;
            return;
        }

        if (trailRoutine != null) StopCoroutine(trailRoutine);

        if (!isActiveAndEnabled)
        {
            // HUD hidden (inactive): coroutines can't run. Snap the bar; a pending boost is
            // replayed from the old fill when the HUD comes back.
            if (boostPending)
            {
                boostPending = false;
                if (!boostDeferred) boostDeferredFrom = healthFill.fillAmount;
                boostDeferred = true;
                boostDeferredGain = max > 0 ? (float)(max - boostOldMax) / max : 0f;
            }
            else
            {
                boostDeferred = false;
            }
            healthFill.fillAmount = target;
            if (damageTrail != null) damageTrail.fillAmount = target;
            boostTargetFill = target;
            return;
        }

        if (boostPending)
        {
            // Health Boost: max HP rose, current HP unchanged. Red pop, slow shrink, then the
            // new space turns yellow with a yellow pop. No hit flash / damage trail.
            boostPending = false;
            StopBoost(snapFill: false);
            float gained = max > 0 ? (float)(max - boostOldMax) / max : 0f;
            boostTargetFill = target;
            boostRoutine = StartCoroutine(BoostSequence(target, gained));
            return;
        }

        // Any other change (e.g. a hit) interrupts the boost effect.
        StopBoost(snapFill: false);

        if (target < healthFill.fillAmount)
        {
            // Took damage: red bar drops instantly, pale trail catches up after a delay
            if (damageTrail != null && damageTrail.fillAmount < healthFill.fillAmount)
                damageTrail.fillAmount = healthFill.fillAmount;
            healthFill.fillAmount = target;
            trailRoutine = StartCoroutine(DrainTrail(target));

            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(HitFlash());
        }
        else
        {
            // Healed: trail jumps ahead, red bar fills up to it
            if (damageTrail != null) damageTrail.fillAmount = target;
            trailRoutine = StartCoroutine(FillUp(target));
        }
    }

    private IEnumerator DrainTrail(float target)
    {
        if (damageTrail == null) yield break;
        yield return new WaitForSecondsRealtime(trailDelay);
        while (damageTrail.fillAmount > target)
        {
            damageTrail.fillAmount = Mathf.MoveTowards(damageTrail.fillAmount, target, trailSpeed * Time.unscaledDeltaTime);
            yield return null;
        }
        trailRoutine = null;
    }

    private IEnumerator FillUp(float target)
    {
        while (healthFill.fillAmount < target)
        {
            healthFill.fillAmount = Mathf.MoveTowards(healthFill.fillAmount, target, healSpeed * Time.unscaledDeltaTime);
            yield return null;
        }
        trailRoutine = null;
    }

    void OnEnable()
    {
        if (!boostDeferred || healthFill == null) return;
        boostDeferred = false;
        healthFill.fillAmount = boostDeferredFrom;
        if (damageTrail != null) damageTrail.fillAmount = boostDeferredFrom;
        boostRoutine = StartCoroutine(BoostSequence(boostTargetFill, boostDeferredGain));
    }

    private void OnMaxHealthBoosted(int oldMax, int newMax)
    {
        if (!initialised) return;
        boostPending = true;
        boostOldMax = oldMax;
    }

    private IEnumerator BoostSequence(float targetFill, float gainedFraction)
    {
        float fromFill = healthFill.fillAmount;
        if (damageTrail != null) damageTrail.fillAmount = fromFill;
        boostFromFill = fromFill;
        boostGain = gainedFraction;

        Image glow = GetBarGlow();
        Image slice = GetNewSpaceFill();

        // Wait until the game is running again (the skill pick panel freezes time with
        // timeScale 0, including between queued picks), then give the eye a moment to land
        // back on the HUD, so the whole effect is seen.
        while (Time.timeScale <= 0f)
            yield return null;

        float delay = 0f;
        while (delay < boostStartDelay)
        {
            if (Time.timeScale > 0f) delay += Time.unscaledDeltaTime;
            yield return null;
        }

        // 1. Red pop.
        float t = 0f;
        while (t < boostWarnPulseTime)
        {
            t += Time.unscaledDeltaTime;
            ApplyGlowPop(glow, boostWarnColor, t / boostWarnPulseTime, 0f, fromFill);
            yield return null;
        }
        HideGlow(glow);

        // 2. Shrink the fill slowly to its new ratio.
        t = 0f;
        while (t < boostShrinkTime)
        {
            t += Time.unscaledDeltaTime;
            float f = Mathf.Lerp(fromFill, targetFill, Mathf.SmoothStep(0f, 1f, t / boostShrinkTime));
            healthFill.fillAmount = f;
            if (damageTrail != null) damageTrail.fillAmount = f;
            yield return null;
        }
        healthFill.fillAmount = targetFill;
        if (damageTrail != null) damageTrail.fillAmount = targetFill;

        // 3. New space turns yellow, with one yellow pop.
        SfxPlayer.Play(boostSound, Vector3.zero, boostSoundOutput);
        if (slice != null)
        {
            slice.fillAmount = Mathf.Clamp01(gainedFraction);
            slice.color = newSpaceColor;
            slice.enabled = true;
        }

        t = 0f;
        while (t < boostGlowPulseTime)
        {
            t += Time.unscaledDeltaTime;
            ApplyGlowPop(glow, boostGlowColor, t / boostGlowPulseTime,
                1f - Mathf.Clamp01(gainedFraction), 1f);
            yield return null;
        }
        HideGlow(glow);

        // Hold the yellow slice, then fade it back to the normal empty bar.
        t = 0f;
        while (t < newSpaceHold)
        {
            t += Time.unscaledDeltaTime;
            yield return null;
        }

        t = 0f;
        while (slice != null && t < newSpaceFade)
        {
            t += Time.unscaledDeltaTime;
            Color c = newSpaceColor;
            c.a *= 1f - Mathf.Clamp01(t / newSpaceFade);
            slice.color = c;
            yield return null;
        }

        if (slice != null) slice.enabled = false;
        boostRoutine = null;
    }

    // Pop around the fill section [from01, to01]: starts at full colour with its reach grown by
    // barGlowPopScale, then eases back to the normal padding while fading out.
    private void ApplyGlowPop(Image glow, Color color, float t01, float from01, float to01)
    {
        if (glow == null) return;
        float t = Mathf.Clamp01(t01);
        float ease = 1f - (1f - t) * (1f - t) * (1f - t);
        PlaceGlow(glow, from01, to01, barGlowPadding * Mathf.Lerp(barGlowPopScale, 1f, ease));
        glow.enabled = true;
        Color c = color;
        c.a *= 1f - t * t; // stays bright for most of the pop, then fades
        glow.color = c;
    }

    // Fits the glow around a horizontal slice of the fill (0 = left end, 1 = right end of a full
    // bar), measured from the fill's actual rect so it lines up with the red/yellow areas.
    private void PlaceGlow(Image glow, float from01, float to01, float padding)
    {
        RectTransform bar = (RectTransform)transform;
        healthFill.rectTransform.GetWorldCorners(fillCorners);
        Vector2 bl = bar.InverseTransformPoint(fillCorners[0]);
        Vector2 tr = bar.InverseTransformPoint(fillCorners[2]);

        float xMin = Mathf.Lerp(bl.x, tr.x, Mathf.Clamp01(Mathf.Min(from01, to01)));
        float xMax = Mathf.Lerp(bl.x, tr.x, Mathf.Clamp01(Mathf.Max(from01, to01)));

        RectTransform g = glow.rectTransform;
        g.anchorMin = g.anchorMax = bar.pivot; // anchoredPosition is then in the bar's local space
        g.pivot = new Vector2(0.5f, 0.5f);
        g.localScale = Vector3.one;
        g.sizeDelta = new Vector2(xMax - xMin + padding * 2f, tr.y - bl.y + padding * 2f);
        g.anchoredPosition = new Vector2((xMin + xMax) * 0.5f, (bl.y + tr.y) * 0.5f);

        // Soft edge as wide as the padding, so the glow fades out exactly at its border.
        if (glow.type == Image.Type.Sliced)
            glow.pixelsPerUnitMultiplier = glowEdgeUnits / Mathf.Max(0.01f, padding);
    }

    private static void HideGlow(Image glow)
    {
        if (glow == null) return;
        glow.enabled = false;
    }

    private void StopBoost(bool snapFill)
    {
        if (boostRoutine != null)
        {
            StopCoroutine(boostRoutine);
            boostRoutine = null;
            if (snapFill && healthFill != null)
            {
                healthFill.fillAmount = boostTargetFill;
                if (damageTrail != null) damageTrail.fillAmount = boostTargetFill;
            }
        }

        HideGlow(barGlow);
        if (newSpaceFill != null) newSpaceFill.enabled = false;
    }

    private Image GetBarGlow()
    {
        if (barGlow != null) return barGlow;

        // Behind everything in the bar (frame included); PlaceGlow sizes it per section.
        GameObject go = new GameObject("Health Bar Glow", typeof(RectTransform), typeof(Image));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(transform, false);
        rt.SetAsFirstSibling();

        barGlow = go.GetComponent<Image>();
        barGlow.raycastTarget = false;
        barGlow.sprite = GetGeneratedGlowSprite();
        if (barGlow.sprite != null && barGlow.sprite.border.sqrMagnitude > 0f)
        {
            barGlow.type = Image.Type.Sliced;
            Canvas canvas = GetComponentInParent<Canvas>();
            float refPpu = canvas != null ? canvas.referencePixelsPerUnit : 100f;
            glowEdgeUnits = barGlow.sprite.border.x * refPpu / barGlow.sprite.pixelsPerUnit;
        }
        barGlow.enabled = false;
        return barGlow;
    }

    // 64x64 white glow with the bullet glow's soft (roughly quadratic) falloff, 9-sliced with a
    // 32px border so the solid centre stretches to the bar and only the edges fade.
    private static Sprite GetGeneratedGlowSprite()
    {
        if (generatedGlowSprite != null) return generatedGlowSprite;

        const int size = 64;
        const float radius = size * 0.5f;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "HealthBarGlow",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear
        };
        Color32[] pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = (x + 0.5f - radius) / radius;
            float dy = (y + 0.5f - radius) / radius;
            float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
            float a = (1f - d) * (1f - d);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);

        generatedGlowSprite = Sprite.Create(
            tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(31, 31, 31, 31));
        generatedGlowSprite.name = "HealthBarGlow";
        return generatedGlowSprite;
    }

    private Image GetNewSpaceFill()
    {
        if (newSpaceFill != null || damageTrail == null)
            return newSpaceFill;

        // Same shape/sprite/mask as the trail, filled from the right so it covers only the new slice.
        GameObject copy = Instantiate(damageTrail.gameObject, damageTrail.transform.parent);
        copy.name = "Health Boost New Space";
        for (int i = copy.transform.childCount - 1; i >= 0; i--)
            Destroy(copy.transform.GetChild(i).gameObject);
        copy.transform.SetSiblingIndex(damageTrail.transform.GetSiblingIndex() + 1);

        newSpaceFill = copy.GetComponent<Image>();
        newSpaceFill.raycastTarget = false;
        newSpaceFill.type = Image.Type.Filled;
        newSpaceFill.fillMethod = Image.FillMethod.Horizontal;
        newSpaceFill.fillOrigin = (int)Image.OriginHorizontal.Right;
        newSpaceFill.fillAmount = 0f;
        newSpaceFill.enabled = false;
        return newSpaceFill;
    }

    private IEnumerator HitFlash()
    {
        healthFill.color = hitFlashColor;
        yield return new WaitForSecondsRealtime(hitFlashTime);
        healthFill.color = fillBaseColor;
        flashRoutine = null;
    }

    void OnDisable()
    {
        // Don't leave the bar stuck white/mid-animation if the panel is hidden
        if (healthFill != null) healthFill.color = fillBaseColor;
        boostPending = false;
        if (boostRoutine != null)
        {
            // Hidden mid-effect: replay it from the start when the HUD is shown again.
            boostDeferred = true;
            boostDeferredFrom = boostFromFill;
            boostDeferredGain = boostGain;
        }
        StopBoost(snapFill: true);
    }

    void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged.RemoveListener(UpdateHealthUI);
            playerHealth.MaxHealthBoosted -= OnMaxHealthBoosted;
        }
    }
}
