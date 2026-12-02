using UnityEngine;

[CreateAssetMenu(
    fileName = "NewXPBoostSkill",
    menuName = "Skills/XP Boost"
)]
public class XPBoostSkill : SkillData
{
    [Header("XP Bonus Per Level")]
    public float[] xpMultipliers = { 1.1f, 1.2f, 1.3f };

    public override void Apply(PlayerSkillManager manager, int level)
    {
        if (level == 0)
        {
            manager.SetXPMultiplier(1f);

            Debug.Log("[XP Boost] Skill removed. XP bonus reset.");
            return;
        }

        if (xpMultipliers == null || xpMultipliers.Length == 0)
            return;

        int index = Mathf.Clamp(level - 1, 0, xpMultipliers.Length - 1);

        float multiplier = xpMultipliers[index];

        manager.SetXPMultiplier(multiplier);

        Debug.Log(
            $"[XP Boost] Level {level} applied! " +
            $"XP increased by {(multiplier - 1f) * 100f:0.#}%."
        );
    }
}