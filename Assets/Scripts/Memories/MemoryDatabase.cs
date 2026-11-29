using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ordered list of every memory in the game. Order = slot order in the pause menu.
/// Create via Assets > Create > Memories > Memory Database.
/// </summary>
[CreateAssetMenu(fileName = "MemoryDatabase", menuName = "Memories/Memory Database")]
public class MemoryDatabase : ScriptableObject
{
    [SerializeField] private List<MemoryData> memories = new List<MemoryData>();

    public IReadOnlyList<MemoryData> Memories => memories;
    public int Count => memories.Count;

    public MemoryData Get(int index) =>
        index >= 0 && index < memories.Count ? memories[index] : null;

    public MemoryData FindById(string id)
    {
        foreach (MemoryData m in memories)
            if (m != null && m.Id == id) return m;
        return null;
    }
}
