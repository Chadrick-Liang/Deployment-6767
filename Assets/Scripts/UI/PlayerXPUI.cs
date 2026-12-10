using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class PlayerXPUI : MonoBehaviour
{
    [Header("Player")]
    [SerializeField] private PlayerExperience experience;

    [Header("UI References")]
    [Tooltip("Blue bar (Bar A), Image Type = Filled / Horizontal / Left")]
    [SerializeField] private Image xpFill;
    [SerializeField] private TMP_Text levelText;
    [Tooltip("{0} = level number. Type \\n in the Inspector for a line break.")]
    [SerializeField] private string levelFormat = "Level\n{0}";
    [SerializeField] private TMP_Text xpText;

    [Header("Animation")]
    [SerializeField] private float fillSpeed = 2f; // fill amount per second

    private float targetFill;

    private void Start()
    {
        // Automatically find the PlayerExperience if not assigned
        if (experience == null)
            experience = FindFirstObjectByType<PlayerExperience>();

        if (experience == null)
        {
            Debug.LogError("[PlayerXPUI] PlayerExperience not found!");
            return;
        }

        experience.OnXPChanged.AddListener(UpdateXP);
        experience.OnLevelUp.AddListener(UpdateLevel);

        UpdateXP(experience.CurrentXP, experience.XPToNextLevel);
        if (xpFill != null) xpFill.fillAmount = targetFill; // no animation on first show
        UpdateLevel(experience.Level);
    }

    private void Update()
    {
        if (xpFill == null) return;

        // XP went down (level-up reset) -> snap, otherwise glide up
        if (targetFill < xpFill.fillAmount)
            xpFill.fillAmount = targetFill;
        else if (xpFill.fillAmount < targetFill)
            xpFill.fillAmount = Mathf.MoveTowards(xpFill.fillAmount, targetFill, fillSpeed * Time.unscaledDeltaTime);
    }

    private void OnDestroy()
    {
        if (experience == null)
            return;

        experience.OnXPChanged.RemoveListener(UpdateXP);
        experience.OnLevelUp.RemoveListener(UpdateLevel);
    }

    private void UpdateXP(float current, int required)
    {
        targetFill = Mathf.Clamp01(current / Mathf.Max(1, required));

        // Rounded down for the text, so it never reads "20 / 20" before the level-up actually happens.
        if (xpText != null)
            xpText.text = $"{Mathf.FloorToInt(current + 0.0001f)} / {required} XP";
    }

    private void UpdateLevel(int level)
    {
        if (levelText != null)
            levelText.text = string.Format(levelFormat.Replace("\\n", "\n"), level);
    }
}
