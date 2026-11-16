using UnityEngine;

/// <summary>
/// Attached to every room spawned by <see cref="LevelGeneration"/>. This is the hand-off point
/// for room metadata: read <see cref="node"/> (grid pos, depth, dead end, type, door mask)
/// and the door references.
/// </summary>
public class GeneratedRoom : MonoBehaviour
{
    public RoomNode node;

    [Tooltip("Indexed by DoorDirection (Up, Right, Down, Left). Null = sealed wall.")]
    public Door[] doors = new Door[4];

    public Door GetDoor(DoorDirection d) => doors[(int)d];
}
