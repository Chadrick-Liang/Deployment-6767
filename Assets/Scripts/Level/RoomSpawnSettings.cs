using UnityEngine;

/// <summary>
/// Optional. Put this on a room prefab (root or any child) to control how <see cref="EnemySpawner"/>
/// treats that particular room. Rooms without it use the spawner's defaults.
/// </summary>
public sealed class RoomSpawnSettings : MonoBehaviour
{
    [Tooltip("Share of the stage XP budget this room gets, relative to other rooms (1 = normal, 2 = double, 0 = no spawner enemies at all).")]
    [Min(0f)] public float budgetWeight = 1f;

    [Tooltip("Max enemies in this room. 0 = use the spawner's default.")]
    [Min(0)] public int maxEnemies = 0;

    [Tooltip("Optional. Enemies are only placed inside this box. Leave empty to use the whole room minus the edge margin.")]
    public BoxCollider2D spawnArea;
}