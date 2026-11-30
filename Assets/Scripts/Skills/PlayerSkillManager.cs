
using System.Collections.Generic;
using UnityEngine;

public class PlayerSkillManager : MonoBehaviour
{
    private Dictionary<SkillData, int> skillLevels = new();
    private PlayerHealth playerHealth;


    // Runtime weapon modifiers
    public int MultiNailCount { get; private set; }
    public int RicochetCount { get; private set; }
    public int DashCount { get; private set; }
    public float HealthBonus { get; private set; }
    public float FullSpinDamageMultiplier { get; private set; }
    public bool IsDeflectUnlocked { get; private set; }
    public int ElectricWrenchLevel { get; private set; }
    public float ElectricWrenchDamageBonus { get; private set; }
    public float ElectricWrenchStunDuration { get; private set; }
    public float ElectricWrenchRobotDamageBonus { get; private set; }
    public bool IsDualWrenchUnlocked { get; private set; }
    public float DualWrenchDamageMultiplier { get; private set; } = 1f;

    private void Awake()
{
    playerHealth = GetComponent<PlayerHealth>();
}

    public void SetMultiNailCount(int count)
    {
        MultiNailCount = Mathf.Max(0, count);
    }

    public void SetRicochetCount(int count)
{
    RicochetCount = Mathf.Max(0, count);
}
    public void SetDashCount(int count)
{
    DashCount = Mathf.Max(0, count);
}
    public void SetHealthBonus(float percentage)
{
    HealthBonus = Mathf.Max(0f, percentage);

    if (playerHealth != null)
    {
        playerHealth.SetMaxHealthBonus(HealthBonus);
    }
}
    public void SetFullSpinDamageMultiplier(float multiplier)
    {
        FullSpinDamageMultiplier = Mathf.Max(0f, multiplier);
    }

    public void SetDeflectUnlocked(bool unlocked)
    {
        IsDeflectUnlocked = unlocked;
    }

    public void SetElectricWrench(
        int level,
        float damageBonus,
        float stunDuration,
        float robotDamageBonus)
    {
        ElectricWrenchLevel = Mathf.Clamp(level, 0, 3);
        ElectricWrenchDamageBonus = Mathf.Max(0f, damageBonus);
        ElectricWrenchStunDuration = Mathf.Max(0f, stunDuration);
        ElectricWrenchRobotDamageBonus = Mathf.Max(0f, robotDamageBonus);
    }

    public void SetDualWrench(bool unlocked, float damageMultiplier)
    {
        IsDualWrenchUnlocked = unlocked;
        DualWrenchDamageMultiplier = unlocked
            ? Mathf.Max(1f, damageMultiplier)
            : 1f;
    }

    public int GetSkillLevel(SkillData skill)
    {
        if (skill == null)
            return 0;

        return skillLevels.TryGetValue(skill, out int level)
            ? level
            : 0;
    }

    public void SetSkillLevel(SkillData skill, int level)
    {
        if (skill == null)
            return;

        level = Mathf.Clamp(level, 0, skill.maxLevel);

        if (level == 0)
            skillLevels.Remove(skill);
        else
            skillLevels[skill] = level;

        skill.Apply(this, level);

        Debug.Log(
            $"[SkillManager] {skill.skillName}: Level {level}"
        );
    }

    public void UpgradeSkill(SkillData skill)
    {
        if (skill == null)
            return;

        SetSkillLevel(skill, GetSkillLevel(skill) + 1);
    }
}
