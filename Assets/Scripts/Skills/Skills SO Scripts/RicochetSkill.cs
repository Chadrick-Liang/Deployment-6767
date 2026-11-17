
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewRicochetSkill",
    menuName = "Skills/Ricochet Nails"
)]
public class RicochetSkill : SkillData
{
    [Header("Bounces Per Level")]
    [Min(0)] public int[] bouncesPerLevel = { 1, 2, 3 };

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        if (level == 0)
        {
            manager.SetRicochetCount(0);
            return;
        }

        if (bouncesPerLevel == null ||
            bouncesPerLevel.Length == 0)
            return;

        int index = Mathf.Clamp(
            level - 1,
            0,
            bouncesPerLevel.Length - 1
        );

        manager.SetRicochetCount(bouncesPerLevel[index]);
    }
}
