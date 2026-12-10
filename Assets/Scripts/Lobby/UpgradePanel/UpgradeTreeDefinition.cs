using UnityEngine;

namespace LobbyUpgrades
{
    /// <summary>
    /// Ordered list of every upgrade. Groups appear top to bottom in the order they first
    /// show up in the list; rows within a group follow list order.
    /// </summary>
    [CreateAssetMenu(menuName = "Lobby Upgrades/Upgrade Tree", fileName = "UpgradeTree")]
    public class UpgradeTreeDefinition : ScriptableObject
    {
        public UpgradeDefinition[] upgrades;
    }
}
