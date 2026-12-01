using UnityEngine;

namespace LobbyUpgrades
{
    /// <summary>A bus on the board: Player, Wrench, Nail Gun... Owns the accent colour.</summary>
    [CreateAssetMenu(menuName = "Lobby Upgrades/Upgrade Group", fileName = "NewUpgradeGroup")]
    public class UpgradeGroupDefinition : ScriptableObject
    {
        public string displayName = "Player upgrades";
        public Color accent = new Color(0.11f, 0.62f, 0.46f, 1f);
    }
}
