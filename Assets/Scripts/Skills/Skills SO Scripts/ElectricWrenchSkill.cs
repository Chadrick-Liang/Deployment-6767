using UnityEngine;

[CreateAssetMenu(
    fileName = "NewElectricWrenchSkill",
    menuName = "Skills/Electric Wrench"
)]
public class ElectricWrenchSkill : SkillData
{
    [Header("Damage Bonus Per Level")]
    [Tooltip("Additional wrench damage. 0.1 means 10% more damage.")]
    [Min(0f)] public float[] damageBonusPerLevel = { 0f, 0.1f, 0.1f };

    [Header("Stun Duration Per Level")]
    [Min(0f)] public float[] stunDurationPerLevel = { 0f, 0.5f, 0.5f };

    [Header("Robot Damage Bonus Per Level")]
    [Tooltip("Additional damage against robot targets. 0.2 means 20% more damage.")]
    [Min(0f)] public float[] robotDamageBonusPerLevel = { 0f, 0f, 0.2f };

    [Header("Dual Wrench Synergy")]
    [Tooltip("Wrench attack-speed multiplier when Electric Wrench is at level 3 and Dual Wrench is unlocked.")]
    [Min(1f)] public float dualWrenchAttackSpeedMultiplier = 2f;

    private void OnValidate()
    {
        maxLevel = 3;
    }

    public override void Apply(PlayerSkillManager manager, int level)
    {
        if (level <= 0)
        {
            manager.SetElectricWrench(0, 0f, 0f, 0f, 1f);
            return;
        }

        manager.SetElectricWrench(
            level,
            ValueAtLevel(damageBonusPerLevel, level),
            ValueAtLevel(stunDurationPerLevel, level),
            ValueAtLevel(robotDamageBonusPerLevel, level),
            level >= maxLevel
                ? Mathf.Max(1f, dualWrenchAttackSpeedMultiplier)
                : 1f);
    }

    private static float ValueAtLevel(float[] values, int level)
    {
        if (values == null || values.Length == 0)
            return 0f;

        return Mathf.Max(0f, values[Mathf.Clamp(level - 1, 0, values.Length - 1)]);
    }
}
