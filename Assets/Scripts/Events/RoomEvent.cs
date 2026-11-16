using UnityEngine;

/// <summary>An event channel that carries the room it's about. Create one asset per moment (e.g. OnRoomCleared).</summary>
[CreateAssetMenu(
    fileName = "NewRoomEvent",
    menuName = "Events/Room Event"
)]
public class RoomEvent : GameEvent<RoomController> { }
