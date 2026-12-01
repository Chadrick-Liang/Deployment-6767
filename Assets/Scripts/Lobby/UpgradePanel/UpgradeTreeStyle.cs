using System;
using UnityEngine;

namespace LobbyUpgrades
{
    public enum NodeState { Locked, Available, Purchased }

    /// <summary>Shared colours. Group accent colours come from UpgradeGroupDefinition.</summary>
    [Serializable]
    public class UpgradeTreeStyle
    {
        public Color lockedFill = new Color(0.12f, 0.12f, 0.13f, 1f);
        public Color lockedOutline = new Color(0.35f, 0.36f, 0.38f, 1f);
        public Color lockedText = new Color(0.5f, 0.5f, 0.52f, 1f);
        public Color lockedLine = new Color(0.28f, 0.29f, 0.31f, 1f);
        public Color ownedText = Color.white;
        [Range(0f, 1f)] public float availableFillAlpha = 0.2f;

        public Color wire = new Color(0.4f, 0.42f, 0.45f, 1f);

        public Color costNormal = Color.white;
        public Color costInsufficient = new Color(0.93f, 0.35f, 0.32f, 1f);
    }
}
