using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One crosshair marker per targeted enemy, shared by every nail homing on it (reference counted).
/// Appears when the first nail locks on, sits on the enemy's aim point (MobBase.AimPoint), and disappears
/// as soon as no nail targets it any more or the enemy dies. Created by MagneticNailVisual.
/// </summary>
public class TargetLockMarker : MonoBehaviour
{
    private static readonly Dictionary<Transform, TargetLockMarker> active = new();

    private Transform target;
    private SpriteRenderer targetRenderer;
    private MobBase mob;
    private int refCount;

    /// <param name="size">Marker size in world units (the same on every enemy).</param>
    public static void Acquire(Transform target, Sprite sprite, Color color, float size,
        Material material, int sortingOrderAboveTarget)
    {
        if (target == null || sprite == null) return;

        if (active.TryGetValue(target, out TargetLockMarker existing) && existing != null)
        {
            existing.refCount++;
            return;
        }

        GameObject go = new GameObject("Target Lock (" + target.name + ")");
        TargetLockMarker m = go.AddComponent<TargetLockMarker>();
        m.target = target;
        m.mob = target.GetComponentInParent<MobBase>();
        // Bosses: sort against their main sprite (the hand, for the final boss hands), not the first one found.
        if (m.mob is BossController boss && boss.MainSprite != null) m.targetRenderer = boss.MainSprite;
        else m.targetRenderer = target.GetComponentInChildren<SpriteRenderer>();
        m.refCount = 1;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        if (material != null) sr.sharedMaterial = material;

        if (m.targetRenderer != null)
        {
            sr.sortingLayerID = m.targetRenderer.sortingLayerID;
            sr.sortingOrder = m.targetRenderer.sortingOrder + sortingOrderAboveTarget;
        }

        // Fixed world size, so the marker looks the same on a small mob and a big boss.
        float markerSide = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
        go.transform.localScale = Vector3.one * (markerSide > 0f ? size / markerSide : 1f);
        go.transform.position = m.TargetCentre();

        active[target] = m;
    }

    public static void Release(Transform target)
    {
        if (target == null) return;
        if (!active.TryGetValue(target, out TargetLockMarker m) || m == null) return;

        m.refCount--;
        if (m.refCount <= 0)
            Destroy(m.gameObject);
    }

    private void LateUpdate()
    {
        if (target == null || (mob != null && mob.IsDead))
        {
            Destroy(gameObject);
            return;
        }

        transform.position = TargetCentre();
    }

    private Vector3 TargetCentre()
    {
        // Same spot the nails steer at (MobBase.AimPoint), so the cross sits where the shots go.
        if (mob != null)
        {
            Vector3 aim = mob.AimPoint;
            aim.z = target.position.z;
            return aim;
        }

        if (targetRenderer != null && targetRenderer.enabled && targetRenderer.sprite != null)
        {
            Vector3 c = targetRenderer.bounds.center;
            c.z = target.position.z;
            return c;
        }
        return target.position;
    }

    private void OnDestroy()
    {
        if (target != null && active.TryGetValue(target, out TargetLockMarker m) && m == this)
            active.Remove(target);
    }
}
