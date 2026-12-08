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

        [Header("Reset")]
        [Tooltip("When the Reset button is used, also give back the RAM that was spent on upgrades.")]
        [SerializeField] bool refundRamOnReset = false;

        readonly Dictionary<string, int> owned = new();

        /// <summary>Fires on any purchase, import, or Ram balance change.</summary>
        public event Action Changed;
        /// <summary>Fires after a successful purchase: (upgrade, new tier).</summary>
        public event Action<UpgradeDefinition, int> Purchased;

        public UpgradeTreeDefinition Tree => tree;

        /// <summary>Goes up every time the upgrades are reset (lets the panel notice, even while it is closed).</summary>
        public int ResetCount { get; private set; }
        public int Ram => RAMManager.Instance != null ? RAMManager.Instance.CurrentRAM : 0;

        void OnEnable()
        {
            Subscribe();
        }

        void Start()
        {
            // RAMManager may not exist yet when OnEnable runs on scene load, so try again here.
            Subscribe();
            LoadFromSave();
            Changed?.Invoke();
        }

        // ---- Saving: owned tiers live in SaveManager's save file so they survive runs and restarts.

        void LoadFromSave()
        {
            if (SaveManager.Instance == null || SaveManager.Instance.Data == null) return;

            var saved = new Dictionary<string, int>();
            foreach (SavedUpgrade u in SaveManager.Instance.Data.upgrades)
                if (u != null && !string.IsNullOrEmpty(u.id)) saved[u.id] = u.tier;

            ImportTiers(saved);
            SaveToSave();   // rewrites each entry's stat / weapon in case the upgrade assets changed
        }

        void SaveToSave()
        {
            if (SaveManager.Instance == null || tree == null || tree.upgrades == null) return;

            var list = new List<SavedUpgrade>();
            foreach (var def in tree.upgrades)
            {
                if (def == null) continue;
                int tier = GetTier(def);
                if (tier <= 0) continue;
                list.Add(new SavedUpgrade { id = def.Id, tier = tier, stat = def.stat, weapon = def.weapon });
            }
            SaveManager.Instance.SetUpgrades(list);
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

        /// <summary>
        /// Tiers every upgrade starts with. Tier 1 = the stat's level 1, which the player always has, so it's
        /// owned from the start; buying tier 2 gives level 2, and so on.
        /// </summary>
        public const int StartingTier = 1;

        public int GetTier(UpgradeDefinition def) =>
            owned.TryGetValue(def.Id, out var tier) ? tier : Mathf.Min(StartingTier, def.MaxTier);

        /// <summary>Tiers every upgrade gets for free (level 1 of each stat), which don't count as bought.</summary>
        int FreeTiers(UpgradeDefinition def) => Mathf.Min(StartingTier, def.MaxTier);

        /// <summary>Tiers bought with RAM, not counting the free starting tier of each upgrade.</summary>
        public int TotalPurchased
        {
            get
            {
                int sum = 0;
                if (tree == null || tree.upgrades == null) return 0;
                foreach (var def in tree.upgrades) if (def != null) sum += GetTier(def) - FreeTiers(def);
                return sum;
            }
        }

        /// <summary>Tiers that can be bought, not counting the free starting tier of each upgrade.</summary>
        public int TotalTiers
        {
            get
            {
                int sum = 0;
                if (tree == null || tree.upgrades == null) return 0;
                foreach (var def in tree.upgrades) if (def != null) sum += def.MaxTier - FreeTiers(def);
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
            SaveToSave();

            // The lobby's player gets the new level straight away (runs read it from the save).
            PlayerStats stats = FindFirstObjectByType<PlayerStats>();
            if (stats != null) stats.RefreshUpgradeLevels();

            Purchased?.Invoke(def, current + 1);
            Changed?.Invoke();
            return true;
        }

        /// <summary>
        /// Puts every upgrade back at its starting tier (level 1), saves, and updates the panel and the
        /// lobby player's stats straight away. Optionally refunds the RAM that was spent.
        /// </summary>
        public void ResetAllUpgrades()
        {
            int refund = refundRamOnReset ? RamSpentOnUpgrades() : 0;

            owned.Clear();      // GetTier falls back to StartingTier
            ResetCount++;
            SaveToSave();       // rewrites every upgrade at tier 1 in the save file

            if (refund > 0 && RAMManager.Instance != null)
                RAMManager.Instance.AddRAM(refund);

            // Drops the lobby player's stat bonuses now (runs read the save, so they start clean too).
            PlayerStats stats = FindFirstObjectByType<PlayerStats>();
            if (stats != null) stats.RefreshUpgradeLevels();

            Changed?.Invoke();

            if (refund > 0) Debug.Log($"[UpgradeManager] Lobby upgrades reset to level 1. Refunded {refund} RAM.");
            else Debug.Log("[UpgradeManager] Lobby upgrades reset to level 1.");
        }

        // Buying tier t+1 costs tiers[t], so an upgrade at tier T has paid tiers[StartingTier .. T-1].
        int RamSpentOnUpgrades()
        {
            int total = 0;
            if (tree == null || tree.upgrades == null) return 0;

            foreach (var def in tree.upgrades)
            {
                if (def == null) continue;
                int tier = GetTier(def);
                for (int i = StartingTier; i < tier && i < def.tiers.Length; i++)
                    total += def.tiers[i].ramCost;
            }
            return total;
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
                        owned[def.Id] = Mathf.Clamp(tier, Mathf.Min(StartingTier, def.MaxTier), def.MaxTier);
            }
            Changed?.Invoke();
        }
    }
}
