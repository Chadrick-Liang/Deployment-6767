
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

    [Header("Attack Presentation")]
    [SerializeField] private WeaponAim weaponAim;
    [Tooltip("Optional muzzle flash at the fire point (ranged weapons). Found under the FirePoint if left empty.")]
    [SerializeField] private MuzzleFlash muzzleFlash;
    [SerializeField] private WeaponSwing weaponSwing;

    [Header("Audio")]
    [SerializeField] private AudioSource gunAudioSource;
    [Tooltip("Plays when the wrench deflects an enemy projectile (Deflect skill).")]
    [SerializeField] private AudioClip deflectSound;

    private AudioSource fullSpinLoop;

    // special attack references
    [Header("Wrench Special Attack")]
    [SerializeField] private WrenchSpecialAttackData wrenchSpecialData;
    [SerializeField] private GameObject wrenchProjectilePrefab;
    [Header("Nailgun Special Attack")]
    [SerializeField] private NailGunSpecialAttackData nailGunSpecialData;

    private WeaponData currentWeapon;
    private float nextAttackTime;
    private bool isMeleeAttacking;
    private Vector2 currentMeleeDirection = Vector2.right;
    private Vector3 rangedSpriteLocalPosition;

    // Melee combo tracking
    private int currentComboSwing;
    private float comboWindowEnd;
    [SerializeField] private float comboInputWindow = 2f;

    private PlayerSkillManager skillManager;
    private PlayerStats playerStats;

    // Attack speed / damage come from PlayerStats; fall back to the weapon asset without one.
    private float BaseAttackRate =>
        playerStats != null ? playerStats.AttackSpeed : currentWeapon.attackRate;

    // updated based on glass cannon skill and player stats
    private int RollDamage(float multiplier = 1f)
{
    float glassCannonMultiplier = skillManager != null
        ? skillManager.DamageDealtMultiplier
        : 1f;

    float finalMultiplier = multiplier * glassCannonMultiplier;

    return playerStats != null
        ? playerStats.RollAttackDamage(finalMultiplier)
        : Mathf.RoundToInt(currentWeapon.damage * finalMultiplier);
}
    private PlayerAnimationController playerAnimation;

    public bool IsRangedWeapon => currentWeapon is RangedWeaponData;
    public bool IsMeleeAttacking => isMeleeAttacking;
    public bool CanDeflect =>
    isMeleeAttacking &&
    currentWeapon is MeleeWeaponData;

    // speacial attack ui
    public WeaponData CurrentWeapon => currentWeapon;
    public event System.Action OnWeaponChanged;

    // special attack variables
    private SpecialAttackCharge specialCharge;
    private bool isWrenchAway;
    private float wrenchReturnTime;
    private bool isNailGunSpecialActive;
    private float nailGunSpecialEndTime;

    // Flame outline on the player while a special is active.
    private SpriteOutlineGlow outlineGlow;

    public bool IsAttacking =>
        !PauseController.BlockGameplayInput &&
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
        specialCharge = GetComponentInParent<SpecialAttackCharge>();
        playerStats = GetComponentInParent<PlayerStats>();

        Transform playerRoot = playerAnimation != null ? playerAnimation.transform : transform.root;
        outlineGlow = playerRoot.GetComponentInChildren<SpriteOutlineGlow>(true);

        if (weaponAim == null)
            weaponAim = GetComponent<WeaponAim>();

        if (weaponSwing == null)
            weaponSwing = GetComponent<WeaponSwing>();

        if (muzzleFlash == null && firePoint != null)
            muzzleFlash = firePoint.GetComponentInChildren<MuzzleFlash>(true);

        // Keeps older prefab and scene instances functional until they are
        // resaved with the component explicitly attached.
        if (weaponSwing == null)
            weaponSwing = gameObject.AddComponent<WeaponSwing>();

        if (weaponSprite != null)
            rangedSpriteLocalPosition = weaponSprite.transform.localPosition;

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
        UpdateWrenchRecovery();
        UpdateNailGunSpecialAttack();

        // Flame outline while a special is active: Nailgun overdrive, or the wrench is away.
        if (outlineGlow != null)
            outlineGlow.SetFlame(isNailGunSpecialActive || isWrenchAway);

        if (currentWeapon == null || Mouse.current == null)
            return;

        if (PauseController.BlockGameplayInput)
            return;

        if (EventSystem.current != null &&
    EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        // Melee weapons use individual clicks.
if (currentWeapon is MeleeWeaponData)
{
    // Right-click activates the special attack.
    if (Mouse.current.rightButton.wasPressedThisFrame)
    {
        HandleWrenchSpecialAttack();
    }

    // Cannot perform normal melee attacks while wrench is away.
    if (isWrenchAway)
        return;

    if (Mouse.current.leftButton.wasPressedThisFrame)
    {
        HandleMeleeInput();
    }

    return;
}

        // Ranged weapons retain hold-to-fire behaviour.
        // Right-click activates the Nailgun special attack.
        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            HandleNailGunSpecialAttack();
        }
        
        // Normal ranged firing.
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

        // Respect the attack speed stat between swings.
        if (Time.time < nextAttackTime)
            return;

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

    // special melee attack method
    private void HandleWrenchSpecialAttack()
{
    // Prevent throwing during another attack or while wrench is away.
    if (isWrenchAway || isMeleeAttacking)
        return;

    if (!(currentWeapon is MeleeWeaponData meleeWeapon))
        return;

    // Check required references.
    if (wrenchSpecialData == null ||
        wrenchProjectilePrefab == null ||
        specialCharge == null)
    {
        Debug.LogWarning(
            "[Wrench Special] Missing references!"
        );
        return;
    }

    // Check cooldown.
if (!specialCharge.IsReady)
{
    Debug.Log(
        $"[Wrench Special] On cooldown! " +
        $"{specialCharge.RemainingCooldown:F1}s remaining."
    );
    return;
}

    // Make sure the prefab has its projectile script.
    if (wrenchProjectilePrefab.GetComponent<WrenchProjectile>() == null)
    {
        Debug.LogError(
            "[Wrench Special] Projectile prefab is missing WrenchProjectile!"
        );
        return;
    }

    // Get direction towards the cursor.
    Vector2 direction = Vector2.right;

    if (weaponAim != null &&
        weaponAim.TryGetPointerDirection(out Vector2 pointerDirection))
    {
        direction = pointerDirection;
    }
    else if (weaponPivot != null)
    {
        direction = weaponPivot.right;
    }

    if (direction.sqrMagnitude < 0.001f)
        return;

    direction.Normalize();

    // Spawn the projectile at the weapon pivot.
    Transform spawnPoint = weaponPivot != null
        ? weaponPivot
        : transform;

    GameObject projectileObject = Instantiate(
        wrenchProjectilePrefab,
        spawnPoint.position,
        Quaternion.identity
    );

    WrenchProjectile projectile =
        projectileObject.GetComponent<WrenchProjectile>();

    // Start cooldown only after successfully creating the projectile.
if (!specialCharge.TryStartCooldown())
{
    Destroy(projectileObject);
    return;
}

    // Calculate special attack damage.
    int specialDamage = RollDamage(wrenchSpecialData.DamageMultiplier);

    // Initialise the projectile.
    projectile.Initialize(
        direction,
        specialDamage,
        wrenchSpecialData.ProjectileSpeed,
        wrenchSpecialData.MaxTravelDistance,
        wrenchSpecialData.RotationSpeed,
        meleeWeapon.EnemyLayers,
        OnWrenchProjectileDestroyed
    );

    isWrenchAway = true;
    wrenchReturnTime = 0f;

    // Hide the wrench from the player's hand.
    if (weaponSprite != null)
        weaponSprite.enabled = false;

    Debug.Log(
        $"[Wrench Special] Thrown! Damage: {specialDamage}"
    );
}
    // 2 additional methods for special attack
    private void OnWrenchProjectileDestroyed()
{
    Debug.Log("[Wrench Special] Projectile disappeared. Recovery started!");

    wrenchReturnTime =
        Time.time + wrenchSpecialData.RecoveryTime;
}

    private void UpdateWrenchRecovery()
    {
    if (!isWrenchAway || wrenchReturnTime <= 0f)
        return;

    if (Time.time < wrenchReturnTime)
        return;

    isWrenchAway = false;
    wrenchReturnTime = 0f;

    if (weaponSprite != null)
        weaponSprite.enabled = true;

    Debug.Log("[Wrench Special] Wrench returned!");
    }


    // special ranged attack method
    private void HandleNailGunSpecialAttack()
{
    // Only allow the special while the Nailgun is equipped.
    if (currentWeapon != nailGunWeapon ||
        !(currentWeapon is RangedWeaponData))
    {
        return;
    }

    // Prevent activating again while already active.
    if (isNailGunSpecialActive)
    {
        Debug.Log("[Nailgun Special] Already active!");
        return;
    }

    // Check references.
    if (nailGunSpecialData == null ||
        specialCharge == null)
    {
        Debug.LogWarning(
            "[Nailgun Special] Missing references!"
        );
        return;
    }

    // Check cooldown.
if (!specialCharge.IsReady)
{
    Debug.Log(
        $"[Nailgun Special] On cooldown! " +
        $"{specialCharge.RemainingCooldown:F1}s remaining."
    );
    return;
}

    // Consume 10 charge.
    if (!specialCharge.TryStartCooldown())
        return;

    // Activate Overdrive.
    isNailGunSpecialActive = true;

    nailGunSpecialEndTime =
        Time.time + nailGunSpecialData.Duration;

    // Allow the next shot to fire immediately.
    nextAttackTime = Time.time;

    Debug.Log(
        "[Nailgun Special] OVERDRIVE ACTIVATED! " +
        "Attack rate x" +
        nailGunSpecialData.AttackRateMultiplier +
        " for " +
        nailGunSpecialData.Duration +
        " seconds."
    );
}
    // expiry method for special ranged attack
    private void UpdateNailGunSpecialAttack()
    {
    if (!isNailGunSpecialActive)
        return;

    if (Time.time < nailGunSpecialEndTime)
        return;

    isNailGunSpecialActive = false;
    nailGunSpecialEndTime = 0f;

    Debug.Log("[Nailgun Special] OVERDRIVE ENDED!");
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
        weaponSwing?.CancelSwing();

        currentComboSwing = 0;
        comboWindowEnd = 0f;

        if (weaponSprite != null)
        {
            weaponSprite.enabled = true;
            weaponSprite.sprite = currentWeapon.weaponSprite;
            weaponSprite.transform.localPosition =
                currentWeapon is MeleeWeaponData
                    ? Vector3.zero
                    : rangedSpriteLocalPosition;
        }

        Debug.Log("[WeaponShoot] Weapon selected: " + currentWeapon.weaponName);

        // for special attack ui
        OnWeaponChanged?.Invoke();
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

            // Wall Pin only applies to the Nailgun.
float stunDuration = currentWeapon == nailGunWeapon
    ? skillManager.WallPinStunDuration
    : 0f;

float stunDistance = skillManager.WallPinDistance;

            // Magnetic Nails only applies to the Nailgun.
float homingRadius = currentWeapon == nailGunWeapon
    ? skillManager.MagneticHomingRadius
    : 0f;

float homingTurnSpeed = currentWeapon == nailGunWeapon
    ? skillManager.MagneticTurningSpeed
    : 0f;

            // Knockback only applies to the Nailgun
float knockbackChance = currentWeapon == nailGunWeapon
    ? skillManager.KnockbackChance
    : 0f;

float knockbackDistance = currentWeapon == nailGunWeapon
    ? skillManager.KnockbackDistance
    : 0f;

rangedWeapon.AttackWithBulletCount(
    gameObject,
    origin,
    direction,
    nailCount,
    bounceCount,
    RollDamage(),
    skillManager.PiercingCount,
    stunDuration,
    stunDistance,
    homingRadius,
    homingTurnSpeed,knockbackChance,
    knockbackDistance
    
);
        }
        else if (currentWeapon is RangedWeaponData plainRanged)
        {
            plainRanged.AttackWithBulletCount(
                gameObject, origin, direction, plainRanged.bulletCount, 0, RollDamage());
        }
        else
        {
            currentWeapon.Attack(gameObject, origin, direction);
        }

        if (playerAnimation != null)
            playerAnimation.PlayShoot();

        if (muzzleFlash != null)
            muzzleFlash.Flash();

        PlayAttackSound();

        // for special range attack
        float attackRateMultiplier = 1f;
        
        // Only apply the multiplier to the Nailgun.
