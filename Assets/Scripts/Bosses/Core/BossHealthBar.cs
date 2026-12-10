using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Boss health bar using a UI Slider. Hidden when the boss dies.
/// The slider range is set to 0..1 in code, so Max Value doesn't need setting.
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