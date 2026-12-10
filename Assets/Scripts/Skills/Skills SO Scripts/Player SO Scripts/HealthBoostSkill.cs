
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

    public override void Apply(PlayerSkillManager manager, int level)
    {
        manager.ApplyHealthBoost(level, healthRestoredPerLevel);
    }
}
