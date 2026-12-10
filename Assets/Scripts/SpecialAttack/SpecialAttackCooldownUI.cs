using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Swaps the special attack slot's icon to the current weapon's special attack icon.
/// The cooldown itself (pie, dimming, ready flash and pop) is drawn by the AbilityCooldownUI
/// on the slot's AbilityCooldown child, exactly like the dash slot, so it looks the same.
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
        // This UI lives in the GameUI prefab, which can't keep links to a scene's Player,
        // so keep looking until the player's WeaponShoot exists.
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
