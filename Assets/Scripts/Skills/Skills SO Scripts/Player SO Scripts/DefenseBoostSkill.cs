using UnityEngine;

[CreateAssetMenu(
    fileName = "NewDefenseBoostSkill",
    menuName = "Skills/Defense Boost"
)]
public class DefenseBoostSkill : SkillData
{
    [Header("Defense Bonus Per Level")]
    public float[] defenseMultipliers = { 1.05f, 1.10f, 1.15f };

    public override void Apply(PlayerSkillManager manager, int level)
    {
        if (level == 0)
        {
            manager.SetDefenseMultiplier(1f);
            Debug.Log("[Defense Boost] Skill removed. Defense bonus reset.");
            return;
        }

        if (defenseMultipliers == null ||
            defenseMultipliers.Length == 0)
            return;

        int index = Mathf.Clamp(
            level - 1,
            0,
            defenseMultipliers.Length - 1
        );

        float multiplier = defenseMultipliers[index];

        manager.SetDefenseMultiplier(multiplier);

        Debug.Log(
            $"[Defense Boost] Level {level} applied! " +
            $"Defense increased by {(multiplier - 1f) * 100f:0.#}%."
        );
    }
}