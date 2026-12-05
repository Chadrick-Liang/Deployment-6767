using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss health bar driven by UI Sliders.
/// healthSlider = the main (red) bar. Hidden when the boss dies.
/// The script forces the slider to range 0..1, so you don't need to set Max Value yourself.
/// </summary>
public class BossHealthBar : MonoBehaviour
{
    [SerializeField] private MobBase boss;
    [SerializeField] private Slider healthSlider;

    void Start()
    {
        if (boss == null || healthSlider == null)
        {
            Debug.LogWarning("BossHealthBar: assign the boss and the health slider.", this);
            return;
        }

        SetupSlider(healthSlider);

        boss.OnHealthChanged.AddListener(HandleHealthChanged);
        boss.OnDied.AddListener(HandleDied);

        healthSlider.value = (float)boss.Current / boss.Max;
    }

    void OnDestroy()
    {
        if (boss == null) return;
        boss.OnHealthChanged.RemoveListener(HandleHealthChanged);
        boss.OnDied.RemoveListener(HandleDied);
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
        healthSlider.value = (float)current / max;
    }

    private void HandleDied()
    {
        gameObject.SetActive(false);
    }
}