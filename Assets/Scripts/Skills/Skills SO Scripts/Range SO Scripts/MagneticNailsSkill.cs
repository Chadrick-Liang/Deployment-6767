using UnityEngine;

[CreateAssetMenu(
    fileName = "NewMagneticNailsSkill",
    menuName = "Skills/Magnetic Nails"
)]
public class MagneticNailsSkill : SkillData
{
    [Header("Homing Settings")]
    [Min(0.1f)]
    public float homingRadius = 3f;

    [Min(0f)]
    public float homingTurnSpeed = 360f;

    [Header("Homing Chance Per Level (%)")]
    [Range(0f, 100f)]
    public float[] homingChancePerLevel =
    {
        30f,
        60f,
        100f
    };

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        if (level <= 0 ||
            homingChancePerLevel == null ||
            homingChancePerLevel.Length == 0)
        {
            manager.SetMagneticNails(0f, 0f, 0f);
            return;
        }

        int index = Mathf.Clamp(
            level - 1,
            0,
            homingChancePerLevel.Length - 1
        );

        float homingChance =
            homingChancePerLevel[index] / 100f;

        manager.SetMagneticNails(
            homingRadius,
            homingTurnSpeed,
            homingChance
        );
    }
}