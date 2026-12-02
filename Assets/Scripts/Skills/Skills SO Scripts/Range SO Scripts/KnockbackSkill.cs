
using UnityEngine;

[CreateAssetMenu(menuName = "Skills/Knockback")]
public class KnockbackSkill : SkillData
{
    [Header("Knockback Chance Per Level")]
    [SerializeField] private float[] chances = { 0.3f, 0.6f, 1f };

    [Header("Knockback Distance")]
    [SerializeField] private float knockbackDistance = 2f;

    private void OnValidate()
    {
        maxLevel = 3;
    }

    public override void Apply(PlayerSkillManager manager, int level)
    {
        if (manager == null)
            return;

        // Level 0 = skill off (the clamp below would otherwise turn it into level 1).
        if (level <= 0)
        {
            manager.SetKnockback(0f, 0f);
            return;
        }

        level = Mathf.Clamp(level, 1, 3);

        manager.SetKnockback(
            chances[level - 1],
            knockbackDistance
        );
    }
}
