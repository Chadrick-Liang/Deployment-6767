using System.Collections.Generic;
using UnityEngine;

public enum MinimapVisibility { Hidden, Seen, Visited }
public enum MinimapRoomStatus { Idle, InCombat, Cleared }

/// <summary>
/// What the player knows about the map. Plain C# (no Unity objects), so it can be unit-tested,
/// driven by items ("reveal map"), or saved later.
///
///   Hidden  - not drawn
///   Seen    - connected to a visited room: drawn dimmed
///   Visited - the player has been inside
///
/// Every method that changes something adds the affected grid positions to <c>changed</c>,
/// so the view only redraws those cells.
/// </summary>
public sealed class MinimapState
{
    readonly Dictionary<Vector2Int, RoomNode> nodes = new Dictionary<Vector2Int, RoomNode>();
    readonly Dictionary<Vector2Int, MinimapVisibility> visibility = new Dictionary<Vector2Int, MinimapVisibility>();
    readonly Dictionary<Vector2Int, MinimapRoomStatus> status = new Dictionary<Vector2Int, MinimapRoomStatus>();

    public Vector2Int? Current { get; private set; }
    public IEnumerable<Vector2Int> Positions => nodes.Keys;

    public MinimapState(DungeonLayout layout)
    {
        foreach (RoomNode node in layout.Rooms)
        {
            nodes[node.gridPos] = node;
            visibility[node.gridPos] = MinimapVisibility.Hidden;
            status[node.gridPos] = MinimapRoomStatus.Idle;
        }
    }

    public bool Contains(Vector2Int pos) => nodes.ContainsKey(pos);
    public RoomNode GetNode(Vector2Int pos) => nodes.TryGetValue(pos, out RoomNode n) ? n : null;
    public MinimapVisibility GetVisibility(Vector2Int pos) => visibility.TryGetValue(pos, out var v) ? v : MinimapVisibility.Hidden;
    public MinimapRoomStatus GetStatus(Vector2Int pos) => status.TryGetValue(pos, out var s) ? s : MinimapRoomStatus.Idle;

    /// <summary>The player is now in this room: mark it visited and (optionally) its connected rooms seen.</summary>
    public void Visit(Vector2Int pos, List<Vector2Int> changed, bool revealNeighbours = true)
    {
        if (!nodes.TryGetValue(pos, out RoomNode node)) return;

        if (Current.HasValue && Current.Value != pos) changed.Add(Current.Value); // old "current" needs redrawing
        Current = pos;
        changed.Add(pos);
        visibility[pos] = MinimapVisibility.Visited;

        if (!revealNeighbours) return;
        foreach (RoomNode neighbour in node.connections)
            if (visibility[neighbour.gridPos] == MinimapVisibility.Hidden)
            {
                visibility[neighbour.gridPos] = MinimapVisibility.Seen;
                changed.Add(neighbour.gridPos);
            }
    }

    public void SetStatus(Vector2Int pos, MinimapRoomStatus newStatus, List<Vector2Int> changed)
    {
        if (!status.ContainsKey(pos) || status[pos] == newStatus) return;
        status[pos] = newStatus;
        changed.Add(pos);
    }

    /// <summary>Show every room as at least Seen (map item, debug).</summary>
    public void RevealAll(List<Vector2Int> changed)
    {
        foreach (Vector2Int pos in nodes.Keys)
            if (visibility[pos] == MinimapVisibility.Hidden)
            {
                visibility[pos] = MinimapVisibility.Seen;
                changed.Add(pos);
            }
    }
}
