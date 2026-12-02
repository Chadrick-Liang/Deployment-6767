using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows a cooldown reduction skill's level on an ability slot (Dash, Special Attack) as a down
/// arrow in the slot's bottom-right corner, tinted per level with the Multi-Nail colours
/// (1 = blue, 2 = pink, 3 = green). Hidden at level 0.
/// </summary>
public class CooldownReductionBadge : MonoBehaviour
{
    [Header("Skill")]
    [Tooltip("The cooldown reduction skill this slot shows (e.g. DashCooldownReduction, SpecialCooldownReduction).")]
    [SerializeField] private SkillData skill;
    [Tooltip("Found automatically if empty.")]
    [SerializeField] private PlayerSkillManager skillManager;

    [Header("Arrow")]
    [SerializeField] private Image arrow;
    [Tooltip("Arrow tint per level. Matches MultiNailGlow's nail colours (blue, pink, green).")]
    [SerializeField] private Color[] levelColors =
    {
        new Color(0.3f, 0.6f, 1f),    // level 1: blue
        new Color(1f, 0.35f, 0.75f),  // level 2: pink
        new Color(0.4f, 1f, 0.4f),    // level 3: green
    };

    private int shownLevel = -1;

    private void Awake()
    {
        if (arrow != null)
        {
            arrow.raycastTarget = false;
            arrow.enabled = false;
        }
    }

    private void Update()
    {
        if (skillManager == null)
        {
            skillManager = FindFirstObjectByType<PlayerSkillManager>();
            if (skillManager == null) return;
        }

        int level = skill != null ? skillManager.GetSkillLevel(skill) : 0;
        if (level == shownLevel) return;

        shownLevel = level;
        Refresh(level);
    }

    private void Refresh(int level)
    {
        if (arrow == null) return;

        if (level <= 0 || levelColors == null || levelColors.Length == 0)
        {
            arrow.enabled = false;
            return;
        }

        arrow.color = levelColors[Mathf.Clamp(level - 1, 0, levelColors.Length - 1)];
        arrow.enabled = true;
    }
}
