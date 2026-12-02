using System;
using UnityEngine;

namespace LobbyUpgrades
{
    /// <summary>
    /// Thin bridge to your game's Ram resource. Derive from this (or write a small
    /// adapter component that derives from it) and assign it to the UpgradeManager.
    /// </summary>
    public abstract class RamWallet : MonoBehaviour
    {
        public abstract int Ram { get; }
        public abstract bool TrySpend(int amount);

        public event Action Changed;
        protected void RaiseChanged() => Changed?.Invoke();
    }
}
