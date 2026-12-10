
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewHealthBoostSkill",
    menuName = "Skills/Health Boost"
)]
public class HealthBoostSkill : SkillData
{
    [Header("Healing Per Level")]
    [Min(1)]
    public int healthRestoredPerLevel = 10;

    [Header("Level-Up Heal Bonus")]
    [Tooltip("Extra HP healed on every player level-up, per level of this skill. Added on top of the normal level-up heal (20% of max HP).")]
    [Min(0)]
    public int levelUpHealPerLevel = 10;

    public override void Apply(PlayerSkillManager manager, int level)
    {
        manager.ApplyHealthBoost(level, healthRestoredPerLevel, levelUpHealPerLevel);
    }
}
