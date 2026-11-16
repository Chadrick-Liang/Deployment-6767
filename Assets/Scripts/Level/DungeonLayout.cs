using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Bit flags for which sides of a room have a connection.</summary>
[Flags]
public enum DoorMask { None = 0, Up = 1, Right = 2, Down = 4, Left = 8 }

/// <summary>
/// Placeholder room categories. The generator only assigns Start / Boss / Normal as a
/// sensible default - the room-metadata side is free to overwrite or extend this.
/// </summary>
public enum RoomType { Normal, Start, Boss }

/// <summary>One cell of the layout. Pure data: no GameObjects.</summary>
[Serializable]
public class RoomNode
{
    public Vector2Int gridPos;
    public DoorMask doors;      // which sides are actually connected
    public int depth;           // BFS distance (in rooms) from the start room
    public bool isDeadEnd;      // exactly one connection
    public RoomType type;

    [NonSerialized] public List<RoomNode> connections = new List<RoomNode>();

    public bool HasDoor(DoorDirection d) => (doors & ToMask(d)) != 0;

    public static DoorMask ToMask(DoorDirection d) => d switch
    {
        DoorDirection.Up => DoorMask.Up,
        DoorDirection.Right => DoorMask.Right,
        DoorDirection.Down => DoorMask.Down,
        _ => DoorMask.Left
    };

    public static Vector2Int ToOffset(DoorDirection d) => d switch
    {
        DoorDirection.Up => Vector2Int.up,
        DoorDirection.Right => Vector2Int.right,
        DoorDirection.Down => Vector2Int.down,
        _ => Vector2Int.left
    };
}


/// <summary>A finished layout: every room keyed by grid position.</summary>
public class DungeonLayout
{
    public readonly Dictionary<Vector2Int, RoomNode> rooms = new Dictionary<Vector2Int, RoomNode>();
    public RoomNode start;
    public RoomNode boss;
    public int seed;
    public int attempts;

    public IEnumerable<RoomNode> Rooms => rooms.Values;
    public bool TryGet(Vector2Int pos, out RoomNode node) => rooms.TryGetValue(pos, out node);
}

[Serializable]
public class DungeonSettings
{
    [Min(1)] public int roomCount = 12;

    [Tooltip("Chance to skip growing into a free neighbour. Higher = longer, thinner branches.")]
    [Range(0f, 0.95f)] public float skipChance = 0.5f;

    [Tooltip("A new room may touch at most this many existing rooms. 1 = pure tree (no clumps).")]
    [Range(1, 3)] public int maxNeighbours = 1;

    [Tooltip("Reject layouts with fewer dead ends than this (boss/treasure/shop need somewhere to go).")]
    [Min(0)] public int minDeadEnds = 3;

    [Tooltip("After growing, chance to open a door between two adjacent but unconnected rooms (adds loops).")]
    [Range(0f, 1f)] public float loopChance = 0f;

    [Tooltip("Grid size in rooms. 0 = auto from room count.")]
    public Vector2Int gridSize = Vector2Int.zero;

    [Min(1)] public int maxAttempts = 500;
}

/// <summary>
/// Isaac-style frontier growth:
///   start in the middle, pop a room off a queue, try to grow into each free neighbour
///   (skip if occupied / out of bounds / too many neighbours / coin flip), stop at roomCount.
///   Layouts that stall short of roomCount or lack dead ends are thrown away and retried.
/// Then BFS from the start gives depth, and the deepest dead end becomes the boss room.
/// </summary>
public static class DungeonLayoutGenerator
{
    static readonly DoorDirection[] Dirs =
        { DoorDirection.Up, DoorDirection.Right, DoorDirection.Down, DoorDirection.Left };

    public static DungeonLayout Generate(DungeonSettings s, int seed)
    {
        var rng = new System.Random(seed);
        Vector2Int grid = s.gridSize.x > 0 && s.gridSize.y > 0 ? s.gridSize : AutoGridSize(s.roomCount);

        DungeonLayout best = null;
        for (int attempt = 1; attempt <= s.maxAttempts; attempt++)
        {
            var layout = TryGrow(s, grid, rng);
            layout.seed = seed;
            layout.attempts = attempt;

            bool fullCount = layout.rooms.Count == s.roomCount;
            if (fullCount && CountDeadEnds(layout) >= Mathf.Min(s.minDeadEnds, s.roomCount - 1))
            {
                Finalise(layout, s, rng);
                return layout;
            }
            if (best == null || layout.rooms.Count > best.rooms.Count) best = layout;
        }

        Debug.LogWarning($"[Dungeon] No layout met the constraints after {s.maxAttempts} attempts " +
                         $"(best: {best.rooms.Count}/{s.roomCount} rooms). Try a bigger grid, lower skipChance or fewer minDeadEnds.");
        Finalise(best, s, rng);
        return best;
    }

