using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Room-locked camera (Binding of Isaac / Zelda style).
/// Put this on the Main Camera (orthographic). The camera frames the whole room the player is in
/// and stays still until the player walks into a different room, then slides (or snaps) over.
///
/// A "room" is any object with a Grid component that has a child Tilemap named <see cref="wallsName"/>.
/// Its bounds are the Walls tilemap bounds, so this works for the Basic Room prefabs and for
/// rooms spawned at runtime (the room list is refreshed whenever the player isn't inside a known room).
/// </summary>
[RequireComponent(typeof(Camera))]
public class RoomCamera : MonoBehaviour
{
    [Tooltip("Who the camera follows between rooms. Auto-found by the Player tag if empty.")]
    public Transform target;

    [Tooltip("Name of the child tilemap that defines a room's bounds.")]
    public string wallsName = "Walls";

    [Header("Framing")]
    [Tooltip("Extra world units shown around the room on each side.")]
    public float padding = 0f;
    [Tooltip("If on, the camera zooms so the whole room fits on screen.")]
    public bool fitRoom = true;

    [Tooltip("How far (world units) the player must be inside a new room before the camera switches. Stops flicker in doorways.")]
    public float enterMargin = 0.6f;

    [Header("Room transition")]
    [Tooltip("Seconds to slide to the next room. 0 = instant cut.")]
    public float transitionTime = 0.3f;
    [Tooltip("Freeze time while sliding (classic dungeon-crawler feel).")]
    public bool pauseDuringTransition = false;

    [Header("Room entry push")]
    public bool pushPlayer = true;
    [Tooltip("How far inside the new room's edge the player is placed.")]
    public float pushInside = 1.5f;

    public event System.Action<int, Bounds> RoomEntered;

    Camera cam;
    readonly List<Bounds> rooms = new List<Bounds>();
    int currentRoom = -1;

    Vector3 fromPos, toPos;
    float fromSize, toSize;
    float t = 1f;

    public bool IsTransitioning => t < 1f;
    public Bounds CurrentRoomBounds => currentRoom >= 0 ? rooms[currentRoom] : default;

    void Awake()
    {
        cam = GetComponent<Camera>();
        cam.orthographic = true;
    }

    void Start()
    {
        if (target == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) target = p.transform;
        }
        RefreshRooms();
        int r = FindRoom(0f);
        if (r >= 0) EnterRoom(r, instant: true);
    }

    void LateUpdate()
    {
        if (target == null) return;

        // Stay locked while the player is still anywhere inside the current room.
        bool inCurrent = currentRoom >= 0 && Inside(rooms[currentRoom], target.position, 0f);
        if (!inCurrent)
        {
            int r = FindRoom(enterMargin);
            if (r < 0 && FindRoom(0f) < 0)
            {
                // Not inside any known room: maybe a room was spawned. Rescan once.
                RefreshRooms();
                r = FindRoom(enterMargin);
            }
            if (r >= 0 && r != currentRoom) EnterRoom(r, transitionTime <= 0f);
        }

        if (t < 1f)
        {
            t = Mathf.Min(1f, t + Time.unscaledDeltaTime / Mathf.Max(0.0001f, transitionTime));
            float e = Mathf.SmoothStep(0f, 1f, t);
            transform.position = Vector3.Lerp(fromPos, toPos, e);
            cam.orthographicSize = Mathf.Lerp(fromSize, toSize, e);
            // if (t >= 1f && pauseDuringTransition) Time.timeScale = 1f;
            if (t >= 1f)
            {
                if (pauseDuringTransition) Time.timeScale = 1f;
                Debug.Log("push code is invoked");
                RoomEntered?.Invoke(currentRoom, rooms[currentRoom]); // to trigger the push code
            }
        }
    }

    void OnDisable()
    {
        if (pauseDuringTransition && t < 1f) Time.timeScale = 1f;
    }

    /// <summary>Re-scan the scene for rooms (call after generating a level).</summary>
    public void RefreshRooms()
    {
        Bounds? current = currentRoom >= 0 ? rooms[currentRoom] : (Bounds?)null;
        rooms.Clear();
        foreach (var grid in FindObjectsByType<Grid>(FindObjectsSortMode.None))
        {
            var walls = grid.transform.Find(wallsName);
            if (walls == null) continue;
            var tm = walls.GetComponent<Tilemap>();
            if (tm == null) continue;
            tm.CompressBounds();
            if (tm.cellBounds.size.x == 0) continue;

            Vector3 min = tm.CellToWorld(tm.cellBounds.min);
            Vector3 max = tm.CellToWorld(tm.cellBounds.max);
            var b = new Bounds((min + max) * 0.5f, max - min);
            rooms.Add(b);
        }
        currentRoom = -1;
        if (current.HasValue)
            for (int i = 0; i < rooms.Count; i++)
                if (rooms[i].center == current.Value.center) { currentRoom = i; break; }
    }

    int FindRoom(float margin)
    {
        Vector2 p = target.position;
        for (int i = 0; i < rooms.Count; i++)
            if (Inside(rooms[i], p, margin)) return i;
        return -1;
    }

    static bool Inside(Bounds b, Vector2 p, float margin) =>
        p.x > b.min.x + margin && p.x < b.max.x - margin &&
        p.y > b.min.y + margin && p.y < b.max.y - margin;

    void EnterRoom(int index, bool instant)
    {
        int prev = currentRoom;
        currentRoom = index;
        var b = rooms[index];

        toPos = new Vector3(b.center.x, b.center.y, transform.position.z);
        toSize = cam.orthographicSize;
        if (fitRoom)
        {
            float halfH = b.extents.y + padding;
            float halfW = b.extents.x + padding;
            toSize = Mathf.Max(halfH, halfW / cam.aspect);
        }

        if (instant)
        {
            transform.position = toPos;
            cam.orthographicSize = toSize;
            t = 1f;
            RoomEntered?.Invoke(index, b);
            return;
        }

        fromPos = transform.position;
        fromSize = cam.orthographicSize;
        t = 0f;
        if (pauseDuringTransition) Time.timeScale = 0f;
        if (pushPlayer && prev >= 0 && prev < rooms.Count){
            PushPlayerIntoRoom(rooms[prev], b);
        }
    }

    void PushPlayerIntoRoom(Bounds from, Bounds to)
    {
        var push = target.GetComponent<RoomEntryPush>();
        if (push == null) {
            Debug.Log("push not found");
            return;
            }

        Vector2 d = to.center - from.center;
        Vector2 pos = target.position;
        Vector2 dest = pos;

        if (Mathf.Abs(d.x) > Mathf.Abs(d.y))
        {
            // Horizontal move: only push if the player isn't already far enough inside
            dest.x = d.x > 0 ? Mathf.Max(pos.x, to.min.x + pushInside)
                            : Mathf.Min(pos.x, to.max.x - pushInside);
        }
        else
        {
            dest.y = d.y > 0 ? Mathf.Max(pos.y, to.min.y + pushInside)
                            : Mathf.Min(pos.y, to.max.y - pushInside);
        }

        push.Push(dest, Mathf.Max(transitionTime, 0.0001f));
    }

    void OnDrawGizmosSelected()
    {
        if (currentRoom < 0 || currentRoom >= rooms.Count) return;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(rooms[currentRoom].center, rooms[currentRoom].size);
    }
}
