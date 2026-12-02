using System;
using UnityEngine;

namespace LobbyUpgrades
{
    [Serializable]
    public struct UpgradeTier
    {
        [TextArea(1, 3)] public string description;
        [Min(0)] public int ramCost;
    }

    /// <summary>One upgrade type (e.g. Defense) with N sequential tiers.</summary>
    [CreateAssetMenu(menuName = "Lobby Upgrades/Upgrade", fileName = "NewUpgrade")]
    public class UpgradeDefinition : ScriptableObject
    {
        [Tooltip("Stable key used for saving. Falls back to the asset name if empty.")]
        [SerializeField] string id;

        [Tooltip("Shown in the detail card, e.g. 'Wrench attack'. Must be unambiguous across groups.")]
        public string displayName = "Defense";

        [Tooltip("Short text printed on the trace, e.g. 'Attack'. Falls back to Display Name.")]
        public string traceLabel;

        public UpgradeGroupDefinition group;
        public UpgradeTier[] tiers = new UpgradeTier[5];

        [Header("Effect")]
        [Tooltip("Each tier bought raises this PlayerStats stat by one level (the 'x' in PlayerStats).")]
        public PlayerStatType stat = PlayerStatType.Defense;
        [Tooltip("Only counts while the player holds this weapon. Any = always.")]
        public UpgradeWeapon weapon = UpgradeWeapon.Any;

        public string Id => string.IsNullOrWhiteSpace(id) ? name : id;
        public string TraceLabel => string.IsNullOrWhiteSpace(traceLabel) ? displayName : traceLabel;
        public int MaxTier => tiers != null ? tiers.Length : 0;
    }
}
