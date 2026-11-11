
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewMultiNailSkill",
    menuName = "Skills/Multi-Nail Shot"
)]
public class MultiNailSkill : SkillData
{
    [Header("Nails Per Level")]
    [Min(1)] public int[] nailsPerLevel = { 2, 3, 4 };

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        if (level == 0)
        {
            manager.SetMultiNailCount(0);
            return;
        }

        if (nailsPerLevel == null ||
            nailsPerLevel.Length == 0)
            return;

        int index = Mathf.Clamp(
            level - 1,
            0,
            nailsPerLevel.Length - 1
        );

        manager.SetMultiNailCount(nailsPerLevel[index]);
    }
}
