using System;
using UnityEngine;
using UnityEngine.Events;

public enum PlayerStatType
{
    Defense,
    Health,
    AttackDamage,
    AttackSpeed,
    MovementSpeed
}

/// <summary>
/// Levelled player stats (each stat goes from level 1 to 5 on its own). x = the stat's level:
///   Defense       -> x, giving x / (x + 5) damage reduction (applied by PlayerHealth)
///   Health        -> 50 + 7(x - 1) max HP
///   Attack Damage -> 3 + 0.5(x - 1) per hit
///   Attack Speed  -> 2 + 0.5(x - 1) attacks per second (melee swing length = 1 / this)
///   Move Speed    -> 1 + 0.25(x - 1) x PlayerMovement's Move Speed
/// Damage and attack speed replace the weapon assets' own damage / attackRate. Put it on the player ROOT,
/// next to PlayerHealth.
/// </summary>
[RequireComponent(typeof(PlayerHealth))]
public class PlayerStats : MonoBehaviour
{
    public const int MinLevel = 1;
    public const int MaxLevel = 5;

    [Header("Starting Levels (1-5)")]
    [SerializeField, Range(MinLevel, MaxLevel)] private int defenseLevel = 1;
    [SerializeField, Range(MinLevel, MaxLevel)] private int healthLevel = 1;
    [SerializeField, Range(MinLevel, MaxLevel)] private int attackDamageLevel = 1;
    [SerializeField, Range(MinLevel, MaxLevel)] private int attackSpeedLevel = 1;
    [SerializeField, Range(MinLevel, MaxLevel)] private int movementSpeedLevel = 1;

    [Header("Events")]
    [Tooltip("Invoked with (stat, new level) whenever a stat level changes.")]
    public UnityEvent<PlayerStatType, int> OnStatLevelChanged = new();

    private PlayerHealth playerHealth;
    private PlayerMovement playerMovement;

    // Damage stat can be fractional (3.5) but IDamageable takes ints. The leftover fraction
    // carries into the next attack, so 3.5 deals 3, 4, 3, 4... (averages exactly 3.5).
    private float damageRemainder;

    // ---- Stat values ----
    public float Defense => defenseLevel;
    public int MaxHealth => 50 + 7 * (healthLevel - 1);
    public float AttackDamage => 3f + 0.5f * (attackDamageLevel - 1);
    public float AttackSpeed => 2f + 0.5f * (attackSpeedLevel - 1);
    public float MovementSpeed => 1f + 0.25f * (movementSpeedLevel - 1);

    void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();
        playerMovement = GetComponent<PlayerMovement>();

        // Looped from a boss via "Next Stage": keep the previous stage's stat levels.
        int[] saved = CurrentRun.PlayerProgress?.statLevels;
        if (saved != null)
        {
            defenseLevel = SavedLevel(saved, PlayerStatType.Defense, defenseLevel);
            healthLevel = SavedLevel(saved, PlayerStatType.Health, healthLevel);
            attackDamageLevel = SavedLevel(saved, PlayerStatType.AttackDamage, attackDamageLevel);
            attackSpeedLevel = SavedLevel(saved, PlayerStatType.AttackSpeed, attackSpeedLevel);
            movementSpeedLevel = SavedLevel(saved, PlayerStatType.MovementSpeed, movementSpeedLevel);
        }

        ApplyDefense();
        ApplyHealth(playSound: false);
        ApplyMovementSpeed();
    }

    private static int SavedLevel(int[] saved, PlayerStatType stat, int fallback)
    {
        int i = (int)stat;
        return i < saved.Length ? Mathf.Clamp(saved[i], MinLevel, MaxLevel) : fallback;
    }

    public int GetLevel(PlayerStatType stat) => stat switch
    {
        PlayerStatType.Defense => defenseLevel,
        PlayerStatType.Health => healthLevel,
        PlayerStatType.AttackDamage => attackDamageLevel,
        PlayerStatType.AttackSpeed => attackSpeedLevel,
        PlayerStatType.MovementSpeed => movementSpeedLevel,
        _ => throw new ArgumentOutOfRangeException(nameof(stat))
    };

    public bool IsMaxed(PlayerStatType stat) => GetLevel(stat) >= MaxLevel;

    /// <summary>Raises a stat by one level. Returns false if it is already maxed.</summary>
    public bool TryUpgrade(PlayerStatType stat)
    {
        if (IsMaxed(stat)) return false;
        SetLevel(stat, GetLevel(stat) + 1);
        return true;
    }

    public void SetLevel(PlayerStatType stat, int level)
    {
        level = Mathf.Clamp(level, MinLevel, MaxLevel);
        if (level == GetLevel(stat)) return;

        switch (stat)
        {
            case PlayerStatType.Defense:
                defenseLevel = level;
                ApplyDefense();
                break;
            case PlayerStatType.Health:
                healthLevel = level;
                ApplyHealth(playSound: true);
                break;
            case PlayerStatType.AttackDamage:
                attackDamageLevel = level;
                break;
            case PlayerStatType.AttackSpeed:
                attackSpeedLevel = level;
                break;
            case PlayerStatType.MovementSpeed:
                movementSpeedLevel = level;
                ApplyMovementSpeed();
                break;
        }

        Debug.Log($"[PlayerStats] {stat} -> level {level}");
        OnStatLevelChanged.Invoke(stat, level);
    }

    /// <summary>
    /// Whole damage for one attack: AttackDamage x multiplier, with the fractional part carried
    /// over to the next call. Call once per attack.
    /// </summary>
    public int RollAttackDamage(float multiplier = 1f)
    {
        float total = AttackDamage * Mathf.Max(0f, multiplier) + damageRemainder;
        int whole = Mathf.FloorToInt(total + 0.0001f);
        damageRemainder = Mathf.Max(0f, total - whole);
        return whole;
    }

    private void ApplyDefense()
    {
        if (playerHealth != null) playerHealth.SetDefense(Defense);
    }

    private void ApplyHealth(bool playSound)
    {
        if (playerHealth != null) playerHealth.SetBaseMaxHealth(MaxHealth, playSound);
    }

    private void ApplyMovementSpeed()
    {
        if (playerMovement != null) playerMovement.SetSpeedMultiplier(MovementSpeed);
    }

    [ContextMenu("Test: Upgrade All Stats")]
    private void TestUpgradeAll()
    {
        foreach (PlayerStatType stat in Enum.GetValues(typeof(PlayerStatType)))
            TryUpgrade(stat);
    }
}
