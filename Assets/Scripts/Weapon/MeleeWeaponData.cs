
using System;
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

    // Enemies whose body is this close to the player's centre are hit whatever way the swing faces.
    public const float PointBlankDistance = 0.15f;

    [SerializeField] private LayerMask enemyLayers;
    public LayerMask EnemyLayers => enemyLayers;

    [Header("Slash Effect")]
    [SerializeField] private RuntimeAnimatorController slashAnimatorController;
    [SerializeField, Range(0f, 1f)] private float slashStartTime = 0.2f;
    [SerializeField, Range(0f, 1f)] private float slashEndTime = 0.92f;
    [SerializeField] private Vector2 slashOffset = Vector2.zero;
    [SerializeField] private float slashAngleOffset = 15f;
    [SerializeField, Min(0.01f)] private float slashScale = 1.1f;

    [Header("Directional Attack")]
    [Range(1f, 180f)]
    public float normalAttackAngle = 90f;

    public RuntimeAnimatorController SlashAnimatorController =>
        slashAnimatorController;
    public float SlashStartTime => slashStartTime;
    public float SlashEndTime => slashEndTime;
    public Vector2 SlashOffset => slashOffset;
    public float SlashAngleOffset => slashAngleOffset;
    public float SlashScale => slashScale;

    [Header("Hit Audio (plays on top of Attack Sound, only when the swing connects)")]
    [Tooltip("Played at the impact frame if at least one enemy was hit.")]
    public AudioClip hitSound;
    [Tooltip("Optional. Used by the Full Spin finisher instead of Hit Sound. Leave empty to use Hit Sound.")]
    public AudioClip fullSpinHitSound;

    [Header("Full Spin Audio")]
    [Tooltip("Plays instead of Attack Sound when the Full Spin finisher starts (wind-up).")]
    public AudioClip fullSpinStartSound;
    [Tooltip("Loop while the Full Spin is spinning.")]
    public AudioClip fullSpinLoopSound;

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

    /// <returns>Number of enemies damaged.</returns>
    /// <returns>Number of enemies damaged.</returns>
public int AttackWithRange(
    GameObject owner,
    Transform attackOrigin,
    Vector2 direction,
    float range,
    int damageAmount,
    Func<int, IDamageable, int> damageResolver = null,
    Action<IDamageable> onHit = null
)
{
    if (owner == null ||
        attackOrigin == null ||
        direction.sqrMagnitude < 0.001f ||
        range <= 0f)
    {
        return 0;
    }

    Vector2 origin = attackOrigin.position;
    Vector2 attackDirection = direction.normalized;

    // Find all enemy colliders within the maximum attack distance.
    Collider2D[] hits = Physics2D.OverlapCircleAll(
        origin,
        range,
        enemyLayers
    );

    HashSet<IDamageable> damaged = new HashSet<IDamageable>();

    float halfAngle = normalAttackAngle * 0.5f;
    float minimumDot = Mathf.Cos(halfAngle * Mathf.Deg2Rad);

    foreach (Collider2D hit in hits)
    {
        if (hit.transform.root == owner.transform.root)
            continue;

        // Check the actual distance to the enemy collider.
        Vector2 closestPoint = hit.ClosestPoint(origin);
        float closestDistance = Vector2.Distance(origin, closestPoint);

        if (closestDistance > range)
            continue;

        // Check whether the enemy is in front of the player. Enemies pressed right up against
        // the player (overlapping, or within PointBlankDistance) are always hit, and a body only partly inside the
        // wedge counts: its centre OR its nearest point may be in the slash angle. (Testing the
        // centre alone missed large or off-centre enemies the slash was visibly passing through.)
        if (closestDistance > PointBlankDistance &&
            !InCone(origin, (Vector2)hit.bounds.center, attackDirection, minimumDot) &&
            !InCone(origin, closestPoint, attackDirection, minimumDot))
        {
            continue;
        }

        MonoBehaviour[] components =
            hit.GetComponentsInParent<MonoBehaviour>();

        foreach (MonoBehaviour component in components)
        {
            if (component is IDamageable target &&
                damaged.Add(target))
            {
                int resolvedDamage = damageResolver != null
                    ? damageResolver(damageAmount, target)
                    : damageAmount;

                target.TakeDamage(resolvedDamage);
                onHit?.Invoke(target);
                break;
            }
        }
    }

    return damaged.Count;
}

    /// <summary>
    /// Damages each IDamageable behind the given colliders once. Used by WeaponSwing when the hit area
    /// is the slash artwork itself (see SlashHitShape).
    /// </summary>
    /// <returns>Number of enemies damaged.</returns>
    public int DamageColliders(
        GameObject owner,
        IEnumerable<Collider2D> hits,
        int damageAmount,
        Func<int, IDamageable, int> damageResolver = null,
        Action<IDamageable> onHit = null)
    {
        if (owner == null || hits == null)
            return 0;

        HashSet<IDamageable> damaged = new HashSet<IDamageable>();

        foreach (Collider2D hit in hits)
        {
            if (hit == null || hit.transform.root == owner.transform.root)
                continue;

            foreach (MonoBehaviour component in hit.GetComponentsInParent<MonoBehaviour>())
            {
                if (component is IDamageable target && damaged.Add(target))
                {
                    int resolvedDamage = damageResolver != null
                        ? damageResolver(damageAmount, target)
                        : damageAmount;

                    target.TakeDamage(resolvedDamage);
                    onHit?.Invoke(target);
                    break;
                }
            }
        }

        return damaged.Count;
    }

    private static bool InCone(Vector2 origin, Vector2 point, Vector2 direction, float minimumDot)
    {
        Vector2 toPoint = point - origin;
        if (toPoint.sqrMagnitude < 0.0001f)
            return true;   // the point is on the player: treat as in front
        return Vector2.Dot(direction, toPoint.normalized) >= minimumDot;
    }

    // for full spin attack
    /// <returns>Number of enemies damaged.</returns>
    public int AttackInCircle(
    GameObject owner,
    Transform attackOrigin,
    float radius,
    int damageAmount,
    Func<int, IDamageable, int> damageResolver = null,
    Action<IDamageable> onHit = null
)
{
    if (owner == null || attackOrigin == null)
        return 0;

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
                int resolvedDamage = damageResolver != null
                    ? damageResolver(damageAmount, target)
                    : damageAmount;
                target.TakeDamage(resolvedDamage);
                onHit?.Invoke(target);
                break;
            }
        }
    }

    return damaged.Count;
}
}
