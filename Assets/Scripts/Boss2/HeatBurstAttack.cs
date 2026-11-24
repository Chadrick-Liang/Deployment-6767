using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Aoe heat explosion at the boss' feet. Damage lands at Hit Time
public class HeatBurstAttack : WelderAttack
{
    [Header("Prefab")]
    [Tooltip("REQUIRED. Pivot at the bottom of the explosion.")]
    [SerializeField] private GameObject burstPrefab;
    [Tooltip("0 = prefab removes itself.")]
    [SerializeField, Min(0f)] private float burstPrefabLifetime = 1.8f;

    [Header("Boss Animation")]
    [SerializeField] private string animationTrigger = "HeatBurst";

    [Header("Timing")]
    [SerializeField, Min(0f)] private float hitTime = 1f;
    [SerializeField, Min(0f)] private float recoveryTime = 0.7f;

    [Header("Burst")]
    [SerializeField] private float radius = 3f;
    [SerializeField] private int damage = 2;

    [Header("Heat Burst Audio")]
    [Tooltip("Heat building up at the start of the attack.")]
    [SerializeField] private AudioClip chargeSound;
    [Tooltip("The blast, at Hit Time.")]
    [SerializeField] private AudioClip burstSound;

    protected override void Awake()
    {
        base.Awake();
        if (burstPrefab != null && burstPrefab.scene.IsValid())
            Debug.LogWarning($"HeatBurstAttack on '{name}': Burst Prefab is an object in the scene. Assign the prefab asset from the Project window instead.", this);
    }

    protected override IEnumerable<string> MissingPrefabs()
    {
        if (burstPrefab == null) yield return "Burst Prefab";
    }

    private HazardArea BurstArea(Vector2 feet) => HazardArea.Circle(feet + Vector2.up * radius, radius);

    protected override bool PlayerInRange() => PlayerTouches(BurstArea(Boss.Position));

    public override IEnumerator Execute()
    {
        Boss.Stop();
        Vector2 feet = Boss.Position;
        HazardArea area = BurstArea(feet);

        Boss.PlayAnim(animationTrigger);
        float start = Time.time;
        SpawnEffect(burstPrefab, feet, burstPrefabLifetime);
        Boss.PlaySfx(chargeSound);

        yield return WaitUntilElapsed(start, hitTime);
        Boss.PlaySfx(burstSound);
        DealDamage(area, damage);

        yield return new WaitForSeconds(recoveryTime);
    }

    protected override void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector2 feet = transform.position;
        Gizmos.DrawWireSphere(feet + Vector2.up * radius, radius);
    }
}
