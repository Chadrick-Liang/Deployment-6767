using UnityEngine;

[CreateAssetMenu(
    fileName = "NewPiercingShotSkill",
    menuName = "Skills/Piercing Shot"
)]
public class PiercingShotSkill : SkillData
{
    [Header("Additional Enemies Pierced Per Level")]
    [Min(0)] public int[] piercingPerLevel = { 1, 2, 3 };

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        if (level == 0)
        {
            manager.SetPiercingCount(0);
            return;
        }

        if (piercingPerLevel == null ||
            piercingPerLevel.Length == 0)
            return;

        int index = Mathf.Clamp(
            level - 1,
            0,
            piercingPerLevel.Length - 1
        );

        manager.SetPiercingCount(piercingPerLevel[index]);
    }
}
