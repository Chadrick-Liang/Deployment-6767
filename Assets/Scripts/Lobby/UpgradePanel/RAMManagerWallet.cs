using UnityEngine;

namespace LobbyUpgrades
{
    /// <summary>
    /// Real wallet for the upgrade panel: reads and spends RAM through RAMManager,
    /// which also saves the new balance via SaveManager.
    /// </summary>
    public class RAMManagerWallet : RamWallet
    {
        public override int Ram => RAMManager.Instance != null ? RAMManager.Instance.CurrentRAM : 0;

        public override bool TrySpend(int amount)
        {
            if (RAMManager.Instance == null)
            {
                Debug.LogError("[RAMManagerWallet] No RAMManager found!");
                return false;
            }
            if (amount == 0) return true; // RAMManager rejects 0, but free tiers should still be buyable
            return RAMManager.Instance.TrySpendRAM(amount);
        }

        void OnEnable()
        {
            if (RAMManager.Instance != null) RAMManager.Instance.OnRAMChanged += HandleRAMChanged;
        }

        void Start()
        {
            // RAMManager may not have existed yet in OnEnable; subscribe again safely.
            if (RAMManager.Instance != null)
            {
                RAMManager.Instance.OnRAMChanged -= HandleRAMChanged;
                RAMManager.Instance.OnRAMChanged += HandleRAMChanged;
            }
            RaiseChanged();
        }

        void OnDisable()
        {
            if (RAMManager.Instance != null) RAMManager.Instance.OnRAMChanged -= HandleRAMChanged;
        }

        void HandleRAMChanged(int _) => RaiseChanged();
    }
}
