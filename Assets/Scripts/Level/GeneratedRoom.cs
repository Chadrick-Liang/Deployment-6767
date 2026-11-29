using UnityEngine;

/// <summary>
/// Attached to every room spawned by <see cref="LevelGeneration"/>. This is the hand-off point
/// for room metadata: read <see cref="node"/> (grid pos, depth, dead end, type, door mask)
/// and the door references. To lock/unlock the room, go through <see cref="controller"/>.
/// </summary>
public class GeneratedRoom : MonoBehaviour
{
    public RoomNode node;

    [Tooltip("Indexed by DoorDirection (Up, Right, Down, Left). Null = sealed wall. Each door sits between two rooms " +
             "and is shared with the neighbour (it's in their array on the opposite side). Read-only: change doors via the controller.")]
    public Door[] doors = new Door[4];

    [Tooltip("Owns this room's doors and combat state.")]
    public RoomController controller;

    [Tooltip("The chest spawned in this room, or null if it didn't get one.")]
    public GameObject chest;

    public Door GetDoor(DoorDirection d) => doors[(int)d];
}
