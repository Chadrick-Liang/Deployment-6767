using UnityEngine;

[CreateAssetMenu(
    fileName = "NewGlassCannonSkill",
    menuName = "Skills/Glass Cannon"
)]
public class GlassCannonSkill : SkillData
{
    [Header("Glass Cannon Multipliers")]
    [Min(1f)] public float damageDealtMultiplier = 2f;
    [Min(1f)] public float damageTakenMultiplier = 2f;

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        if (level == 0)
        {
            manager.SetDamageDealtMultiplier(1f);
            manager.SetDamageTakenMultiplier(1f);
            return;
        }

        manager.SetDamageDealtMultiplier(damageDealtMultiplier);
        manager.SetDamageTakenMultiplier(damageTakenMultiplier);
    }
}