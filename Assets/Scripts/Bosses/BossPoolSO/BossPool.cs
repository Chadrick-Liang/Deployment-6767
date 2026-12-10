using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tracks which bosses have been used this run. It's an asset, so it survives scene changes.
/// Picking a boss removes it from the pool; when the pool empties it refills.
/// Resets when the Reset Scene Name scene (default "Lobby") loads.
/// </summary>
[CreateAssetMenu(fileName = "BossPool", menuName = "Game/Boss Pool")]
public sealed class BossPool : ScriptableObject
{
    [SerializeField] List<BossEntry> bosses = new List<BossEntry>();

    [Tooltip("Loading a scene with this name refills the pool (start of a new run).")]
    [SerializeField] string resetSceneName = "Lobby";

    // Runtime only, not saved to the asset.
    [NonSerialized] readonly HashSet<MobBase> used = new HashSet<MobBase>();

    void OnEnable()
    {
        // Stop Unity unloading this asset (and losing its state) when no loaded scene uses it.
        hideFlags |= HideFlags.DontUnloadUnusedAsset;

        SceneManager.sceneLoaded -= OnSceneLoaded; // avoid double subscription
        SceneManager.sceneLoaded += OnSceneLoaded;
        ResetPool();
    }

    void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == resetSceneName) ResetPool();
    }

    /// <summary>Make every boss available again.</summary>
    public void ResetPool() => used.Clear();

    /// <summary>
    /// Picks a boss (weighted) from those not yet used and removes it from the pool.
    /// Once the last one is taken, the pool refills. Returns null if no valid boss is configured.
    /// </summary>
    public MobBase PickBoss(System.Random rng)
    {
        MobBase pick = Roll(rng);

        // Safety net: nothing left to roll but some bosses are marked used (e.g. list edited mid-run), so refill and retry.
        if (pick == null && used.Count > 0)
        {
            used.Clear();
            pick = Roll(rng);
        }
        if (pick == null) return null;

        used.Add(pick);
        if (!HasAvailable()) used.Clear(); // that was the last one -> refill

        return pick;
    }

    MobBase Roll(System.Random rng)
    {
        float total = 0f;
        foreach (BossEntry b in bosses)
            if (IsAvailable(b)) total += b.weight;
        if (total <= 0f) return null;

        float roll = (float)rng.NextDouble() * total;
        MobBase last = null;
        foreach (BossEntry b in bosses)
        {
            if (!IsAvailable(b)) continue;
            last = b.prefab;
            roll -= b.weight;
            if (roll <= 0f) return b.prefab;
        }
        return last;
    }

    bool HasAvailable()
    {
        foreach (BossEntry b in bosses)
            if (IsAvailable(b)) return true;
        return false;
    }

    bool IsAvailable(BossEntry b) =>
        b != null && b.prefab != null && b.weight > 0f && !used.Contains(b.prefab);
}