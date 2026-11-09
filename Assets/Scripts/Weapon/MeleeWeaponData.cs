
using UnityEngine;

[CreateAssetMenu(
    fileName = "NewMeleeWeapon",
    menuName = "Weapons/Melee Weapon"
)]
public class MeleeWeaponData : WeaponData
{
    [Header("Melee Settings")]
    [Min(0f)] public float attackRange = 1f;
    [Min(0.01f)] public float hitRadius = 0.5f;

    [SerializeField] private LayerMask enemyLayers;

    public override void Attack(
        GameObject owner,
        Transform attackOrigin,
        Vector2 direction
    )
    {
        if (attackOrigin == null || direction.sqrMagnitude < 0.001f)
            return;

        Vector2 hitCenter =
            (Vector2)attackOrigin.position +
            direction.normalized * attackRange;

        Collider2D[] hits = Physics2D.OverlapCircleAll(
            hitCenter,
            hitRadius,
            enemyLayers
        );

        // Avoid damaging the same enemy multiple times per swing
        System.Collections.Generic.HashSet<IDamageable> damaged =
            new System.Collections.Generic.HashSet<IDamageable>();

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
                    target.TakeDamage(damage);
                }
            }
        }
    }
}
