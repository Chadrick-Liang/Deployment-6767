
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewMeleeWeapon",
    menuName = "Weapons/Melee Weapon"
)]
public class MeleeWeaponData : WeaponData
{
    [Header("Melee Settings")]
    [Min(0f)] public float normalAttackRange = 2f;
    [Min(0f)] public float finisherAttackRange = 3f;
    [Min(0.01f)] public float hitRadius = 0.5f;

    [SerializeField] private LayerMask enemyLayers;

    public override void Attack(
    GameObject owner,
    Transform attackOrigin,
    Vector2 direction
)
{
    AttackWithRange(
        owner,
        attackOrigin,
        direction,
        normalAttackRange,
        damage
    );
}

    public void AttackWithRange(
        GameObject owner,
        Transform attackOrigin,
        Vector2 direction,
        float range,
        int damageAmount
    )
    {
        if (owner == null ||
            attackOrigin == null ||
            direction.sqrMagnitude < 0.001f)
            return;

        Vector2 hitCenter =
            (Vector2)attackOrigin.position +
            direction.normalized * range;

        Collider2D[] hits = Physics2D.OverlapCircleAll(
            hitCenter,
            hitRadius,
            enemyLayers
        );

        HashSet<IDamageable> damaged = new HashSet<IDamageable>();

        foreach (Collider2D hit in hits)
        {
            if (hit.transform.root == owner.transform.root)
                continue;

            MonoBehaviour[] components =
                hit.GetComponentsInParent<MonoBehaviour>();

            foreach (MonoBehaviour component in components)
            {
                if (component is IDamageable target &&
                    damaged.Add(target))
                {
                    target.TakeDamage(damageAmount);
                    break;
                }
            }
        }
    }

    // for full spin attack
    public void AttackInCircle(
    GameObject owner,
    Transform attackOrigin,
    float radius,
    int damageAmount
)
{
    if (owner == null || attackOrigin == null)
        return;

    Collider2D[] hits = Physics2D.OverlapCircleAll(
        attackOrigin.position,
        radius,
        enemyLayers
    );

    HashSet<IDamageable> damaged = new HashSet<IDamageable>();

    foreach (Collider2D hit in hits)
    {
        if (hit.transform.root == owner.transform.root)
            continue;

        MonoBehaviour[] components =
            hit.GetComponentsInParent<MonoBehaviour>();

        foreach (MonoBehaviour component in components)
        {
            if (component is IDamageable target &&
                damaged.Add(target))
            {
                target.TakeDamage(damageAmount);
                break;
            }
        }
    }
}
}
