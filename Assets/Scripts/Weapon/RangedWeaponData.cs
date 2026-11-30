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
    RoomController homingRoom = null

)
{
        int bulletDamage = damageAmount >= 0 ? damageAmount : damage;

        if (bulletPrefab == null || attackOrigin == null)
            return;

        int count = Mathf.Max(1, requestedBulletCount);

        for (int i = 0; i < count; i++)
        {
            float offset = count == 1
                ? Random.Range(-spreadAngle / 2f, spreadAngle / 2f)
                : Mathf.Lerp(
                    -spreadAngle / 2f,
                    spreadAngle / 2f,
                    (float)i / (count - 1)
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
                    bulletDamage,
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
