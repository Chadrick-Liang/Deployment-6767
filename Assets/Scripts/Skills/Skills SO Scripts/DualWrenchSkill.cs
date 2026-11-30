using UnityEngine;

[CreateAssetMenu(
    fileName = "NewDualWrenchSkill",
    menuName = "Skills/Dual Wrench"
)]
public class DualWrenchSkill : SkillData
{
    [Header("Dual Wrench Settings")]
    [Tooltip("Combined damage dealt by one crossed dual-wrench attack.")]
    [Min(1f)] public float damageMultiplier = 2f;

    private void OnValidate()
    {
        maxLevel = 1;
    }

    public override void Apply(PlayerSkillManager manager, int level)
    {
        manager.SetDualWrench(
            level > 0,
            level > 0 ? damageMultiplier : 1f);
    }
}
