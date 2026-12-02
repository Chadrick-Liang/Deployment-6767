using UnityEngine;

[CreateAssetMenu(
    fileName = "NewFullSpinSkill",
    menuName = "Skills/Full Spin PLUS ULTRA"
)]
public class FullSpinSkill : SkillData
{
    [Header("Full Spin Settings")]
    [Min(1f)]
    public float damageMultiplier = 2f;

    [Header("Deflect Bonus")] // used when both deflect and full spin are unlocked
    [Min(1f)]
    public float deflectedProjectileDamageMultiplier = 3f;

    private void OnValidate()
    {
        maxLevel = 1;
    }

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        if (level <= 0)
        {
            manager.SetFullSpinDamageMultiplier(0f);
            manager.SetDeflectedProjectileDamageMultiplier(1f);
            return;
        }

        manager.SetFullSpinDamageMultiplier(
            damageMultiplier
        );

        manager.SetDeflectedProjectileDamageMultiplier(
            deflectedProjectileDamageMultiplier
        );
    }
}