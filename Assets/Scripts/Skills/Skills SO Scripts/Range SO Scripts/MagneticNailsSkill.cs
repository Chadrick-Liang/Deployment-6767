using UnityEngine;

[CreateAssetMenu(
    fileName = "NewMagneticNailsSkill",
    menuName = "Skills/Magnetic Nails"
)]
public class MagneticNailsSkill : SkillData
{
    [Header("Homing Settings")]
    [Min(0.1f)]
    public float homingRadius = 4f;

    [Header("Turning Speed Per Level")]
    [Min(0f)]
    public float[] turningSpeedPerLevel =
    {
        90f,
        150f,
        220f
    };

    public override void Apply(
        PlayerSkillManager manager,
        int level)
    {
        if (level <= 0)
        {
            manager.SetMagneticNails(0f, 0f);
            return;
        }

        if (turningSpeedPerLevel == null ||
            turningSpeedPerLevel.Length == 0)
        {
            manager.SetMagneticNails(0f, 0f);
            return;
        }

        int index = Mathf.Clamp(
            level - 1,
            0,
            turningSpeedPerLevel.Length - 1
        );

        float turningSpeed = turningSpeedPerLevel[index];

        manager.SetMagneticNails(
            homingRadius,
            turningSpeed
        );
    }
}