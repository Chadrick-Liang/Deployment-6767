using UnityEngine;

public class PlayerRoomTracker : MonoBehaviour
{
    public RoomController CurrentRoom { get; private set; }

    public void SetCurrentRoom(RoomController room)
    {
        if (room == null) return;

        CurrentRoom = room;
    }
}
