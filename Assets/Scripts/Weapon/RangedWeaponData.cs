using UnityEngine;

[CreateAssetMenu(
    fileName = "NewRangedWeapon",
    menuName = "Weapons/Ranged Weapon"
)]
public class RangedWeaponData : WeaponData
{
    [Header("Projectile Settings")]
    public GameObject bulletPrefab;

    [Min(0f)] public float bulletSpeed = 15f;
    [Min(1)] public int bulletCount = 1;
    [Range(0f, 180f)] public float spreadAngle = 0f;

    public override void Attack(
        GameObject owner,
        Transform attackOrigin,
        Vector2 direction
    )
    {
    // Normal attack without skill overrides
    AttackWithBulletCount(
        owner,
        attackOrigin,
        direction,
        bulletCount
    );
}

public void AttackWithBulletCount(
    GameObject owner,
    Transform attackOrigin,
    Vector2 direction,
    int requestedBulletCount,
    int ricochetCount = 0,
    int damageAmount = -1, // < 0 = use this asset's damage
    int piercingCount = 0,
    float stunDuration = 0f,
    float stunDistance = 3f,
    float homingRadius = 0f,
    float homingTurnSpeed = 0f,
    float homingChance = 0f,
    float knockbackChance = 0f,
    float knockbackDistance = 0f,
    RoomController homingRoom = null,
    float extraBulletDamageMultiplier = 1f   // Multi-Nail: nails after the first (index 0) deal this much

)
{
        int bulletDamage = damageAmount >= 0 ? damageAmount : damage;
        // Extra nails: rounded, but never below 1 so they always do something.
        int extraBulletDamage = extraBulletDamageMultiplier >= 1f
            ? bulletDamage
            : Mathf.Max(1, Mathf.RoundToInt(bulletDamage * extraBulletDamageMultiplier));

        if (bulletPrefab == null || attackOrigin == null)
            return;

        int count = Mathf.Max(1, requestedBulletCount);

        for (int i = 0; i < count; i++)
        {
            // The main nail (index 0) takes the middle slot of the fan, so with an odd count it flies straight.
            int slot = (i + count / 2) % count;
            float offset = count == 1
                ? Random.Range(-spreadAngle / 2f, spreadAngle / 2f)
                : Mathf.Lerp(
                    -spreadAngle / 2f,
                    spreadAngle / 2f,
                    (float)slot / (count - 1)
                );

            Vector2 bulletDirection =
                Quaternion.Euler(0f, 0f, offset) *
                direction.normalized;

            GameObject bulletObject = Instantiate(
                bulletPrefab,
                attackOrigin.position,
                Quaternion.FromToRotation(
                    Vector3.right,
                    bulletDirection
                )
            );

            if (bulletObject.TryGetComponent(out Bullet bullet))
            {
                bullet.SetVolley(i, count);
                bullet.Launch(
                    bulletDirection,
                    bulletSpeed,
                    i == 0 ? bulletDamage : extraBulletDamage,
                    owner,
                    ricochetCount,
                    piercingCount,
                    stunDuration,
                    stunDistance,
                    homingRadius,
                    homingTurnSpeed,
                    homingChance,
                    knockbackChance,
                    knockbackDistance,
                    homingRoom
                );
            }
            else
            {
                Debug.LogError(
                    "[RangedWeaponData] Bullet prefab is missing Bullet.cs."
                );

                Destroy(bulletObject);
            }
        }
    }
}
