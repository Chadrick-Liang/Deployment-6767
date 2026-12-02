using UnityEngine;

namespace LobbyUpgrades
{
    /// <summary>
    /// Ordered list of every upgrade. Sections appear top-to-bottom in the order
    /// their group is first encountered; rows follow list order within a group.
    /// </summary>
    [CreateAssetMenu(menuName = "Lobby Upgrades/Upgrade Tree", fileName = "UpgradeTree")]
    public class UpgradeTreeDefinition : ScriptableObject
    {
        public UpgradeDefinition[] upgrades;
    }
}
