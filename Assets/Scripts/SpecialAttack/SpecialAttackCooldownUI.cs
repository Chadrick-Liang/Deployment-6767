
using UnityEngine;
using UnityEngine.UI;

public class SpecialAttackCooldownUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private SpecialAttackCharge specialAttackCharge;
    [SerializeField] private WeaponShoot weaponShoot;

    [Header("UI")]
    [SerializeField] private Image pieFill;
    [SerializeField] private Image iconImage;
    [SerializeField] private Image flashImage;
    [SerializeField] private Transform popTarget;

    [Header("Animation")]
    [SerializeField] private float popDuration = 0.2f;
    [SerializeField] private float flashDuration = 0.35f;
    [SerializeField] private float popScale = 1.2f;

    private Vector3 originalScale;
    private float popTimer;
    private float flashTimer;
    private bool wasReady;

    private void Awake()
    {
        // This UI lives in the GameUI prefab, which can't keep links to a scene's Player,
        // so find them when they aren't set (otherwise the icon never shows the weapon's sprite).
        if (weaponShoot == null) weaponShoot = FindFirstObjectByType<WeaponShoot>();
        if (specialAttackCharge == null) specialAttackCharge = FindFirstObjectByType<SpecialAttackCharge>();

        if (popTarget != null)
            originalScale = popTarget.localScale;

        if (pieFill != null)
            pieFill.fillAmount = 1f;

        if (flashImage != null)
            flashImage.enabled = false;
    }

    private void OnEnable()
    {
        if (weaponShoot != null)
            weaponShoot.OnWeaponChanged += UpdateWeaponIcon;

        UpdateWeaponIcon();
    }

    private void OnDisable()
    {
        if (weaponShoot != null)
            weaponShoot.OnWeaponChanged -= UpdateWeaponIcon;
    }

    private void Start()
    {
        wasReady = specialAttackCharge != null &&
                   specialAttackCharge.IsAbilityReady;
    }

    private void Update()
    {
        if (specialAttackCharge == null)
            return;

        bool isReady = specialAttackCharge.IsAbilityReady;
        float progress = specialAttackCharge.CooldownProgress;

        if (pieFill != null)
            pieFill.fillAmount = progress;

        if (iconImage != null)
            iconImage.color = isReady
                ? Color.white
                : new Color(1f, 1f, 1f, 0.45f);

        if (isReady && !wasReady)
            PlayReadyAnimation();

        wasReady = isReady;

        UpdateAnimations();
    }

    private void UpdateWeaponIcon()
    {
        if (weaponShoot == null || iconImage == null)
            return;

        WeaponData weapon = weaponShoot.CurrentWeapon;

        if (weapon != null)
            iconImage.sprite = weapon.specialAttackIcon;
    }

    private void PlayReadyAnimation()
    {
        popTimer = popDuration;
        flashTimer = flashDuration;

        if (flashImage != null)
            flashImage.enabled = true;
    }

    private void UpdateAnimations()
    {
        if (popTarget != null && popTimer > 0f)
        {
            popTimer -= Time.deltaTime;

            float t = 1f - Mathf.Clamp01(popTimer / popDuration);
            float scale = Mathf.Lerp(popScale, 1f, t);

            popTarget.localScale = originalScale * scale;
        }
        else if (popTarget != null)
        {
            popTarget.localScale = originalScale;
        }

        if (flashTimer > 0f)
        {
            flashTimer -= Time.deltaTime;

            if (flashImage != null)
            {
                Color color = flashImage.color;
                color.a = Mathf.Clamp01(flashTimer / flashDuration);
                flashImage.color = color;
            }
        }
        else if (flashImage != null)
        {
            flashImage.enabled = false;
        }
    }
}
