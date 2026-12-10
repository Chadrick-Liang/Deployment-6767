using UnityEngine;

[CreateAssetMenu(
    fileName = "NewMultiNailSkill",
    menuName = "Skills/Multi-Nail Shot"
)]
public class MultiNailSkill : SkillData
{
    [Header("Extra Nails")]
    [Tooltip("Extra nails added per level (level 1 = 1 main + this many, level 2 = twice as many extras).")]
    [Min(1)] public int extraNailsPerLevel = 1;
    [Tooltip("Damage of each extra nail compared to the main nail (0.5 = half).")]
    [Range(0f, 1f)] public float extraNailDamageMultiplier = 0.5f;

    private void OnValidate()
    {
        maxLevel = 2;
    }

    public override void Apply(
        PlayerSkillManager manager,
        int level
    )
    {
        if (level <= 0)
        {
            manager.SetMultiNailCount(0);
            manager.SetMultiNailExtraDamageMultiplier(1f);
            return;
        }

        manager.SetMultiNailCount(1 + extraNailsPerLevel * level);   // the main nail + the extras
        manager.SetMultiNailExtraDamageMultiplier(extraNailDamageMultiplier);
    }
}