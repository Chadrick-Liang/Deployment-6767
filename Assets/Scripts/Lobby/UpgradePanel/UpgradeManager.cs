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

        readonly Dictionary<string, int> owned = new();

        /// <summary>Fires on any purchase, import, or Ram balance change.</summary>
        public event Action Changed;
        /// <summary>Fires after a successful purchase: (upgrade, new tier).</summary>
        public event Action<UpgradeDefinition, int> Purchased;

        public UpgradeTreeDefinition Tree => tree;
        public int Ram => RAMManager.Instance != null ? RAMManager.Instance.CurrentRAM : 0;

        void OnEnable()
        {
            Subscribe();
        }

        void Start()
        {
            // RAMManager may not exist yet when OnEnable runs on scene load, so try again here.
            Subscribe();
            Changed?.Invoke();
        }

        void OnDisable()
        {
            if (RAMManager.Instance != null)
                RAMManager.Instance.OnRAMChanged -= HandleRAMChanged;
        }
        void Subscribe()
        {
            if (RAMManager.Instance == null) return;
            RAMManager.Instance.OnRAMChanged -= HandleRAMChanged; // avoid double-subscribing
            RAMManager.Instance.OnRAMChanged += HandleRAMChanged;
        }
        void HandleRAMChanged(int newRam) => Changed?.Invoke();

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

        public bool CanAfford(int cost) =>
        RAMManager.Instance != null && RAMManager.Instance.CurrentRAM >= cost;

        /// <summary>Buys the next tier of this upgrade, if there is one and it's affordable.</summary>
        public bool TryPurchase(UpgradeDefinition def)
        {
            int current = GetTier(def);
            if (current >= def.MaxTier) return false;
            if (RAMManager.Instance == null) return false;

            int cost = def.tiers[current].ramCost;

            // TrySpendRAM rejects 0, so let free tiers through without spending.
            if (cost > 0 && !RAMManager.Instance.TrySpendRAM(cost)) return false;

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
