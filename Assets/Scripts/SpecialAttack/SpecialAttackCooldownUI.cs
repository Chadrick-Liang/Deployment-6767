using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shows the current weapon's special attack icon in the special attack slot.
/// The cooldown visuals are drawn by the AbilityCooldownUI on the slot's
/// AbilityCooldown child, the same as the dash slot.
/// </summary>
public class SpecialAttackCooldownUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private WeaponShoot weaponShoot;

    [Header("UI")]
    [Tooltip("The slot's icon. AbilityCooldownUI copies this sprite into its cooldown pie.")]
    [SerializeField] private Image iconImage;

    private bool subscribed;

    private void OnEnable()
    {
        TrySubscribe();
        UpdateWeaponIcon();
    }

    private void OnDisable()
    {
        if (weaponShoot != null && subscribed)
            weaponShoot.OnWeaponChanged -= UpdateWeaponIcon;
        subscribed = false;
    }

    private void Update()
    {
        // The GameUI prefab can't link to a scene's Player, so keep looking
        // until the player's WeaponShoot exists.
        if (!subscribed)
        {
            TrySubscribe();
            UpdateWeaponIcon();
        }
    }

    private void TrySubscribe()
    {
        if (subscribed) return;

        if (weaponShoot == null)
            weaponShoot = FindFirstObjectByType<WeaponShoot>();

        if (weaponShoot == null) return;

        weaponShoot.OnWeaponChanged += UpdateWeaponIcon;
        subscribed = true;
    }

    private void UpdateWeaponIcon()
    {
        if (weaponShoot == null || iconImage == null)
            return;

        WeaponData weapon = weaponShoot.CurrentWeapon;

        if (weapon != null && weapon.specialAttackIcon != null)
            iconImage.sprite = weapon.specialAttackIcon;
    }
}
