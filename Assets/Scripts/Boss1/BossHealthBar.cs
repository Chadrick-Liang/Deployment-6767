using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss health bar driven by UI Sliders.
/// healthSlider    = the main (red) bar.
/// delayedSlider   = optional trail bar that sits behind it and catches up after damage.
/// The script forces both sliders to range 0..1, so you don't need to set Max Value yourself.
/// </summary>
public class BossHealthBar : MonoBehaviour
{
    [SerializeField] private BossHealth boss;
    [SerializeField] private Slider healthSlider;
    [SerializeField] private Slider delayedSlider;   // optional
    [SerializeField] private float delayedWait = 0.4f;
    [SerializeField] private float delayedSpeed = 0.6f;   // bar fractions per second
    [SerializeField] private bool hideOnDeath = true;

    private float target = 1f;
    private float waitTimer;

    void Start()
    {
        if (boss == null || healthSlider == null)
        {
            Debug.LogWarning("BossHealthBar: assign the boss and the health slider.", this);
            return;
        }

        SetupSlider(healthSlider);
        SetupSlider(delayedSlider);

        boss.OnHealthChanged.AddListener(HandleHealthChanged);
        boss.OnDied.AddListener(HandleDied);

        target = (float)boss.Current / boss.Max;
        healthSlider.value = target;
        if (delayedSlider != null) delayedSlider.value = target;
    }

    void OnDestroy()
    {
        if (boss == null) return;
        boss.OnHealthChanged.RemoveListener(HandleHealthChanged);
        boss.OnDied.RemoveListener(HandleDied);
    }

    void Update()
    {
        if (delayedSlider == null) return;

        if (waitTimer > 0f)
        {
            waitTimer -= Time.deltaTime;
            return;
        }

        delayedSlider.value = Mathf.MoveTowards(
            delayedSlider.value, target, delayedSpeed * Time.deltaTime);
    }

    private static void SetupSlider(Slider s)
    {
        if (s == null) return;
        s.minValue = 0f;
        s.maxValue = 1f;
        s.wholeNumbers = false;
        s.interactable = false;
    }

    private void HandleHealthChanged(int current, int max)
    {
        target = (float)current / max;
        healthSlider.value = target;
        waitTimer = delayedWait;
    }

    private void HandleDied()
    {
        if (hideOnDeath) gameObject.SetActive(false);
    }
}