using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Base for welder attacks: triggers when the player is in its hit area. Visuals live in the prefabs
public abstract class WelderAttack : BossAttack
{
    private readonly List<GameObject> spawned = new List<GameObject>();
    private bool prefabsMissing;

    protected bool Ready => !prefabsMissing;

    /// <summary>Names of required prefab fields that are empty.</summary>
    protected abstract IEnumerable<string> MissingPrefabs();

    /// <summary>True when the player is in this attack's hit area.</summary>
    protected abstract bool PlayerInRange();

    protected override void Awake()
    {
        base.Awake();

        foreach (string field in MissingPrefabs())
        {
            prefabsMissing = true;
            Debug.LogError($"{GetType().Name} on '{name}': '{field}' is not assigned. This attack will not be used.", this);
        }
    }

    public override bool CanUseNow()
    {
        return Ready && Boss.Player != null && PlayerInRange();
    }

    protected bool PlayerTouches(HazardArea area) => area.Touches(Boss.Player, Boss.DamageLayers);

    /// <summary>Removes everything this attack spawned.</summary>
    public override void Cancel()
    {
        base.Cancel();
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();
    }

    /// <summary>Waits until 'time' seconds after 'startTime'.</summary>
    protected static IEnumerator WaitUntilElapsed(float startTime, float time)
    {
        while (Time.time - startTime < time) yield return null;
    }

    /// <summary>Spawns a tracked prefab. lifetime 0 = removes itself.</summary>
    protected GameObject SpawnEffect(GameObject prefab, Vector2 position, float lifetime)
    {
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, position, Quaternion.identity);
        Track(go);
        if (lifetime > 0f) Destroy(go, lifetime);
        return go;
    }

    protected FireZone SpawnFire(HazardArea area, int tickDamage, float tickInterval, float lifetime, GameObject visualPrefab, bool tickImmediately = false)
    {
        FireZone zone = FireZone.Spawn(area, tickDamage, tickInterval, lifetime, Boss.DamageLayers, visualPrefab, onHitTarget.Invoke, tickImmediately);
        Track(zone.gameObject);
        return zone;
    }

    private void Track(GameObject go)
    {
        spawned.RemoveAll(g => g == null);
        spawned.Add(go);
    }

    protected void DealDamage(HazardArea area, int damage, HashSet<IDamageable> alreadyHit = null)
    {
        area.DealDamage(Boss.DamageLayers, damage, alreadyHit ?? new HashSet<IDamageable>(), onHitTarget.Invoke);
    }

    /// <summary>Body centre, usable in edit mode.</summary>
    protected Vector2 GizmoCenter
    {
        get
        {
            BossController boss = GetComponent<BossController>();
            return (Vector2)transform.position + (boss != null ? boss.BodyCenterOffset : Vector2.zero);
        }
    }

    protected virtual void OnDrawGizmosSelected() { }
}
