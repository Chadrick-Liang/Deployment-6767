
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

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
    private bool isMeleeAttacking;

    // Melee combo tracking
    private int currentComboSwing;
    private float comboWindowEnd;
    [SerializeField] private float comboInputWindow = 2f;

    private PlayerSkillManager skillManager;
    private PlayerAnimationController playerAnimation;
    private PlayerFacing playerFacing;

    public bool IsRangedWeapon => currentWeapon is RangedWeaponData;
    public bool IsMeleeAttacking => isMeleeAttacking;
    public bool CanDeflect =>
    isMeleeAttacking &&
    currentWeapon is MeleeWeaponData;

    public bool IsAttacking =>
        Mouse.current != null &&
        Mouse.current.leftButton.isPressed &&
        currentWeapon != null;

    // testing purposes -> allow weapon switching
    [Header("Available Weapons")]
    [SerializeField] private WeaponData nailGunWeapon;
    [SerializeField] private WeaponData wrenchWeapon;

    private void Awake()
    {
        playerAnimation = GetComponentInParent<PlayerAnimationController>();

        // PlayerFacing is on Body, which is a sibling of Weapon.
        playerFacing = transform.root.GetComponentInChildren<PlayerFacing>(true);
    }

    private void Start()
    {
        WeaponData selectedWeapon =
            WeaponRunSelection.SelectedWeapon != null
            ? WeaponRunSelection.SelectedWeapon
            : startingWeapon;

        SetWeapon(selectedWeapon);
        skillManager = GetComponentInParent<PlayerSkillManager>();
    }

    private void Update()
    {
        if (currentWeapon == null || Mouse.current == null)
            return;

        if (EventSystem.current != null &&
    EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        // Melee weapons use individual clicks.
        if (currentWeapon is MeleeWeaponData)
        {
            if (Mouse.current.leftButton.wasPressedThisFrame)
            {
                HandleMeleeInput();
            }

            return;
        }

        // Ranged weapons retain hold-to-fire behaviour.
        if (Mouse.current.leftButton.isPressed &&
            Time.time >= nextAttackTime)
        {
            Attack();
        }
    }

    private void HandleMeleeInput()
    {
        // Ignore clicks while the current swing animation is playing.
        if (isMeleeAttacking)
        {
            Debug.Log("[Wrench Combo] Click ignored: swing still playing.");
            return;
        }

        // Check whether the previous combo window expired.
        if (currentComboSwing > 0 &&
            Time.time > comboWindowEnd)
        {
            Debug.Log("[Wrench Combo] Combo expired. Starting again.");

            currentComboSwing = 0;
        }

        // Start a new combo if this is the first swing.
        if (currentComboSwing == 0)
        {
            currentComboSwing = 1;

            Debug.Log("[Wrench Combo] Swing 1 registered!");

            StartMeleeAttack();
            return;
        }

        // Register the next swing if within the combo window.
        if (currentComboSwing < 3 &&
            Time.time <= comboWindowEnd)
        {
            currentComboSwing++;

            Debug.Log(
                "[Wrench Combo] Swing " +
                currentComboSwing +
                " registered!"
            );

            StartMeleeAttack();
        }
    }



    public void SetWeapon(WeaponData newWeapon)
    {
        if (newWeapon == null)
        {
            Debug.LogWarning("[WeaponShoot] No weapon assigned!");
            return;
        }

        currentWeapon = newWeapon;
        nextAttackTime = 0f;
        isMeleeAttacking = false;

        currentComboSwing = 0;
        comboWindowEnd = 0f;

        // Keep the existing weapon sprite assignment for now.
        if (weaponSprite != null)
            weaponSprite.sprite = currentWeapon.weaponSprite;

        Debug.Log("[WeaponShoot] Weapon selected: " + currentWeapon.weaponName);
    }

    public void SwitchWeapon()
    {
        if (currentWeapon == nailGunWeapon)
        {
            SetWeapon(wrenchWeapon);
        }
        else
        {
            SetWeapon(nailGunWeapon);
        }
    }

    private void Attack()
    {
        if (currentWeapon is MeleeWeaponData)
        {
            StartMeleeAttack();
            return;
        }

        Vector2 direction = weaponPivot != null
            ? weaponPivot.right
            : Vector2.right;

        Transform origin = firePoint != null
            ? firePoint
            : weaponPivot;

        if (currentWeapon is RangedWeaponData rangedWeapon &&
            skillManager != null)
        {
            int nailCount = skillManager.MultiNailCount > 0
                ? skillManager.MultiNailCount
                : rangedWeapon.bulletCount;

            int bounceCount = skillManager.RicochetCount;

            rangedWeapon.AttackWithBulletCount(
                gameObject,
                origin,
                direction,
                nailCount,
                bounceCount
            );
        }
        else
        {
            currentWeapon.Attack(gameObject, origin, direction);
        }

        if (playerAnimation != null)
            playerAnimation.PlayShoot();

        PlayAttackSound();

        nextAttackTime = Time.time +
            1f / Mathf.Max(0.1f, currentWeapon.attackRate);
    }

    private void StartMeleeAttack()
    {
        isMeleeAttacking = true;

        nextAttackTime = Time.time +
            1f / Mathf.Max(0.1f, currentWeapon.attackRate);

        // Third swing + Full Spin skill unlocked.
        if (currentComboSwing == 3 &&
            skillManager != null &&
            skillManager.FullSpinDamageMultiplier > 0f)
        {
            Debug.Log("[Wrench Combo] FULL SPIN ACTIVATED!");

            if (playerAnimation != null)
                playerAnimation.PlayFullSpin();
        }
        else
        {
            if (playerAnimation != null)
                playerAnimation.PlayMelee();
        }

        PlayAttackSound();
    }

    // Called by MeleeAnimationRelay at the impact frame.
    // Called by MeleeAnimationRelay at the impact frame.
    public void ApplyMeleeDamage()
    {
        if (!isMeleeAttacking ||
            !(currentWeapon is MeleeWeaponData meleeWeapon))
            return;

        Transform playerRoot = transform.root;

        // Is this the third swing with Full Spin unlocked?
        bool isFullSpin =
            currentComboSwing == 3 &&
            skillManager != null &&
            skillManager.FullSpinDamageMultiplier > 0f;

        if (isFullSpin)
        {
            int fullSpinDamage = Mathf.RoundToInt(
                meleeWeapon.damage *
                skillManager.FullSpinDamageMultiplier
            );

            Debug.Log(
                $"[Full Spin] 360 attack! Damage: {fullSpinDamage}, " +
                $"Radius: {meleeWeapon.finisherAttackRange}"
            );

            meleeWeapon.AttackInCircle(
                playerRoot.gameObject,
                playerRoot,
                meleeWeapon.finisherAttackRange,
                fullSpinDamage
            );

            return;
        }

        // Normal first and second Wrench swings.
        if (playerFacing == null)
        {
            Debug.LogWarning(
                "[WeaponShoot] PlayerFacing reference not found."
            );
            return;
        }

        Vector2 direction = playerFacing.IsFacingLeft
            ? Vector2.left
            : Vector2.right;

        currentWeapon.Attack(
            playerRoot.gameObject,
            playerRoot,
            direction
        );
    }


    // Called by MeleeAnimationRelay at the end of the swing.
    public void FinishMeleeAttack()
    {
        isMeleeAttacking = false;

        // Final swing completed. Reset everything.
        if (currentComboSwing >= 3)
        {
            Debug.Log("[Wrench Combo] FINISHER completed! Combo reset.");

            currentComboSwing = 0;
            comboWindowEnd = 0f;

            return;
        }

        // Open the next combo input window.
        comboWindowEnd = Time.time + comboInputWindow;

        Debug.Log(
            "[Wrench Combo] Swing " +
            currentComboSwing +
            " finished. Next swing available for " +
            comboInputWindow +
            " seconds."
        );
    }


    private void PlayAttackSound()
    {
        if (gunAudioSource != null &&
            currentWeapon.attackSound != null)
        {
            gunAudioSource.PlayOneShot(
                currentWeapon.attackSound,
                currentWeapon.attackVolume
            );
        }
    }
}
