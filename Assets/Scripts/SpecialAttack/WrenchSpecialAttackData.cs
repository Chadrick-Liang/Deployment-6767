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

    [Header("Boomerang")]
    [Tooltip("Fly back to the player after reaching Max Travel Distance. Off = vanish there and come back after Recovery Time.")]
    [SerializeField]
    private bool returnsToPlayer = true;

    [Tooltip("Return flight speed as a multiple of Projectile Speed.")]
    [SerializeField, Min(0.1f)]
    private float returnSpeedMultiplier = 1.25f;

    [Tooltip("Enemies hit on the way out can be hit again on the way back.")]
    [SerializeField]
    private bool hitsOnReturn = true;

    [Tooltip("How close the wrench must get to the player to be caught.")]
    [SerializeField, Min(0.05f)]
    private float catchDistance = 0.4f;

    public float ProjectileSpeed => projectileSpeed;
    public bool ReturnsToPlayer => returnsToPlayer;
    public float ReturnSpeedMultiplier => returnSpeedMultiplier;
    public bool HitsOnReturn => hitsOnReturn;
    public float CatchDistance => catchDistance;
    public float MaxTravelDistance => maxTravelDistance;
    public float RotationSpeed => rotationSpeed;
}
