using UnityEngine;

[CreateAssetMenu(
    fileName = "NewSpecialCooldownSkill",
    menuName = "Skills/Special Cooldown Reduction"
)]
public class SpecialCooldownSkill : SkillData
{
    [Header("Cooldown Reduction Per Level")]
    public float[] cooldownReductions = { 1.5f, 3f, 5f };

    public override void Apply(PlayerSkillManager manager, int level)
    {
        if (level == 0)
        {
            manager.SetSpecialCooldownReduction(0f);
            return;
        }

        int index = Mathf.Clamp(level - 1, 0, cooldownReductions.Length - 1);

        manager.SetSpecialCooldownReduction(cooldownReductions[index]);
    }
}
