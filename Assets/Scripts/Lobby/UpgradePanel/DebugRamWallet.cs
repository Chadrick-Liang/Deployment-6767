using UnityEngine;

namespace LobbyUpgrades
{
    /// <summary>Stand-in wallet for testing the panel before it's hooked up to real Ram.</summary>
    public class DebugRamWallet : RamWallet
    {
        [SerializeField] int ram = 500;

        public override int Ram => ram;

        public override bool TrySpend(int amount)
        {
            if (amount < 0 || amount > ram) return false;
            ram -= amount;
            RaiseChanged();
            return true;
        }

        [ContextMenu("Add 100 Ram")]
        void Add100()
        {
            ram += 100;
            RaiseChanged();
        }
    }
}
