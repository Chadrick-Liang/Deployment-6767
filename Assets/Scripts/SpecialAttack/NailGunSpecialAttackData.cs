using UnityEngine;

[CreateAssetMenu(
    fileName = "NailGunSpecialAttack",
    menuName = "Weapons/Special Attacks/Nail Gun"
)]
public class NailGunSpecialAttackData : SpecialAttackData
{
    [Header("Nailgun Overdrive Settings")]

    [SerializeField, Min(0.1f)]
    private float duration = 5f;

    [SerializeField, Min(1f)]
    private float attackRateMultiplier = 2f;

    public float Duration => duration;
    public float AttackRateMultiplier => attackRateMultiplier;
}
