
using System.Collections.Generic;
using UnityEngine;

public class PlayerSkillManager : MonoBehaviour
{
    private Dictionary<SkillData, int> skillLevels = new();
    private PlayerHealth playerHealth;


    // Runtime weapon modifiers

    // ranged skills related
    public int MultiNailCount { get; private set; }
    public int RicochetCount { get; private set; }
    public int PiercingCount { get; private set; }
    public float WallPinStunDuration { get; private set; }
    public float WallPinDistance { get; private set; } = 3f;
    public float MagneticHomingRadius { get; private set; }
    public float MagneticTurningSpeed { get; private set; }
    public float KnockbackChance { get; private set; }
    public float KnockbackDistance { get; private set; }
    

    // melee skills related
    
    public float FullSpinDamageMultiplier { get; private set; }
    public bool IsDeflectUnlocked { get; private set; }

    // player skills related
    public int DashCount { get; private set; }
    public float HealthBonus { get; private set; }
    public float DamageDealtMultiplier { get; private set; } = 1f;
    public float DamageTakenMultiplier { get; private set; } = 1f;
    public float SpecialCooldownReduction { get; private set; }
    public float DashCooldownReduction { get; private set; }
    public float DefenseMultiplier { get; private set; } = 1f;
    public float XPMultiplier { get; private set; } = 1f;

    private void Awake()
{
    playerHealth = GetComponent<PlayerHealth>();
}
    
    // ranged skills related
    public void SetMultiNailCount(int count)
    {
        MultiNailCount = Mathf.Max(0, count);
    }

    public void SetRicochetCount(int count)
{
    RicochetCount = Mathf.Max(0, count);
}
    public void SetPiercingCount(int count)
{
    PiercingCount = Mathf.Max(0, count);
}
    public void SetWallPin(float stunDuration, float wallDistance)
{
    WallPinStunDuration = Mathf.Max(0f, stunDuration);
    WallPinDistance = Mathf.Max(0f, wallDistance);
}
    public void SetMagneticNails(float homingRadius,float turningSpeed)
    {
    MagneticHomingRadius = Mathf.Max(0f, homingRadius);
    MagneticTurningSpeed = Mathf.Max(0f, turningSpeed);
    }

    public void SetKnockback(float chance, float distance)
{
    KnockbackChance = Mathf.Clamp01(chance);
    KnockbackDistance = Mathf.Max(0f, distance);
}

    // melee skills related
    
    public void SetFullSpinDamageMultiplier(float multiplier)
    {
        FullSpinDamageMultiplier = Mathf.Max(0f, multiplier);
    }

    public void SetDeflectUnlocked(bool unlocked)
    {
        IsDeflectUnlocked = unlocked;
    }

    // player skills related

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
    public void SetDamageDealtMultiplier(float multiplier)
{
    DamageDealtMultiplier = Mathf.Max(0f, multiplier);
}

public void SetDamageTakenMultiplier(float multiplier)
{
    DamageTakenMultiplier = Mathf.Max(0f, multiplier);
}   
    public void SetSpecialCooldownReduction(float reduction)
    {
        SpecialCooldownReduction = Mathf.Max(0f, reduction);
    }

    public void SetDashCooldownReduction(float reduction)
    {
        DashCooldownReduction = Mathf.Max(0f, reduction);
    }

    public void SetDefenseMultiplier(float multiplier)
{
    DefenseMultiplier = Mathf.Max(0f, multiplier);

    if (playerHealth != null)
    {
        playerHealth.SetDefenseMultiplier(DefenseMultiplier);
    }
}   

    public void SetXPMultiplier(float multiplier)
{
    XPMultiplier = Mathf.Max(1f, multiplier);
}
    
    
    // getters and setters for skill levels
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
