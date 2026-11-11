
using UnityEngine;

public abstract class SkillData : ScriptableObject
{
    [Header("Skill Information")]
    public string skillName;
    public string description;
    public Sprite skillIcon;

    [Header("Upgrade Settings")]
    [Min(1)] public int maxLevel = 3;

    // Each skill implements its own effect.
    public abstract void Apply(
        PlayerSkillManager manager,
        int level
    );
}
