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
///
/// Level = base level (Starting Levels below, or carried from the previous stage) + lobby RAM upgrades
/// (each tier bought = +1 level, read from SaveManager; weapon-specific upgrades only count for the weapon
/// in hand), capped at Max Level.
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
    private WeaponShoot weaponShoot;

    // Extra levels from lobby RAM upgrades, indexed by (int)PlayerStatType.
    private readonly int[] upgradeLevels = new int[Enum.GetValues(typeof(PlayerStatType)).Length];

    // Damage stat can be fractional (3.5) but IDamageable takes ints. The leftover fraction
    // carries into the next attack, so 3.5 deals 3, 4, 3, 4... (averages exactly 3.5).
    private float damageRemainder;

    // ---- Stat values (from the final level: base + lobby upgrades) ----
    public float Defense => GetLevel(PlayerStatType.Defense);
    public int MaxHealth => 50 + 7 * (GetLevel(PlayerStatType.Health) - 1);
    public float AttackDamage =>
    (weaponShoot != null && weaponShoot.CurrentWeapon != null
        ? weaponShoot.CurrentWeapon.damage
        : 1)
    + 0.5f * (GetLevel(PlayerStatType.AttackDamage) - 1); // base damage + 0.5 per level
    public float AttackSpeed => 2f + 0.25f * (GetLevel(PlayerStatType.AttackSpeed) - 1);
    public float MovementSpeed => 1f + 0.25f * (GetLevel(PlayerStatType.MovementSpeed) - 1);

    void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();
        playerMovement = GetComponent<PlayerMovement>();
        weaponShoot = GetComponentInChildren<WeaponShoot>(true);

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

        ReadUpgradeLevels();
        ApplyDefense();
        ApplyHealth(playSound: false);
        ApplyMovementSpeed();
    }

    void OnEnable()
    {
        if (weaponShoot != null) weaponShoot.OnWeaponChanged += HandleWeaponChanged;
    }

    void OnDisable()
    {
        if (weaponShoot != null) weaponShoot.OnWeaponChanged -= HandleWeaponChanged;
    }

    // Weapon-specific upgrades (nail gun / wrench) follow the weapon in hand.
    private void HandleWeaponChanged() => RefreshUpgradeLevels();

    // ---------------------------------------------------------------- lobby upgrades

    /// <summary>
    /// Re-reads the lobby RAM upgrades (after buying one, or when the weapon changes) and applies any
    /// level changes.
    /// </summary>
    public void RefreshUpgradeLevels()
    {
        int[] before = new int[upgradeLevels.Length];
        foreach (PlayerStatType stat in Enum.GetValues(typeof(PlayerStatType)))
            before[(int)stat] = GetLevel(stat);

        ReadUpgradeLevels();

        foreach (PlayerStatType stat in Enum.GetValues(typeof(PlayerStatType)))
        {
            int level = GetLevel(stat);
            if (level == before[(int)stat]) continue;
            ApplyStat(stat, playSound: level > before[(int)stat]);
            OnStatLevelChanged.Invoke(stat, level);
        }
    }

    private void ReadUpgradeLevels()
    {
        Array.Clear(upgradeLevels, 0, upgradeLevels.Length);
        if (SaveManager.Instance == null) return;

        UpgradeWeapon weapon = CurrentWeaponKind();
        foreach (PlayerStatType stat in Enum.GetValues(typeof(PlayerStatType)))
            upgradeLevels[(int)stat] = SaveManager.Instance.GetUpgradeLevels(stat, weapon);
    }

    // The weapon in hand; before the weapon script has picked one, the run's weapon.
    private UpgradeWeapon CurrentWeaponKind()
    {
        WeaponData weapon = weaponShoot != null ? weaponShoot.CurrentWeapon : null;
        if (weapon == null) weapon = CurrentRun.Weapon;

        if (weapon is RangedWeaponData) return UpgradeWeapon.NailGun;
        if (weapon is MeleeWeaponData) return UpgradeWeapon.Wrench;
        return UpgradeWeapon.Any;
    }

    private static int SavedLevel(int[] saved, PlayerStatType stat, int fallback)
    {
        int i = (int)stat;
        return i < saved.Length ? Mathf.Clamp(saved[i], MinLevel, MaxLevel) : fallback;
    }

    /// <summary>The stat's level: base + lobby upgrades, capped at Max Level. This is the 'x' in the formulas.</summary>
    public int GetLevel(PlayerStatType stat) =>
        Mathf.Clamp(GetBaseLevel(stat) + upgradeLevels[(int)stat], MinLevel, MaxLevel);

    /// <summary>The level without lobby upgrades (what's carried between stages; upgrades are re-added each stage).</summary>
    public int GetBaseLevel(PlayerStatType stat) => stat switch
    {
        PlayerStatType.Defense => defenseLevel,
        PlayerStatType.Health => healthLevel,
        PlayerStatType.AttackDamage => attackDamageLevel,
        PlayerStatType.AttackSpeed => attackSpeedLevel,
        PlayerStatType.MovementSpeed => movementSpeedLevel,
        _ => throw new ArgumentOutOfRangeException(nameof(stat))
    };

    /// <summary>Extra levels this stat gets from lobby RAM upgrades (before the Max Level cap).</summary>
    public int GetUpgradeLevel(PlayerStatType stat) => upgradeLevels[(int)stat];

    public bool IsMaxed(PlayerStatType stat) => GetLevel(stat) >= MaxLevel;

    /// <summary>Raises a stat by one level. Returns false if it is already maxed.</summary>
    public bool TryUpgrade(PlayerStatType stat)
    {
        if (IsMaxed(stat)) return false;
        SetLevel(stat, GetLevel(stat) + 1);
        return true;
    }

    /// <summary>Sets the stat's final level (lobby upgrades included) by adjusting its base level.</summary>
    public void SetLevel(PlayerStatType stat, int level)
    {
        level = Mathf.Clamp(level, MinLevel, MaxLevel);
        if (level == GetLevel(stat)) return;

        int baseLevel = Mathf.Clamp(level - upgradeLevels[(int)stat], MinLevel, MaxLevel);
        switch (stat)
        {
            case PlayerStatType.Defense: defenseLevel = baseLevel; break;
            case PlayerStatType.Health: healthLevel = baseLevel; break;
            case PlayerStatType.AttackDamage: attackDamageLevel = baseLevel; break;
            case PlayerStatType.AttackSpeed: attackSpeedLevel = baseLevel; break;
            case PlayerStatType.MovementSpeed: movementSpeedLevel = baseLevel; break;
        }
        ApplyStat(stat, playSound: true);

        Debug.Log($"[PlayerStats] {stat} -> level {GetLevel(stat)}");
        OnStatLevelChanged.Invoke(stat, GetLevel(stat));
    }

    // Pushes a stat's new value to the component that uses it (damage and attack speed are read when used).
    private void ApplyStat(PlayerStatType stat, bool playSound)
    {
        switch (stat)
        {
            case PlayerStatType.Defense: ApplyDefense(); break;
            case PlayerStatType.Health: ApplyHealth(playSound); break;
            case PlayerStatType.MovementSpeed: ApplyMovementSpeed(); break;
        }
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
