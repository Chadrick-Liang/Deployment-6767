using UnityEngine;

[CreateAssetMenu(
    fileName = "NewMeleeRangeSkill",
    menuName = "Skills/Melee Range"
)]
public class MeleeRangeSkill : SkillData
{
    [Header("Melee Range Settings")]
    [Min(0f)]
    public float rangeBonusPerLevel = 0.3f;

    private void OnValidate()
    {
        maxLevel = 3;
    }

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        float bonus = rangeBonusPerLevel * level;

        manager.SetMeleeRangeBonus(bonus);
    }
}