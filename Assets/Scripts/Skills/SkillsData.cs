using UnityEngine;

public enum SkillCategory
{
    Player,
    Wrench,
    Nailgun
}

public abstract class SkillData : ScriptableObject
{
    [Header("Skill Information")]
    public string skillName;
    public string description;
    public Sprite skillIcon;

    [Header("Skill Category")]
    public SkillCategory skillCategory;

    [Header("Upgrade Settings")]
    [Min(1)] public int maxLevel = 3;

    [Header("Playstyles")]
    [Tooltip("Skills that make up this skill's playstyle (up to 3). Shown under the card on hover; undiscovered ones show as ?.")]
    public SkillData[] playstyleSkills = new SkillData[0];

    // Each skill implements its own effect.
    public abstract void Apply(
        PlayerSkillManager manager,
        int level
    );
}
