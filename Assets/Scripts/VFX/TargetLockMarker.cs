using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// One crosshair marker per targeted enemy, shared by every nail homing on it (reference counted).
/// Appears when the first nail locks on, sits on the centre of the enemy's sprite, and disappears
/// as soon as no nail targets it any more or the enemy dies. Created by MagneticNailVisual.
/// </summary>
public class TargetLockMarker : MonoBehaviour
{
    private static readonly Dictionary<Transform, TargetLockMarker> active = new();

    private Transform target;
    private SpriteRenderer targetRenderer;
    private MobBase mob;
    private int refCount;

    /// <param name="sizeOfEnemy">Marker size as a fraction of the enemy sprite's smaller side.</param>
    public static void Acquire(Transform target, Sprite sprite, Color color, float sizeOfEnemy,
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
        m.targetRenderer = target.GetComponentInChildren<SpriteRenderer>();
        m.refCount = 1;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        if (material != null) sr.sharedMaterial = material;

        // Size: a fraction of the enemy's smaller side, measured once so it doesn't jitter with animation.
        float scale = 1f;
        if (m.targetRenderer != null)
        {
            sr.sortingLayerID = m.targetRenderer.sortingLayerID;
            sr.sortingOrder = m.targetRenderer.sortingOrder + sortingOrderAboveTarget;

            Vector3 enemySize = m.targetRenderer.bounds.size;
            float enemySide = Mathf.Min(enemySize.x, enemySize.y);
            float markerSide = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            if (enemySide > 0f && markerSide > 0f)
                scale = enemySide * sizeOfEnemy / markerSide;
        }
        go.transform.localScale = Vector3.one * scale;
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
