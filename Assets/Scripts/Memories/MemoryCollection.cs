using System;
using System.Collections.Generic;

/// <summary>
/// Which memories the player has collected. Persists through <see cref="SaveManager"/>
/// (SaveData.collectedMemoryIds); if there's no SaveManager in the scene it still works for the session.
///
/// Future collection logic only needs: MemoryCollection.Collect(memoryData);
/// </summary>
public static class MemoryCollection
{
    /// <summary>Raised after a memory is newly collected.</summary>
    public static event Action<MemoryData> Collected;
    /// <summary>Raised whenever the collected set changes (collect, forget, reset).</summary>
    public static event Action Changed;

    // Fallback when no SaveManager exists (e.g. testing a scene on its own).
    private static readonly HashSet<string> sessionIds = new HashSet<string>();

    private static List<string> SavedIds
    {
        get
        {
            SaveManager sm = SaveManager.Instance;
            if (sm == null || sm.Data == null) return null;
            if (sm.Data.collectedMemoryIds == null) sm.Data.collectedMemoryIds = new List<string>();
            return sm.Data.collectedMemoryIds;
        }
    }

    public static bool IsCollected(MemoryData memory)
    {
        if (memory == null) return false;
        if (memory.collectedByDefault) return true;
        if (string.IsNullOrEmpty(memory.Id)) return false;

        List<string> saved = SavedIds;
        return saved != null ? saved.Contains(memory.Id) : sessionIds.Contains(memory.Id);
    }

    /// <summary>Marks a memory collected and saves. Returns false if it was already collected.</summary>
    public static bool Collect(MemoryData memory)
    {
        if (memory == null || string.IsNullOrEmpty(memory.Id) || IsCollected(memory)) return false;

        List<string> saved = SavedIds;
        if (saved != null)
        {
            saved.Add(memory.Id);
            SaveManager.Instance.SaveGame();
        }
        else
        {
            sessionIds.Add(memory.Id);
        }

        Collected?.Invoke(memory);
        Changed?.Invoke();
        return true;
    }

    public static void Forget(MemoryData memory)
    {
        if (memory == null || string.IsNullOrEmpty(memory.Id)) return;

        List<string> saved = SavedIds;
        if (saved != null) { if (saved.Remove(memory.Id)) SaveManager.Instance.SaveGame(); }
        else sessionIds.Remove(memory.Id);

        Changed?.Invoke();
    }

    public static void ResetAll()
    {
        List<string> saved = SavedIds;
        if (saved != null) { saved.Clear(); SaveManager.Instance.SaveGame(); }
        sessionIds.Clear();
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
