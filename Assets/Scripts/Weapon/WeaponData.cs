
using UnityEngine;

public abstract class WeaponData : ScriptableObject
{
    [Header("Weapon Information")]
    public string weaponName;
    public Sprite weaponSprite;
    [Header("Audio")]
    public AudioClip attackSound;

    [Range(0f, 1f)]
    public float attackVolume = 1f;

    [Header("Combat")]
    [Min(0f)] public int damage = 1;
    [Min(0.1f)] public float attackRate = 2f;

    // Each weapon type implements its own attack
    public abstract void Attack(
        GameObject owner,
        Transform attackOrigin,
        Vector2 direction
    );
}
