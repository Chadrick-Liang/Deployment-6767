using UnityEngine;

/// <summary>
/// One memory (static content). Create via Assets > Create > Memories > Memory.
/// Runtime state (collected / active) lives in <see cref="MemoryCollection"/> and the UI, not here,
/// so editing assets in Play Mode never leaks "collected" into the project.
/// </summary>
[CreateAssetMenu(fileName = "Memory", menuName = "Memories/Memory")]
public class MemoryData : ScriptableObject
{
    [Tooltip("Stable save key. Auto-filled with the asset GUID; don't change once players have saves.")]
    [SerializeField] private string id;

    [Header("Content")]
    public string header;
    [TextArea(3, 8)] public string description;
    public Sprite picture;

    [Header("Testing")]
    [Tooltip("Treat as collected without a save entry. Handy until the collection algorithm exists.")]
    public bool collectedByDefault;

    public string Id => id;

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (string.IsNullOrEmpty(id))
        {
            string path = UnityEditor.AssetDatabase.GetAssetPath(this);
            if (!string.IsNullOrEmpty(path))
            {
                id = UnityEditor.AssetDatabase.AssetPathToGUID(path);
                UnityEditor.EditorUtility.SetDirty(this);
            }
        }
    }
#endif
}
