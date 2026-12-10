using System;
using System.Collections.Generic;
using UnityEngine;

public enum HazardShape { Circle, Arc, Box }

// World-space damage shape (circle, arc or box) used for hit checks and gizmos.
public struct HazardArea
{
    public HazardShape shape;
    public Vector2 origin;
    public Vector2 direction;   // normalized
    public float radius;        // circle / arc
    public float halfAngle;     // arc, degrees
    public float length;        // box
    public float width;         // box

    public static HazardArea Circle(Vector2 center, float radius) =>
        new HazardArea { shape = HazardShape.Circle, origin = center, direction = Vector2.right, radius = radius };

    public static HazardArea Arc(Vector2 origin, Vector2 direction, float radius, float halfAngle = 90f) =>
        new HazardArea { shape = HazardShape.Arc, origin = origin, direction = direction.normalized, radius = radius, halfAngle = halfAngle };

    public static HazardArea Box(Vector2 start, Vector2 direction, float length, float width) =>
        new HazardArea { shape = HazardShape.Box, origin = start, direction = direction.normalized, length = length, width = width };

    public float AngleDeg => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

    // Damages each target inside once (skips alreadyHit and bosses). Returns the hit count.
    public int DealDamage(LayerMask layers, int damage, HashSet<IDamageable> alreadyHit, Action onHit = null)
    {
        if (damage <= 0) return 0;

        int hits = 0;
        foreach (Collider2D col in Overlap(layers))
        {
            if (shape == HazardShape.Arc && !InsideArcAngle(col)) continue;
            IDamageable target = col.GetComponentInParent<IDamageable>();
            if (target == null || target is BossController || alreadyHit.Contains(target)) continue;

            alreadyHit.Add(target);
            target.TakeDamage(damage);
            onHit?.Invoke();
            hits++;
        }
        return hits;
    }

    // True if any of the target's colliders is inside.
    public bool Touches(Transform target, LayerMask layers)
    {
        if (target == null) return false;
        foreach (Collider2D col in Overlap(layers))
        {
            if (shape == HazardShape.Arc && !InsideArcAngle(col)) continue;
            if (col.transform.IsChildOf(target)) return true;
        }
        return false;
    }

    private Collider2D[] Overlap(LayerMask layers)
    {
        switch (shape)
        {
            case HazardShape.Box:
                if (length <= 0f) return Array.Empty<Collider2D>();
                return Physics2D.OverlapBoxAll(origin + direction * (length * 0.5f), new Vector2(length, width), AngleDeg, layers);
            default:
                return Physics2D.OverlapCircleAll(origin, radius, layers);
        }
    }

    private bool InsideArcAngle(Collider2D col)
    {
        Vector2 to = (Vector2)col.bounds.center - origin;
        if (to.sqrMagnitude < 0.0001f) return true;
        return Vector2.Angle(direction, to) <= halfAngle;
    }

    public void DrawGizmo()
    {
        switch (shape)
        {
            case HazardShape.Circle:
                DrawArcLines(origin, Vector2.right, radius, 180f, false);
                break;
            case HazardShape.Arc:
                DrawArcLines(origin, direction, radius, halfAngle, true);
                break;
            case HazardShape.Box:
                Vector2 side = new Vector2(-direction.y, direction.x) * (width * 0.5f);
                Vector2 end = origin + direction * length;
                Gizmos.DrawLine(origin + side, end + side);
                Gizmos.DrawLine(origin - side, end - side);
                Gizmos.DrawLine(origin + side, origin - side);
                Gizmos.DrawLine(end + side, end - side);
                break;
        }
    }

    private static void DrawArcLines(Vector2 o, Vector2 dir, float r, float half, bool closeToCenter)
    {
        const int steps = 32;
        float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Vector2 prev = o + Rotate(r, baseAngle - half);
        if (closeToCenter) Gizmos.DrawLine(o, prev);

        for (int i = 1; i <= steps; i++)
        {
            Vector2 p = o + Rotate(r, baseAngle - half + 2f * half * i / steps);
            Gizmos.DrawLine(prev, p);
            prev = p;
        }
        if (closeToCenter) Gizmos.DrawLine(prev, o);
    }

    private static Vector2 Rotate(float r, float deg) =>
        new Vector2(Mathf.Cos(deg * Mathf.Deg2Rad), Mathf.Sin(deg * Mathf.Deg2Rad)) * r;
}