if (isNailGunSpecialActive &&
    currentWeapon == nailGunWeapon)
{
    attackRateMultiplier =
        nailGunSpecialData.AttackRateMultiplier;
}

float effectiveAttackRate =
    BaseAttackRate * attackRateMultiplier;

nextAttackTime = Time.time +
    1f / Mathf.Max(0.1f, effectiveAttackRate);

    }

    private void StartMeleeAttack()
    {
        nextAttackTime = Time.time +
            1f / Mathf.Max(0.1f, BaseAttackRate);

        // Third swing + Full Spin skill unlocked.
        if (currentComboSwing == 3 &&
            skillManager != null &&
            skillManager.FullSpinDamageMultiplier > 0f)
        {
            Debug.Log("[Wrench Combo] FULL SPIN ACTIVATED!");

            isMeleeAttacking = true;

            // The full-spin body clip already contains the wrench artwork.
            // Hide the standalone weapon so it is not drawn twice.
            if (weaponSprite != null)
                weaponSprite.enabled = false;

            if (playerAnimation != null)
                playerAnimation.PlayFullSpin();

            if (currentWeapon is MeleeWeaponData spinWeapon)
            {
                SfxPlayer.StopLoop(ref fullSpinLoop);
                fullSpinLoop = SfxPlayer.StartLoop(spinWeapon.fullSpinLoopSound, transform,
                    gunAudioSource != null ? gunAudioSource.outputAudioMixerGroup : null);

                // A dedicated Full Spin sound replaces the normal swing sound.
                if (spinWeapon.fullSpinStartSound != null)
                {
                    if (gunAudioSource != null)
                        gunAudioSource.PlayOneShot(spinWeapon.fullSpinStartSound);
                    return;
                }
            }
        }
        else
        {
            if (!(currentWeapon is MeleeWeaponData meleeWeapon) ||
                weaponSwing == null)
            {
                return;
            }

            Vector2 direction = weaponPivot != null
                ? (Vector2)weaponPivot.right
                : Vector2.right;

            if (weaponAim != null &&
                weaponAim.TryGetPointerDirection(out Vector2 pointerDirection))
            {
                direction = pointerDirection;
            }

            currentMeleeDirection = direction.normalized;
            Transform playerRoot = transform.root;

            // One swing lasts exactly one attack interval, so swings/sec = attack speed.
            weaponSwing.SetDuration(1f / Mathf.Max(0.1f, BaseAttackRate));

            if (!weaponSwing.TrySwing(
                    meleeWeapon,
                    playerRoot.gameObject,
                    playerRoot,
                    currentMeleeDirection,
                    FinishMeleeAttack,
                    RollDamage()))
            {
                return;
            }

            isMeleeAttacking = true;
        }

        PlayAttackSound();
    }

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
            int fullSpinDamage = RollDamage(skillManager.FullSpinDamageMultiplier);

            Debug.Log(
                $"[Full Spin] 360 attack! Damage: {fullSpinDamage}, " +
                $"Radius: {meleeWeapon.finisherAttackRange}"
            );

            int spinHits = meleeWeapon.AttackInCircle(
                playerRoot.gameObject,
                playerRoot,
                meleeWeapon.finisherAttackRange,
                fullSpinDamage
            );

            if (spinHits > 0)
                PlayMeleeHitSound(meleeWeapon, true);

            return;
        }

        // Normal first and second Wrench swings.
        int hits = meleeWeapon.AttackWithRange(
            playerRoot.gameObject,
            playerRoot,
            currentMeleeDirection,
            meleeWeapon.normalAttackRange,
            RollDamage()
        );

        if (hits > 0)
            PlayMeleeHitSound(meleeWeapon, false);
    }


    // Called by MeleeAnimationRelay at the end of the swing.
    public void FinishMeleeAttack()
    {
        isMeleeAttacking = false;
        SfxPlayer.StopLoop(ref fullSpinLoop);

        if (weaponSprite != null)
            weaponSprite.enabled = true;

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


    // Layered on top of the swing whoosh, only when the swing connects.
    private void PlayMeleeHitSound(MeleeWeaponData melee, bool fullSpin)
    {
        AudioClip clip = fullSpin && melee.fullSpinHitSound != null
            ? melee.fullSpinHitSound
            : melee.hitSound;

        if (gunAudioSource != null && clip != null)
            gunAudioSource.PlayOneShot(clip);
    }

    /// <summary>Called by PlayerHealth when a projectile is deflected.</summary>
    public void PlayDeflectSound()
    {
        if (gunAudioSource != null && deflectSound != null)
            gunAudioSource.PlayOneShot(deflectSound);
    }

    private void PlayAttackSound()
    {
        if (gunAudioSource != null &&
            currentWeapon.attackSound != null)
        {
            gunAudioSource.PlayOneShot(currentWeapon.attackSound);
        }
    }
}
