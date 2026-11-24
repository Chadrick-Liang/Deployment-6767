using UnityEngine;

public abstract class SpecialAttackData : ScriptableObject
{
    [Header("Common Special Attack Settings")]
    [SerializeField, Min(1)]
    private int damageMultiplier = 3;

    [SerializeField, Min(0f)]
    private float recoveryTime = 3f;

    public int DamageMultiplier => damageMultiplier;
    public float RecoveryTime => recoveryTime;
}
