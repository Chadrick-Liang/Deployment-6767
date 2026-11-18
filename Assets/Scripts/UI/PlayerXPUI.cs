
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerXPUI : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private PlayerExperience experience;

    [Header("UI References")]
    [SerializeField] private Slider xpSlider;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text xpText;

    private void Start()
    {
        // Automatically find the PlayerExperience if not assigned
        if (experience == null)
        {
            experience = FindFirstObjectByType<PlayerExperience>();
        }

        if (experience == null)
        {
            Debug.LogError(
                "[PlayerXPUI] PlayerExperience not found!"
            );
            return;
        }

        experience.OnXPChanged.AddListener(UpdateXP);
        experience.OnLevelUp.AddListener(UpdateLevel);

        // Display the current values immediately
        UpdateXP(
            experience.CurrentXP,
            experience.XPToNextLevel
        );

        UpdateLevel(experience.Level);
    }

    private void OnDestroy()
    {
        if (experience == null)
            return;

        experience.OnXPChanged.RemoveListener(UpdateXP);
        experience.OnLevelUp.RemoveListener(UpdateLevel);
    }

    private void UpdateXP(int current, int required)
    {
        if (xpSlider != null)
        {
            xpSlider.minValue = 0;
            xpSlider.maxValue = Mathf.Max(1, required);
            xpSlider.value = current;
        }

        if (xpText != null)
        {
            xpText.text = $"{current} / {required} XP";
        }
    }

    private void UpdateLevel(int level)
    {
        if (levelText != null)
        {
            levelText.text = $"LEVEL {level}";
        }
    }
}
