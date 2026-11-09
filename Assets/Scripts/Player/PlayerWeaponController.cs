
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerWeaponController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private Transform firePoint;
    [SerializeField] private SpriteRenderer weaponSprite;

    [Header("Current Weapon")]
    [SerializeField] private WeaponData startingWeapon;

    private WeaponData currentWeapon;
    private float nextAttackTime;

    void Start()
    {
        WeaponData selectedWeapon =
            WeaponRunSelection.SelectedWeapon != null
            ? WeaponRunSelection.SelectedWeapon
            : startingWeapon;

        if (selectedWeapon != null)
            SetWeapon(selectedWeapon);
    }

    void Update()
    {
        if (currentWeapon == null ||
            weaponPivot == null ||
            Mouse.current == null)
        {
            return;
        }

        if (Mouse.current.leftButton.isPressed &&
            Time.time >= nextAttackTime)
        {
            Attack();
        }
    }

    public void SetWeapon(WeaponData newWeapon)
    {
        if (newWeapon == null)
            return;

        currentWeapon = newWeapon;

        if (weaponSprite != null)
            weaponSprite.sprite = currentWeapon.weaponSprite;

        nextAttackTime = 0f;

        Debug.Log(
            "[PlayerWeaponController] Selected: " +
            currentWeapon.weaponName
        );
    }

    private void Attack()
    {
        Vector2 direction = weaponPivot.right;

        Transform origin = firePoint != null
            ? firePoint
            : weaponPivot;

        currentWeapon.Attack(
            gameObject,
            origin,
            direction
        );

        nextAttackTime = Time.time +
            1f / Mathf.Max(0.1f, currentWeapon.attackRate);
    }
}
