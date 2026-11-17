
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewDashSkill",
    menuName = "Skills/Dash Chain"
)]
public class DashSkill : SkillData
{
    [Header("Dashes Per Level")]
    [Min(1)] public int[] dashesPerLevel = { 2, 3, 4 };

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        if (level == 0)
        {
            manager.SetDashCount(0);
            return;
        }

        if (dashesPerLevel == null ||
            dashesPerLevel.Length == 0)
            return;

        int index = Mathf.Clamp(
            level - 1,
            0,
            dashesPerLevel.Length - 1
        );

        manager.SetDashCount(dashesPerLevel[index]);
    }
}
