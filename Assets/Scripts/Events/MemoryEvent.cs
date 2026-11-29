using UnityEngine;

/// <summary>An event channel that carries a memory (e.g. OnLoreRequested / OnLoreClosed).</summary>
[CreateAssetMenu(
    fileName = "NewMemoryEvent",
    menuName = "Events/Memory Event"
)]
public class MemoryEvent : GameEvent<MemoryData> { }
