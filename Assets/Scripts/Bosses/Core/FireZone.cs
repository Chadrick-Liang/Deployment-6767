using System;
using System.Collections.Generic;
using UnityEngine;

// Burning ground that deals damage every tick. Spawned in code by fire attacks (welder, fire hand).
public class FireZone : MonoBehaviour
{
    private HazardArea area;
    private int damagePerTick;
    private float tickInterval;
    private LayerMask layers;
    private Action onHit;
    private float timer;

    /// <param name="visualPrefab">Optional visual (null = damage only).</param>
    /// <param name="tickImmediately">Damage on the spawn frame.</param>
    public static FireZone Spawn(HazardArea area, int damagePerTick, float tickInterval, float lifetime,
                                 LayerMask layers, GameObject visualPrefab, Action onHit = null, bool tickImmediately = false)
    {
        GameObject go = new GameObject("FireZone");
        go.transform.position = area.origin;

        FireZone zone = go.AddComponent<FireZone>();
        zone.area = area;
        zone.damagePerTick = damagePerTick;
        zone.tickInterval = Mathf.Max(0.05f, tickInterval);
        zone.layers = layers;
        zone.onHit = onHit;
        zone.timer = tickImmediately ? 0f : zone.tickInterval;

        if (visualPrefab != null)
            Instantiate(visualPrefab, area.origin, Quaternion.identity, go.transform);

        if (lifetime > 0f) Destroy(go, lifetime);
        return zone;
    }

    void Update()
    {
        if (damagePerTick <= 0) return;

        timer -= Time.deltaTime;
        if (timer > 0f) return;

        timer += tickInterval;
        area.DealDamage(layers, damagePerTick, new HashSet<IDamageable>(), onHit);
    }

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.8f);
        area.DrawGizmo();
    }
}
