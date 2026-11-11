
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerHealthUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private Slider healthSlider;
    [SerializeField] private TMP_Text healthText;

    void Start()
    {
        if (playerHealth == null)
            return;

        // Listen for health changes
        playerHealth.OnHealthChanged.AddListener(
            UpdateHealthUI
        );

        // Display starting health
        UpdateHealthUI(
            playerHealth.Current,
            playerHealth.Max
        );
    }

    private void UpdateHealthUI(int current, int max)
    {
        if (healthSlider != null)
        {
            healthSlider.maxValue = max;
            healthSlider.value = current;
        }

        if (healthText != null)
        {
            healthText.text = $"{current} / {max}";
        }
    }

    void OnDestroy()
    {
        if (playerHealth != null)
        {
            playerHealth.OnHealthChanged.RemoveListener(
                UpdateHealthUI
            );
        }
    }
}
