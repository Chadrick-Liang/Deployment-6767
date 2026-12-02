
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewHealthBoostSkill",
    menuName = "Skills/Health Boost"
)]
public class HealthBoostSkill : SkillData
{
    [Header("Health Bonus Per Level")]
    [Range(0f, 1f)]
    public float[] healthBonusPerLevel =
    {
        0.10f,
        0.15f,
        0.20f
    };

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        if (level == 0)
        {
            manager.SetHealthBonus(0f);
            return;
        }

        if (healthBonusPerLevel == null ||
            healthBonusPerLevel.Length == 0)
            return;

        int index = Mathf.Clamp(
            level - 1,
            0,
            healthBonusPerLevel.Length - 1
        );

        manager.SetHealthBonus(
            healthBonusPerLevel[index]
        );
    }
}
