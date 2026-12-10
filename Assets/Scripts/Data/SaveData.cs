using System;
using System.Collections.Generic;

[Serializable]
public class SaveData
{
    public int ram;
    /// <summary>Lobby RAM upgrades the player has bought (one entry per upgrade with at least one tier).</summary>
    public List<SavedUpgrade> upgrades = new List<SavedUpgrade>();
    /// <summary>Player colour variants unlocked by beating the final boss (ids from PlayerColorVariants). "default" is always owned.</summary>
    public List<string> unlockedColorVariants = new List<string>();
    /// <summary>Colour variant the player picked at the lobby Skin Change Pod.</summary>
    public string selectedColorVariant = "default";
    /// <summary>Loops cleared since the final boss was last beaten (CurrentRun). Kept through deaths.</summary>
    public int loopCount;
}

/// <summary>Which weapon a lobby upgrade applies to.</summary>
public enum UpgradeWeapon
{
    Any,
    NailGun,
    Wrench
}

/// <summary>
/// One lobby upgrade: how many tiers are owned and which stat they raise. Tier 1 is owned from the start;
/// each tier bought after that adds +1 level to the stat. The stat and weapon are stored too, so the
/// bonuses can be read without loading the upgrade tree assets.
/// </summary>
[Serializable]
public class SavedUpgrade
{
    public string id;
    public int tier;
    public PlayerStatType stat;
    public UpgradeWeapon weapon;
}
