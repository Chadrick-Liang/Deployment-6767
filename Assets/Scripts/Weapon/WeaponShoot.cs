using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponShoot : MonoBehaviour
{
    [Header("Weapon Setup")]
    [SerializeField] private WeaponData startingWeapon;

    [Header("References")]
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private Transform firePoint;
    [SerializeField] private SpriteRenderer weaponSprite;
    [Header("Audio")]
    [SerializeField] private AudioSource gunAudioSource;
    private WeaponData currentWeapon;
    private float nextAttackTime;
    public bool IsRangedWeapon => currentWeapon is RangedWeaponData;

    public bool IsAttacking =>
        Mouse.current != null &&
        Mouse.current.leftButton.isPressed &&
        currentWeapon != null;

    private PlayerSkillManager skillManager;

    private PlayerAnimationController playerAnimation;

    void Awake()
    {
        playerAnimation = GetComponentInParent<PlayerAnimationController>();
    }

    void Start()
    {
        // Use selected weapon, otherwise use Inspector default
        WeaponData selectedWeapon =
            WeaponRunSelection.SelectedWeapon != null
            ? WeaponRunSelection.SelectedWeapon
            : startingWeapon;

        SetWeapon(selectedWeapon);

        skillManager = GetComponentInParent<PlayerSkillManager>();
    }

    void Update()
    {
        if (currentWeapon == null ||
            weaponPivot == null ||
            Mouse.current == null)
        {
            return;
        }

        // Hold left-click to attack
        if (Mouse.current.leftButton.isPressed &&
            Time.time >= nextAttackTime)
        {
            Attack();
        }
    }

    public void SetWeapon(WeaponData newWeapon)
    {
        if (newWeapon == null)
        {
            Debug.LogWarning(
                "[WeaponShoot] No weapon assigned!"
            );
            return;
        }

        currentWeapon = newWeapon;

        // Update weapon sprite
        if (weaponSprite != null)
        {
            weaponSprite.sprite = currentWeapon.weaponSprite;
        }

        nextAttackTime = 0f;

        Debug.Log(
            "[WeaponShoot] Weapon selected: " +
            currentWeapon.weaponName
        );
    }

    private void Attack()
    {
        Vector2 direction = weaponPivot.right;

        Transform origin = firePoint != null
            ? firePoint
            : weaponPivot;

        // Check for skill overrides for ranged weapons
        if (currentWeapon is RangedWeaponData rangedWeapon &&
            skillManager != null)
        {
            int nailCount = skillManager.MultiNailCount > 0
                ? skillManager.MultiNailCount
                : rangedWeapon.bulletCount;

            int bounceCount = skillManager.RicochetCount;

            rangedWeapon.AttackWithBulletCount(
                gameObject, origin, direction, nailCount, bounceCount);
        }
        else
        {
            currentWeapon.Attack(gameObject, origin, direction);
        }

        if (playerAnimation != null)
            playerAnimation.PlayShoot();


        // Play weapon attack sound
        if (gunAudioSource != null &&
            currentWeapon.attackSound != null)
        {
            gunAudioSource.PlayOneShot(
                currentWeapon.attackSound,
                currentWeapon.attackVolume
            );
        }
        nextAttackTime = Time.time +
            1f / Mathf.Max(
                0.1f,
                currentWeapon.attackRate
            );
    }
}
