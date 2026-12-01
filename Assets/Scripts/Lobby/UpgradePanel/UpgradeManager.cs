using System;
using System.Collections.Generic;
using UnityEngine;

namespace LobbyUpgrades
{
    /// <summary>
    /// Runtime source of truth: which tier of each upgrade is owned, and the rules
    /// for buying (strictly sequential, paid in Ram). Gameplay code should read
    /// GetTier() to apply stat boosts, and/or listen to Purchased.
    /// </summary>
    public class UpgradeManager : MonoBehaviour
    {
        [SerializeField] UpgradeTreeDefinition tree;
        [SerializeField] RamWallet wallet;

        readonly Dictionary<string, int> owned = new();

        /// <summary>Fires on any purchase, import, or Ram balance change.</summary>
        public event Action Changed;
        /// <summary>Fires after a successful purchase: (upgrade, new tier).</summary>
        public event Action<UpgradeDefinition, int> Purchased;

        public UpgradeTreeDefinition Tree => tree;
        public RamWallet Wallet => wallet;

        void OnEnable()
        {
            if (wallet != null) wallet.Changed += RaiseChanged;
        }

        void OnDisable()
        {
            if (wallet != null) wallet.Changed -= RaiseChanged;
        }

        void RaiseChanged() => Changed?.Invoke();

        public int GetTier(UpgradeDefinition def) =>
            owned.TryGetValue(def.Id, out var tier) ? tier : 0;

        public int TotalPurchased
        {
            get
            {
                int sum = 0;
                if (tree == null || tree.upgrades == null) return 0;
                foreach (var def in tree.upgrades) if (def != null) sum += GetTier(def);
                return sum;
            }
        }

        public int TotalTiers
        {
            get
            {
                int sum = 0;
                if (tree == null || tree.upgrades == null) return 0;
                foreach (var def in tree.upgrades) if (def != null) sum += def.MaxTier;
                return sum;
            }
        }

        public NodeState GetNodeState(UpgradeDefinition def, int tier)
        {
            int current = GetTier(def);
            if (tier <= current) return NodeState.Purchased;
            return tier == current + 1 ? NodeState.Available : NodeState.Locked;
        }

        public bool CanAfford(int cost) => wallet != null && wallet.Ram >= cost;

        /// <summary>Buys the next tier of this upgrade, if there is one and it's affordable.</summary>
        public bool TryPurchase(UpgradeDefinition def)
        {
            int current = GetTier(def);
            if (current >= def.MaxTier) return false;
            if (wallet == null || !wallet.TrySpend(def.tiers[current].ramCost)) return false;

            owned[def.Id] = current + 1;
            Purchased?.Invoke(def, current + 1);
            Changed?.Invoke();
            return true;
        }

        // Hooks for your save system.
        public Dictionary<string, int> ExportTiers() => new(owned);

        public void ImportTiers(IDictionary<string, int> data)
        {
            owned.Clear();
            if (tree != null && tree.upgrades != null && data != null)
            {
                foreach (var def in tree.upgrades)
                    if (def != null && data.TryGetValue(def.Id, out var tier))
                        owned[def.Id] = Mathf.Clamp(tier, 0, def.MaxTier);
            }
            Changed?.Invoke();
        }
    }
}
