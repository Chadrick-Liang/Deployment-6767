using UnityEngine;

[CreateAssetMenu(
    fileName = "WrenchSpecialAttack",
    menuName = "Weapons/Special Attacks/Wrench"
)]
public class WrenchSpecialAttackData : SpecialAttackData
{
    [Header("Projectile")]
    [SerializeField, Min(0.1f)]
    private float projectileSpeed = 12f;

    [SerializeField, Min(0.1f)]
    private float maxTravelDistance = 6f;

    [SerializeField]
    private float rotationSpeed = 720f;

    public float ProjectileSpeed => projectileSpeed;
    public float MaxTravelDistance => maxTravelDistance;
    public float RotationSpeed => rotationSpeed;
}
