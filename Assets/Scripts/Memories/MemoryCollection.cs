using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Which memories the player has collected IN THE CURRENT RUN.
/// Memories are not saved: every new run (CurrentRun.StartNew) starts at 0, so all of them have to be
/// found within one run to unlock the final boss.
///
/// Future collection logic only needs: MemoryCollection.Collect(memoryData);
/// </summary>
public static class MemoryCollection
{
    /// <summary>Raised after a memory is newly collected.</summary>
    public static event Action<MemoryData> Collected;
    /// <summary>Raised whenever the collected set changes (collect, forget, reset).</summary>
    public static event Action Changed;

    private static readonly HashSet<string> runIds = new HashSet<string>();

    // Statics survive between Play sessions when domain reload is off: start each Play with none.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        runIds.Clear();
        Collected = null;
        Changed = null;
    }

    public static bool IsCollected(MemoryData memory)
    {
        if (memory == null) return false;
        if (memory.collectedByDefault) return true;
        if (string.IsNullOrEmpty(memory.Id)) return false;
        return runIds.Contains(memory.Id);
    }

    /// <summary>Marks a memory collected for this run. Returns false if it was already collected.</summary>
    public static bool Collect(MemoryData memory)
    {
        if (memory == null || string.IsNullOrEmpty(memory.Id) || IsCollected(memory)) return false;

        runIds.Add(memory.Id);
        Collected?.Invoke(memory);
        Changed?.Invoke();
        return true;
    }

    public static void Forget(MemoryData memory)
    {
        if (memory == null || string.IsNullOrEmpty(memory.Id)) return;
        if (runIds.Remove(memory.Id)) Changed?.Invoke();
    }

    /// <summary>Clears every collected memory (called when a new run starts).</summary>
    public static void ResetAll()
    {
        runIds.Clear();
        Changed?.Invoke();
    }

    public static int CountCollected(MemoryDatabase db)
    {
        if (db == null) return 0;
        int n = 0;
        foreach (MemoryData m in db.Memories) if (IsCollected(m)) n++;
        return n;
    }
}
