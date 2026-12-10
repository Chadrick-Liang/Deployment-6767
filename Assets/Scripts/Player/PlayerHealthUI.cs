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

    private Coroutine trailRoutine;
    private Coroutine flashRoutine;
    private Color fillBaseColor = Color.white;
    private bool initialised;
    private int initialisedFrame = -1;
    // Updates this many frames after the first one still snap: PlayerHealth sends its real starting HP
    // (e.g. HP carried over from the last stage) in its own Start, which can run after ours.
    private const int SnapFrames = 2;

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
            healthFill.fillAmount = target;
            if (damageTrail != null) damageTrail.fillAmount = target;
            return;
        }

        if (trailRoutine != null) StopCoroutine(trailRoutine);

        if (!isActiveAndEnabled)
        {
            // HUD hidden (inactive): coroutines can't run, so just snap the bar.
            healthFill.fillAmount = target;
            if (damageTrail != null) damageTrail.fillAmount = target;
            return;
        }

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
    }

    void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged.RemoveListener(UpdateHealthUI);
        }
    }
}
