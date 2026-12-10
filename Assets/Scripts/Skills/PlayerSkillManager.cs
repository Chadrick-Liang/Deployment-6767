
using System.Collections.Generic;
using UnityEngine;

public class PlayerSkillManager : MonoBehaviour
{
    private Dictionary<SkillData, int> skillLevels = new();
    private PlayerHealth playerHealth;


    // Runtime weapon modifiers

    // ranged skills related
    public int MultiNailCount { get; private set; }
    /// <summary>Damage of Multi-Nail's extra nails compared to the main one (1 = same).</summary>
    public float MultiNailExtraDamageMultiplier { get; private set; } = 1f;
    public int RicochetCount { get; private set; }
    public int PiercingCount { get; private set; }
    public float WallPinStunDuration { get; private set; }
    public float WallPinDistance { get; private set; } = 3f;
    public float MagneticHomingRadius { get; private set; }
    public float MagneticTurningSpeed { get; private set; }
    public float MagneticHomingChance { get; private set; }
    public float KnockbackChance { get; private set; }
    public float KnockbackDistance { get; private set; }


    // melee skills related

    public float FullSpinDamageMultiplier { get; private set; }
    public bool IsDeflectUnlocked { get; private set; }
    public int ElectricWrenchLevel { get; private set; }
    public float ElectricWrenchDamageBonus { get; private set; }
    public float ElectricWrenchStunDuration { get; private set; }
    public float ElectricWrenchRobotDamageBonus { get; private set; }
    public float DeflectedProjectileDamageMultiplier { get; private set; } = 1f;
    public float MeleeRangeBonus { get; private set; }
    public bool IsDualWrenchUnlocked { get; private set; }
    public float DualWrenchDamageMultiplier { get; private set; } = 1f;
    public float ElectricDualWrenchAttackSpeedMultiplier { get; private set; } = 1f;
    public bool IsElectricDualWrenchSynergyUnlocked =>
        ElectricWrenchLevel >= 3 && IsDualWrenchUnlocked;
    public float WrenchAttackSpeedMultiplier =>
        IsElectricDualWrenchSynergyUnlocked
            ? ElectricDualWrenchAttackSpeedMultiplier
            : 1f;

    // True while re-applying skills carried over from the previous stage (no sounds).
    private bool restoring;

    /// <summary>Every skill the player has, with its level.</summary>
    public IReadOnlyDictionary<SkillData, int> SkillLevels => skillLevels;

    // player skills related
    public int DashCount { get; private set; }
    private int appliedHealthBoostLevel; // changed for health boost skill
    /// <summary>Health Boost: extra HP healed on every level-up, added to the normal level-up heal.</summary>
    public int LevelUpHealBonus { get; private set; }
    public float DamageDealtMultiplier { get; private set; } = 1f;
    public float DamageTakenMultiplier { get; private set; } = 1f;
    public float SpecialCooldownReduction { get; private set; }
    public float DashCooldownReduction { get; private set; }
    public float DefenseMultiplier { get; private set; } = 1f;
    public float XPMultiplier { get; private set; } = 1f;

    private void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();

        // Looped from a boss via "Next Stage": re-apply the skills from the previous stage.
        RunState progress = CurrentRun.PlayerProgress;
        if (progress != null)
        {
            restoring = true;
            foreach (RunSkillEntry entry in progress.skills)
                SetSkillLevel(entry.skill, entry.level);
            restoring = false;
        }
    }

    // ranged skills related
    public void SetMultiNailCount(int count)
    {
        MultiNailCount = Mathf.Max(0, count);
    }

    public void SetMultiNailExtraDamageMultiplier(float multiplier)
    {
        MultiNailExtraDamageMultiplier = Mathf.Clamp01(multiplier);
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
    public void SetMagneticNails(
    float homingRadius,
    float turningSpeed,
    float homingChance)
{
    MagneticHomingRadius = Mathf.Max(0f, homingRadius);
    MagneticTurningSpeed = Mathf.Max(0f, turningSpeed);
    MagneticHomingChance = Mathf.Clamp01(homingChance);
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

    public void SetDeflectedProjectileDamageMultiplier(float multiplier)
    {
        DeflectedProjectileDamageMultiplier = Mathf.Max(1f, multiplier);
    }

    public void SetMeleeRangeBonus(float bonus)
    {
    MeleeRangeBonus = Mathf.Max(0f, bonus);
    }

    // player skills related

    public void SetDashCount(int count)
    {
        DashCount = Mathf.Max(0, count);
    }
    public void ApplyHealthBoost(int level, int healPerLevel, int levelUpHealPerLevel)
    {
    int levelsGained = Mathf.Max(0, level - appliedHealthBoostLevel);

    appliedHealthBoostLevel = level;

    // Passive: every level-up heals this much more (PlayerExperience). Also kept when restoring.
    LevelUpHealBonus = Mathf.Max(0, level) * Mathf.Max(0, levelUpHealPerLevel);

    // Don't heal when restoring skills from a previous stage.
    if (!restoring && playerHealth != null && levelsGained > 0)
    {
        playerHealth.Heal(levelsGained * healPerLevel);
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

    public void SetElectricWrench(
        int level,
        float damageBonus,
        float stunDuration,
        float robotDamageBonus,
        float dualWrenchAttackSpeedMultiplier)
    {
        ElectricWrenchLevel = Mathf.Clamp(level, 0, 3);
        ElectricWrenchDamageBonus = Mathf.Max(0f, damageBonus);
        ElectricWrenchStunDuration = Mathf.Max(0f, stunDuration);
        ElectricWrenchRobotDamageBonus = Mathf.Max(0f, robotDamageBonus);
        ElectricDualWrenchAttackSpeedMultiplier =
            Mathf.Max(1f, dualWrenchAttackSpeedMultiplier);
    }

    public void SetDualWrench(bool unlocked, float damageMultiplier)
    {
        IsDualWrenchUnlocked = unlocked;
        DualWrenchDamageMultiplier = unlocked
            ? Mathf.Max(1f, damageMultiplier)
            : 1f;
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
