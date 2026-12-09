using UnityEngine;

[CreateAssetMenu(
    fileName = "NewMultiNailSkill",
    menuName = "Skills/Multi-Nail Shot"
)]
public class MultiNailSkill : SkillData
{
    [Header("Nails Per Level")]
    [Min(1)] public int nailsPerLevel = 2;

    private void OnValidate()
    {
        maxLevel = 1;
        nailsPerLevel = 2;
    }

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        if (level <= 0)
        {
            manager.SetMultiNailCount(0);
            return;
        }

        manager.SetMultiNailCount(2);
    }
}