    static Vector2Int AutoGridSize(int roomCount)
    {
        int side = Mathf.CeilToInt(Mathf.Sqrt(roomCount)) * 2 + 3;
        return new Vector2Int(side, side);
    }

    static DungeonLayout TryGrow(DungeonSettings s, Vector2Int grid, System.Random rng)
    {
        var layout = new DungeonLayout();
        var startPos = new Vector2Int(grid.x / 2, grid.y / 2);
        layout.start = Add(layout, startPos);

        var queue = new Queue<RoomNode>();
        queue.Enqueue(layout.start);

        while (queue.Count > 0 && layout.rooms.Count < s.roomCount)
        {
            RoomNode current = queue.Dequeue();
            foreach (DoorDirection dir in Shuffled(rng))
            {
                if (layout.rooms.Count >= s.roomCount) break;

                Vector2Int next = current.gridPos + RoomNode.ToOffset(dir);
                if (next.x < 0 || next.y < 0 || next.x >= grid.x || next.y >= grid.y) continue;
                if (layout.rooms.ContainsKey(next)) continue;
                if (CountNeighbours(layout, next) > s.maxNeighbours) continue;
                if (rng.NextDouble() < s.skipChance) continue;

                RoomNode node = Add(layout, next);
                Connect(current, node);
                queue.Enqueue(node);
            }

            // Isaac trick: if the queue dies early, keep the start room "alive" so growth can continue.
            if (queue.Count == 0 && layout.rooms.Count < s.roomCount && layout.rooms.Count < 3)
                queue.Enqueue(layout.start);
        }
        return layout;
    }

    static void Finalise(DungeonLayout layout, DungeonSettings s, System.Random rng)
    {
        // Optional loops between adjacent-but-unconnected rooms.
        if (s.loopChance > 0f)
        {
            foreach (RoomNode a in layout.Rooms)
                foreach (DoorDirection dir in new[] { DoorDirection.Up, DoorDirection.Right }) // each pair once
                    if (layout.TryGet(a.gridPos + RoomNode.ToOffset(dir), out RoomNode b) &&
                        !a.connections.Contains(b) && rng.NextDouble() < s.loopChance)
                        Connect(a, b);
        }

        // Door masks from connections.
        foreach (RoomNode n in layout.Rooms)
        {
            n.doors = DoorMask.None;
            foreach (RoomNode c in n.connections)
            {
                Vector2Int d = c.gridPos - n.gridPos;
                if (d == Vector2Int.up) n.doors |= DoorMask.Up;
                else if (d == Vector2Int.right) n.doors |= DoorMask.Right;
                else if (d == Vector2Int.down) n.doors |= DoorMask.Down;
                else if (d == Vector2Int.left) n.doors |= DoorMask.Left;
            }
            n.isDeadEnd = n.connections.Count == 1;
            n.depth = -1;
            n.type = RoomType.Normal;
        }

        // BFS depth from start (all edges cost 1, so BFS == Dijkstra here).
        var q = new Queue<RoomNode>();
        layout.start.depth = 0;
        q.Enqueue(layout.start);
        while (q.Count > 0)
        {
            RoomNode n = q.Dequeue();
            foreach (RoomNode c in n.connections)
                if (c.depth < 0) { c.depth = n.depth + 1; q.Enqueue(c); }
        }

        // Default tags: start, and boss = deepest dead end.
        layout.start.type = RoomType.Start;
        RoomNode boss = null;
        foreach (RoomNode n in layout.Rooms)
            if (n != layout.start && n.isDeadEnd && (boss == null || n.depth > boss.depth)) boss = n;
        if (boss == null)
            foreach (RoomNode n in layout.Rooms)
                if (n != layout.start && (boss == null || n.depth > boss.depth)) boss = n;
        if (boss != null) { boss.type = RoomType.Boss; layout.boss = boss; }
    }

    static RoomNode Add(DungeonLayout layout, Vector2Int pos)
    {
        var n = new RoomNode { gridPos = pos };
        layout.rooms[pos] = n;
        return n;
    }

    static void Connect(RoomNode a, RoomNode b)
    {
        a.connections.Add(b);
        b.connections.Add(a);
    }

    static int CountNeighbours(DungeonLayout layout, Vector2Int pos)
    {
        int c = 0;
        foreach (DoorDirection d in Dirs)
            if (layout.rooms.ContainsKey(pos + RoomNode.ToOffset(d))) c++;
        return c;
    }

    static int CountDeadEnds(DungeonLayout layout)
    {
        int c = 0;
        foreach (RoomNode n in layout.Rooms)
            if (n != layout.start && n.connections.Count == 1) c++;
        return c;
    }

    static DoorDirection[] Shuffled(System.Random rng)
    {
        var a = (DoorDirection[])Dirs.Clone();
        for (int i = a.Length - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (a[i], a[j]) = (a[j], a[i]);
        }
        return a;
    }
}
