using UnityEngine;

/// <summary>
/// Added to every room spawned by <see cref="LevelGeneration"/>. Holds the room's layout data
/// (<see cref="node"/>), its doors and its chest. Lock or unlock the room through <see cref="controller"/>.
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
}
