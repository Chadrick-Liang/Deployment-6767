using UnityEngine;

[CreateAssetMenu(
    fileName = "NewDashCooldownSkill",
    menuName = "Skills/Dash Cooldown Reduction"
)]
public class DashCooldownSkill : SkillData
{
    [Header("Cooldown Reduction Per Level")]
    public float[] cooldownReductions = { 0.5f, 1f, 1.5f };

    public override void Apply(PlayerSkillManager manager, int level)
    {
        if (level == 0)
        {
            manager.SetDashCooldownReduction(0f);
            return;
        }

        if (cooldownReductions == null ||
            cooldownReductions.Length == 0)
            return;

        int index = Mathf.Clamp(
            level - 1,
            0,
            cooldownReductions.Length - 1
        );

        manager.SetDashCooldownReduction(cooldownReductions[index]);
    }
}