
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
    [Tooltip("Glint on the wrench after swing 2 when the Full Spin is unlocked. Found on the weapon sprite if left empty.")]
    [SerializeField] private WeaponGlint weaponGlint;
    [Tooltip("Stunned look for the Electric Wrench stun (shared with Wall Pin: grey tint + birds).")]
    [SerializeField] private StunEffectSettings electricStunLook;
    [Tooltip("Body material while the Full Spin plays. Use an UNLIT sprite material so the spin (whose arc is " +
             "part of the body artwork) shows at full brightness like the normal slash. Empty = no change.")]
    [SerializeField] private Material fullSpinBodyMaterial;

    [Header("Dual Wrench Presentation")]
    [Tooltip("Standalone wrench rendered on the player's opposite hand.")]
    [SerializeField] private SpriteRenderer secondaryWrenchRenderer;
    [SerializeField] private SpriteRenderer secondaryElectricWrenchOverlay;
    [SerializeField] private Animator secondaryElectricWrenchOverlayAnimator;

    [Header("Electric Wrench Presentation")]
    [Tooltip("Looping electricity overlay parented to the held weapon sprite.")]
    [SerializeField] private SpriteRenderer electricWrenchOverlay;
    [SerializeField] private Animator electricWrenchOverlayAnimator;
    [Tooltip("Uses the same Slash trigger and Hidden/Slash states as the normal melee slash controller.")]
    [SerializeField] private RuntimeAnimatorController electricSlashAnimatorController;
    [SerializeField] private AudioClip electricWrenchLoopSound;

    private SpriteRenderer bodyRenderer;
    private Material bodyDefaultMaterial;

    [Header("Audio")]
    [SerializeField] private AudioSource gunAudioSource;
    [Tooltip("Plays when the wrench deflects an enemy projectile (Deflect skill).")]
    [SerializeField] private AudioClip deflectSound;
    [Tooltip("AudioSource on the wrench that plays the deflect sound. Falls back to the gun audio source if empty.")]
    [SerializeField] private AudioSource deflectAudioSource;

    [Header("Attack Sound Variation")]
    [Tooltip("Random pitch +/- this much on every gun shot / wrench swing, so rapid repeats don't sound identical. 0 = off.")]
    [SerializeField, Range(0f, 0.3f)] private float attackPitchVariation = 0.06f;
    [Tooltip("Random pitch +/- this much on wrench hit, Full Spin and deflect sounds.")]
    [SerializeField, Range(0f, 0.3f)] private float hitPitchVariation = 0.08f;

    [Header("Skill Audio")]
    [Tooltip("Mixer group for the skill sounds below (Weapon). Empty = the gun audio source's group.")]
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup skillSfxOutput;
    [SerializeField, Range(0f, 0.5f)] private float skillSfxPitchVariation = 0.05f;
    [Tooltip("Electric Wrench: plays when a hit stuns an enemy (when the stun birds appear).")]
    [SerializeField] private AudioClip electricStunSound;
    [Tooltip("Electric Wrench: optional zap layered on the hit sound when a swing connects (any enemy, stunned or not). " +
             "A swing that hits nothing only plays the weapon's normal attack sound. Empty = no extra layer.")]
    [SerializeField] private AudioClip electricHitSound;
    [Tooltip("Wrench Range: extra woosh layered on normal swings while the range bonus is active.")]
    [SerializeField] private AudioClip wrenchRangeWooshSound;
    [Tooltip("Dual Wrench: extra impact layered on the hit sound when a two-wrench swing connects. " +
             "A swing that hits nothing only plays the weapon's normal attack sound. Empty = no extra layer.")]
    [SerializeField] private AudioClip dualWieldSwingSound;

    private AudioSource fullSpinLoop;
    private AudioSource electricWrenchLoop;
    private float electricRobotDamageRemainder;

    [Header("Wrench Projectile Block")]
    [Tooltip("How many enemy bullets one swing (or Full Spin) can block. 0 = no limit. " +
             "Only counts blocks; Deflect is unaffected.")]
    [SerializeField, Min(0)] private int maxBlocksPerSwing = 0;
    private int blocksThisSwing;

    // special attack references
    [Header("Wrench Special Attack")]
    [SerializeField] private WrenchSpecialAttackData wrenchSpecialData;
    [SerializeField] private GameObject wrenchProjectilePrefab;
    [Header("Nailgun Special Attack")]
    [SerializeField] private NailGunSpecialAttackData nailGunSpecialData;

    private WeaponData currentWeapon;
    private float nextAttackTime;
    private bool isMeleeAttacking;
    // True only while the Full Spin body clip drives the attack. Normal swings are driven by
    // WeaponSwing, which deals its own damage, so the body clip's events must be ignored then.
    private bool isFullSpinAttack;
    private Vector2 currentMeleeDirection = Vector2.right;
    private Vector3 rangedSpriteLocalPosition;

    // Melee combo tracking
    private int currentComboSwing;
    private float comboWindowEnd;
    [SerializeField] private float comboInputWindow = 2f;

    private PlayerSkillManager skillManager;
    private PlayerStats playerStats;
    private PlayerRoomTracker playerRoomTracker;

    // Attack speed / damage come from PlayerStats; fall back to the weapon asset without one.
    private float BaseAttackRate =>
        playerStats != null ? playerStats.AttackSpeed : currentWeapon.attackRate;

    private float ActiveWrenchAttackSpeedMultiplier =>
        IsDualWrenchActive && skillManager != null
            ? skillManager.WrenchAttackSpeedMultiplier
            : 1f;

    private float EffectiveMeleeAttackRate =>
        BaseAttackRate * ActiveWrenchAttackSpeedMultiplier;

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

    private int RollWrenchDamage(float multiplier = 1f)
    {
        float electricMultiplier = IsElectricWrenchActive
            ? 1f + skillManager.ElectricWrenchDamageBonus
            : 1f;
        return RollDamage(multiplier * electricMultiplier);
    }

    private PlayerAnimationController playerAnimation;

    public bool IsRangedWeapon => currentWeapon is RangedWeaponData;
    public bool IsMeleeAttacking => isMeleeAttacking;
    // Full Spin has no slash arc: any enemy bullet that reaches the player mid-spin is deflected.
    // Normal swings deflect only on contact with the drawn slash arc (see WeaponSwing).
    public bool CanDeflect =>
    isMeleeAttacking &&
    isFullSpinAttack &&
    currentWeapon is MeleeWeaponData;

    /// <summary>True if a normal swing's slash arc is touching this bullet right now.</summary>
    public bool IsBulletInSlashArc(Bullet bullet) =>
        isMeleeAttacking &&
        !isFullSpinAttack &&
        weaponSwing != null &&
        weaponSwing.IsTouchingSlash(bullet);

    /// <summary>True if the current normal swing's guard covers this bullet (it's coming from the side being swung at).</summary>
    public bool IsGuardingAgainst(Bullet bullet) =>
        isMeleeAttacking &&
        !isFullSpinAttack &&
        weaponSwing != null &&
        weaponSwing.IsGuarding(bullet);

    /// <summary>Deflect skill: send an enemy bullet back at its shooter. Called by WeaponSwing on arc contact.</summary>
    public bool TryDeflectBullet(Bullet bullet)
    {
        if (bullet == null ||
            skillManager == null ||
            !skillManager.IsDeflectUnlocked)
            return false;

        bool deflected = bullet.Deflect(
            transform.root.gameObject,
            skillManager.DeflectedProjectileDamageMultiplier);

        if (deflected)
            PlayDeflectSound();

        return deflected;
    }

    /// <summary>
    /// The one place enemy projectiles are stopped by the Wrench, for BOTH timing checks:
    /// the slash arc touching the bullet (WeaponSwing) and the bullet reaching the player mid-swing /
    /// mid-Full-Spin (PlayerHealth.TryDeflectProjectile). So Block and Deflect always share the same timing.
    /// Deflect skill: send it back. Otherwise (no skill, or a bullet that can't be deflected): block it.
    /// </summary>
    public bool HandleMeleeProjectile(Bullet bullet)
    {
        if (bullet == null)
            return false;

        // Deflect skill: redirect the projectile instead of destroying it.
        if (skillManager != null && skillManager.IsDeflectUnlocked && TryDeflectBullet(bullet))
            return true;

        return TryBlockBullet(bullet);
    }

    /// <summary>Base Wrench block: the projectile explodes and is destroyed. Respects Max Blocks Per Swing.</summary>
    public bool TryBlockBullet(Bullet bullet)
    {
        if (bullet == null)
            return false;

        if (maxBlocksPerSwing > 0 && blocksThisSwing >= maxBlocksPerSwing)
            return false;

        if (!bullet.PlayExplosion())   // false if it's already exploding
            return false;

        blocksThisSwing++;
        return true;
    }


    // speacial attack ui
    public WeaponData CurrentWeapon => currentWeapon;
    public event System.Action OnWeaponChanged;

    // special attack variables
    private SpecialAttackCharge specialCharge;
    private bool isWrenchAway;
    private bool hasRemainingWrenchWhileThrown;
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

    private FullSpinRangeIndicator fullSpinRange;

    [Tooltip("Share of the Wrench Range skill's bonus the Full Spin radius gets (0.5 = half). " +
             "The spin covers a whole circle, so the full bonus adds a lot of area.")]
    [SerializeField, Range(0f, 1f)] private float fullSpinRangeBonusShare = 1f;

    // Full Spin hit radius: the wrench's finisher range plus part of the Wrench Range skill bonus.
    // Used for both the hit check and the blue range circle, so they always match.
    private float FullSpinRadius(MeleeWeaponData weapon) =>
        weapon.finisherAttackRange +
        (skillManager != null ? skillManager.MeleeRangeBonus * fullSpinRangeBonusShare : 0f);

    private void Awake()
    {
        playerAnimation = GetComponentInParent<PlayerAnimationController>();
        specialCharge = GetComponentInParent<SpecialAttackCharge>();
        playerStats = GetComponentInParent<PlayerStats>();
        playerRoomTracker = transform.root.GetComponent<PlayerRoomTracker>();

        Transform playerRoot = playerAnimation != null ? playerAnimation.transform : transform.root;
        outlineGlow = playerRoot.GetComponentInChildren<SpriteOutlineGlow>(true);

        if (weaponAim == null)
            weaponAim = GetComponent<WeaponAim>();

        // Light blue circle showing the Full Spin's hit radius (added at runtime if not set up).
        fullSpinRange = GetComponent<FullSpinRangeIndicator>();
        if (fullSpinRange == null)
            fullSpinRange = gameObject.AddComponent<FullSpinRangeIndicator>();
        fullSpinRange.SetFollowTarget(transform.root);

        if (weaponSwing == null)
            weaponSwing = GetComponent<WeaponSwing>();

        if (muzzleFlash == null && firePoint != null)
            muzzleFlash = firePoint.GetComponentInChildren<MuzzleFlash>(true);

        if (weaponGlint == null && weaponSprite != null)
            weaponGlint = weaponSprite.GetComponent<WeaponGlint>();

        bodyRenderer = transform.root.Find("Body")?.GetComponent<SpriteRenderer>();
        if (bodyRenderer != null)
            bodyDefaultMaterial = bodyRenderer.sharedMaterial;

        // Keeps older prefab and scene instances functional until they are
        // resaved with the component explicitly attached.
        if (weaponSwing == null)
            weaponSwing = gameObject.AddComponent<WeaponSwing>();

        EnsureSecondaryWrenchPresentation();

        if (weaponSprite != null)
            rangedSpriteLocalPosition = weaponSprite.transform.localPosition;

    }

    private void Start()
    {
        WeaponData selectedWeapon =
            CurrentRun.Weapon != null
            ? CurrentRun.Weapon
            : startingWeapon;

        SetWeapon(selectedWeapon);
        skillManager = GetComponentInParent<PlayerSkillManager>();
        RefreshWrenchPresentation();
    }

    private void Update()
    {
        UpdateWrenchRecovery();
        UpdateNailGunSpecialAttack();
        RefreshWrenchPresentation();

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

            // A normal build has no wrench to attack with while it is away. Dual
            // Wrench keeps one in hand and temporarily uses the single-wrench path.
            if (!CanUseHeldWrench)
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

        bool throwingFromDualWield = IsDualWrenchActive;

        // With Dual Wrench, throw the offhand copy and keep the primary wrench.
        Transform spawnPoint = throwingFromDualWield && secondaryWrenchRenderer != null
            ? secondaryWrenchRenderer.transform
            : weaponPivot != null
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
            wrenchSpecialData.ReturnsToPlayer
                ? OnWrenchProjectileCaught
                : OnWrenchProjectileDestroyed,
            // Boomerang flies back to the player's weapon pivot.
            wrenchSpecialData.ReturnsToPlayer
                ? (weaponPivot != null ? weaponPivot : transform)
                : null,
            wrenchSpecialData.ReturnSpeedMultiplier,
            wrenchSpecialData.HitsOnReturn,
            wrenchSpecialData.CatchDistance
        );

        hasRemainingWrenchWhileThrown = throwingFromDualWield;
        isWrenchAway = true;
        wrenchReturnTime = 0f;

        // A single-wrench build has thrown its only wrench. A dual-wrench build
        // keeps the primary visible and attacks normally until the offhand returns.
        if (weaponSprite != null)
            weaponSprite.enabled = hasRemainingWrenchWhileThrown;
        RefreshWrenchPresentation();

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

    // Boomerang caught: the wrench is back in hand right away (UpdateWrenchRecovery restores it).
    private void OnWrenchProjectileCaught()
    {
        Debug.Log("[Wrench Special] Boomerang caught!");

        wrenchReturnTime = Time.time;
    }

    private void UpdateWrenchRecovery()
    {
        if (!isWrenchAway || wrenchReturnTime <= 0f)
            return;

        if (Time.time < wrenchReturnTime)
            return;

        isWrenchAway = false;
        hasRemainingWrenchWhileThrown = false;
        wrenchReturnTime = 0f;

        if (weaponSprite != null)
            weaponSprite.enabled = true;
        RefreshWrenchPresentation();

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
        isFullSpinAttack = false;
        if (fullSpinRange != null)
            fullSpinRange.Hide();
        weaponSwing?.CancelSwing();
        playerAnimation?.ResetAttackPlaybackSpeed();
        weaponGlint?.Stop();
        SetFullSpinBodyLook(false);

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

        RefreshWrenchPresentation();

        Debug.Log("[WeaponShoot] Weapon selected: " + currentWeapon.weaponName);

        // for special attack ui
        OnWeaponChanged?.Invoke();
    }

    public void SwitchWeapon()
    {
        if (currentWeapon == nailGunWeapon)
        {
            SetWeapon(wrenchWeapon);
            CurrentRun.StartNew(wrenchWeapon);
        }
        else
        {
            SetWeapon(nailGunWeapon);
            CurrentRun.StartNew(nailGunWeapon);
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

            float homingChance = currentWeapon == nailGunWeapon
            ? skillManager.MagneticHomingChance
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
                homingTurnSpeed, 
                homingChance,
                knockbackChance,
                knockbackDistance,
playerRoomTracker != null
    ? playerRoomTracker.CurrentRoom
    : null,
                skillManager.MultiNailCount > 0 ? skillManager.MultiNailExtraDamageMultiplier : 1f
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
        if (weaponGlint != null)
            weaponGlint.Stop();

        blocksThisSwing = 0;   // every swing / Full Spin gets a fresh block count

        nextAttackTime = Time.time +
            1f / Mathf.Max(0.1f, EffectiveMeleeAttackRate);

        // Third swing + Full Spin skill unlocked.
        if (currentComboSwing == 3 &&
            skillManager != null &&
            skillManager.FullSpinDamageMultiplier > 0f)
        {
            Debug.Log("[Wrench Combo] FULL SPIN ACTIVATED!");

            isMeleeAttacking = true;
            isFullSpinAttack = true;

            // The full-spin body clip already contains the wrench artwork.
            // Hide the standalone weapon so it is not drawn twice.
            if (weaponSprite != null)
                weaponSprite.enabled = false;
            RefreshWrenchPresentation();

            if (playerAnimation != null)
                playerAnimation.PlayFullSpin(ActiveWrenchAttackSpeedMultiplier);

            SetFullSpinBodyLook(true);

            if (currentWeapon is MeleeWeaponData spinWeapon)
            {
                // Same radius ApplyMeleeDamage hits with.
                if (fullSpinRange != null)
                    fullSpinRange.Show(FullSpinRadius(spinWeapon));

                SfxPlayer.StopLoop(ref fullSpinLoop);
                fullSpinLoop = SfxPlayer.StartLoop(spinWeapon.fullSpinLoopSound, transform,
                    gunAudioSource != null ? gunAudioSource.outputAudioMixerGroup : null);

                // A dedicated Full Spin sound replaces the normal swing sound.
                if (spinWeapon.fullSpinStartSound != null)
                {
                    PlayWeaponSfx(spinWeapon.fullSpinStartSound, gunAudioSource, attackPitchVariation);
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

            Transform playerRoot = transform.root;
            Vector2 direction = weaponPivot != null
                ? (Vector2)weaponPivot.right
                : Vector2.right;

            // Aim from the player's centre: that's where the hit wedge is measured from.
            // (Aiming from the hand, which sits off to the side, tilted the swing away from
            // enemies close to the player, so some swings missed what the cursor was on.)
            if (weaponAim != null &&
                weaponAim.TryGetPointerDirectionFrom(playerRoot.position, out Vector2 pointerDirection))
            {
                direction = pointerDirection;
            }

            currentMeleeDirection = direction.normalized;
            float normalDamageMultiplier = IsDualWrenchActive
                ? skillManager.DualWrenchDamageMultiplier
                : 1f;

            // One swing lasts exactly one attack interval, so swings/sec = attack speed.
            weaponSwing.SetDuration(
                1f / Mathf.Max(0.1f, EffectiveMeleeAttackRate));

            float rangeBonus = skillManager != null
    ? skillManager.MeleeRangeBonus
    : 0f;

            // Hit sounds play once per swing (not once per enemy), and only if the swing connects.
            bool swingConnected = false;

if (!weaponSwing.TrySwing(
        meleeWeapon,
        playerRoot.gameObject,
        playerRoot,
        currentMeleeDirection,
        FinishMeleeAttack,
        rangeBonus,
        RollWrenchDamage(normalDamageMultiplier),
        ResolveElectricWrenchDamage,
        target =>
        {
            ApplyElectricWrenchHit(target);
            if (swingConnected) return;
            swingConnected = true;
            PlayMeleeHitSound(meleeWeapon, false);
            PlayWrenchSkillHitSounds();
        },
        IsElectricWrenchActive
            ? electricSlashAnimatorController
            : null,
        IsDualWrenchActive,
        HandleMeleeProjectile))
{
    return;
}

            isMeleeAttacking = true;
            isFullSpinAttack = false;

            // Play the body's swing clip so the arm/hand animates, like Shoot does for the gun.
            if (playerAnimation != null)
                playerAnimation.PlayMelee(ActiveWrenchAttackSpeedMultiplier);
        }

        PlayAttackSound();
        PlayWrenchSkillSwingSounds(normalSwing: !isFullSpinAttack);
    }

    private UnityEngine.Audio.AudioMixerGroup SkillSfxOutput =>
        skillSfxOutput != null
            ? skillSfxOutput
            : (gunAudioSource != null ? gunAudioSource.outputAudioMixerGroup : null);

    // Extra layer on every wrench swing: Wrench Range (woosh). Skill sounds that belong to a hit
    // (Dual Wrench, Electric Wrench) play from PlayWrenchSkillHitSounds instead, so a swing that
    // hits nothing only makes the normal air swing sound.
    private void PlayWrenchSkillSwingSounds(bool normalSwing)
    {
        if (!(currentWeapon is MeleeWeaponData))
            return;

        if (normalSwing && skillManager != null && skillManager.MeleeRangeBonus > 0f)
            SfxPlayer.Play(wrenchRangeWooshSound, transform.position, SkillSfxOutput, skillSfxPitchVariation);
    }

    // Skill layers played once when a swing connects with at least one enemy.
    private void PlayWrenchSkillHitSounds()
    {
        if (IsDualWrenchActive)
            SfxPlayer.Play(dualWieldSwingSound, transform.position, SkillSfxOutput, skillSfxPitchVariation);

        if (IsElectricWrenchActive)
            SfxPlayer.Play(electricHitSound, transform.position, SkillSfxOutput, skillSfxPitchVariation);
    }

    // Called by MeleeAnimationRelay at the impact frame.
    public void ApplyMeleeDamage()
    {
        // Normal swings: WeaponSwing already dealt the damage at its impact time.
        if (!isMeleeAttacking ||
            !isFullSpinAttack ||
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
            int fullSpinDamage = RollWrenchDamage(skillManager.FullSpinDamageMultiplier);

            Debug.Log(
                $"[Full Spin] 360 attack! Damage: {fullSpinDamage}, " +
                $"Radius: {FullSpinRadius(meleeWeapon)}"
            );

            int spinHits = meleeWeapon.AttackInCircle(
                playerRoot.gameObject,
                playerRoot,
                FullSpinRadius(meleeWeapon),
                fullSpinDamage,
                ResolveElectricWrenchDamage,
                ApplyElectricWrenchHit
            );

            if (fullSpinRange != null)
                fullSpinRange.Pulse();

            if (spinHits > 0)
                PlayMeleeHitSound(meleeWeapon, true);

            return;
        }

        // Normal first and second Wrench swings.
        // int hits = meleeWeapon.AttackWithRange(
        //     playerRoot.gameObject,
        //     playerRoot,
        //     currentMeleeDirection,
        //     meleeWeapon.normalAttackRange + skillManager.MeleeRangeBonus,
        //     RollWrenchDamage(),
        //     ResolveElectricWrenchDamage,
        //     ApplyElectricWrenchHit
        // );

        // if (hits > 0)
        //     PlayMeleeHitSound(meleeWeapon, false);
    }


    // Called by MeleeAnimationRelay at the end of the swing.
    // Called by MeleeAnimationRelay when a body melee clip ends. Only the Full Spin is
    // finished by its clip; normal swings are finished by WeaponSwing's callback.
    public void OnMeleeAnimationFinished()
    {
        if (isMeleeAttacking && isFullSpinAttack)
            FinishMeleeAttack();
    }

    public void FinishMeleeAttack()
    {
        SetFullSpinBodyLook(false);
        if (fullSpinRange != null)
            fullSpinRange.Hide();
        isMeleeAttacking = false;
        isFullSpinAttack = false;
        playerAnimation?.ResetAttackPlaybackSpeed();
        SfxPlayer.StopLoop(ref fullSpinLoop);

        if (weaponSprite != null)
            weaponSprite.enabled = true;
        RefreshWrenchPresentation();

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

        // Tell the player the next swing is the Full Spin.
        if (currentComboSwing == 2 &&
            weaponGlint != null &&
            currentWeapon is MeleeWeaponData &&
            skillManager != null &&
            skillManager.FullSpinDamageMultiplier > 0f)
        {
            // One twinkle to signal the Full Spin is ready.
            weaponGlint.Play();
        }

        Debug.Log(
            "[Wrench Combo] Swing " +
            currentComboSwing +
            " finished. Next swing available for " +
            comboInputWindow +
            " seconds."
        );
    }


    // Swap the body to the bright (unlit) material for the Full Spin, and back.
    private void SetFullSpinBodyLook(bool spinning)
    {
        if (bodyRenderer == null || fullSpinBodyMaterial == null || bodyDefaultMaterial == null)
            return;

        bodyRenderer.sharedMaterial = spinning ? fullSpinBodyMaterial : bodyDefaultMaterial;
    }

    private void OnDisable()
    {
        SetFullSpinBodyLook(false);
        playerAnimation?.ResetAttackPlaybackSpeed();
        SfxPlayer.StopLoop(ref electricWrenchLoop);

        // Boss intros only disable this component to block attacks; the primary wrench
        // stays visible then, so the offhand must too. Hide the offhand only when the
        // whole Weapon object goes away (death, exit portal), like the primary does.
        if (gameObject.activeInHierarchy)
            return;

        if (secondaryWrenchRenderer != null)
            secondaryWrenchRenderer.enabled = false;
        if (secondaryElectricWrenchOverlay != null)
            secondaryElectricWrenchOverlay.enabled = false;
        if (secondaryElectricWrenchOverlayAnimator != null)
            secondaryElectricWrenchOverlayAnimator.enabled = false;
    }

    private bool IsElectricWrenchActive =>
        skillManager != null &&
        skillManager.ElectricWrenchLevel > 0 &&
        currentWeapon == wrenchWeapon;

    private bool HasDualWrenchUpgrade =>
        skillManager != null &&
        skillManager.IsDualWrenchUnlocked &&
        currentWeapon == wrenchWeapon;

    private bool IsDualWrenchActive =>
        HasDualWrenchUpgrade &&
        !isWrenchAway;

    private bool CanUseHeldWrench =>
        !isWrenchAway ||
        hasRemainingWrenchWhileThrown;

    private int ResolveElectricWrenchDamage(int baseDamage, IDamageable target)
    {
        if (!IsElectricWrenchActive)
            return baseDamage;

        if (!(target is IRobotTarget robotTarget) ||
            !robotTarget.IsRobot ||
            skillManager.ElectricWrenchRobotDamageBonus <= 0f)
            return baseDamage;

        float generalMultiplier = 1f + skillManager.ElectricWrenchDamageBonus;
        float extraDamage =
            baseDamage *
            (skillManager.ElectricWrenchRobotDamageBonus / generalMultiplier) +
            electricRobotDamageRemainder;
        int wholeExtraDamage = Mathf.FloorToInt(extraDamage + 0.0001f);
        electricRobotDamageRemainder = Mathf.Max(0f, extraDamage - wholeExtraDamage);
        return baseDamage + wholeExtraDamage;
    }

    private void ApplyElectricWrenchHit(IDamageable target)
    {
        if (!IsElectricWrenchActive ||
            skillManager.ElectricWrenchStunDuration <= 0f)
            return;

        // Play the stun sound only when the enemy wasn't already stunned (that's when the birds appear).
        MobBase stunnedMob = target as MobBase;
        bool wasStunned = stunnedMob != null && stunnedMob.IsStunned;

        // Same stunned look as Wall Pin (grey tint + birds) when the shared settings are assigned.
        if (target is MobBase mob && electricStunLook != null)
            electricStunLook.Apply(mob, skillManager.ElectricWrenchStunDuration);
        else if (target is IStunnable stunnable)
            stunnable.Stun(skillManager.ElectricWrenchStunDuration);

        bool nowStunned = stunnedMob == null || stunnedMob.IsStunned;
        if (!wasStunned && nowStunned)
        {
            Vector3 at = target is Component c ? c.transform.position : transform.position;
            SfxPlayer.Play(electricStunSound, at, SkillSfxOutput, skillSfxPitchVariation);
        }
    }

    private void RefreshWrenchPresentation()
    {
        RefreshDualWrenchPresentation();
        RefreshElectricWrenchPresentation();
    }

    private void EnsureSecondaryWrenchPresentation()
    {
        Transform playerRoot = transform.root;
        Transform secondaryWrench = playerRoot.Find("Offhand Wrench");

        if (secondaryWrench == null)
        {
            GameObject offhandObject = new GameObject("Offhand Wrench");
            offhandObject.layer = weaponSprite != null
                ? weaponSprite.gameObject.layer
                : gameObject.layer;
            secondaryWrench = offhandObject.transform;
            secondaryWrench.SetParent(playerRoot, false);
            secondaryWrench.localPosition = new Vector3(
                -Mathf.Abs(transform.localPosition.x),
                transform.localPosition.y,
                transform.localPosition.z);
        }

        if (secondaryWrenchRenderer == null)
        {
            secondaryWrenchRenderer = secondaryWrench.GetComponent<SpriteRenderer>();
            if (secondaryWrenchRenderer == null)
                secondaryWrenchRenderer = secondaryWrench.gameObject.AddComponent<SpriteRenderer>();
        }

        if (weaponSprite != null)
        {
            secondaryWrenchRenderer.sharedMaterial = weaponSprite.sharedMaterial;
            secondaryWrenchRenderer.sortingLayerID = weaponSprite.sortingLayerID;
            secondaryWrenchRenderer.sortingOrder = weaponSprite.sortingOrder + 1;
        }
        secondaryWrenchRenderer.enabled = false;

        Transform electricOverlay = secondaryWrench.Find("Electric Wrench Overlay");
        if (electricOverlay == null && electricWrenchOverlay != null)
        {
            GameObject overlayObject = Instantiate(
                electricWrenchOverlay.gameObject,
                secondaryWrench,
                false);
            overlayObject.name = "Electric Wrench Overlay";
            electricOverlay = overlayObject.transform;
        }

        if (electricOverlay != null)
        {
            secondaryElectricWrenchOverlay = electricOverlay.GetComponent<SpriteRenderer>();
            secondaryElectricWrenchOverlayAnimator = electricOverlay.GetComponent<Animator>();

            if (secondaryElectricWrenchOverlay != null)
            {
                secondaryElectricWrenchOverlay.sortingLayerID =
                    secondaryWrenchRenderer.sortingLayerID;
                secondaryElectricWrenchOverlay.sortingOrder =
                    secondaryWrenchRenderer.sortingOrder + 1;
                secondaryElectricWrenchOverlay.enabled = false;
            }
            if (secondaryElectricWrenchOverlayAnimator != null)
                secondaryElectricWrenchOverlayAnimator.enabled = false;
        }

        weaponAim?.ConfigureSecondaryWeapon(
            secondaryWrench,
            secondaryWrenchRenderer);
        weaponSwing?.ConfigureSecondaryWeapon(
            secondaryWrench,
            secondaryWrenchRenderer);
    }

    private void RefreshDualWrenchPresentation()
    {
        bool show = IsDualWrenchActive &&
            !isWrenchAway &&
            !isFullSpinAttack &&
            weaponSprite != null &&
            weaponSprite.enabled;

        if (secondaryWrenchRenderer != null)
        {
            secondaryWrenchRenderer.enabled = show;
            if (show)
            {
                secondaryWrenchRenderer.sprite = weaponSprite.sprite;
                secondaryWrenchRenderer.sharedMaterial = weaponSprite.sharedMaterial;
                secondaryWrenchRenderer.color = weaponSprite.color;
            }
        }

        bool showElectric = show && IsElectricWrenchActive;
        if (secondaryElectricWrenchOverlay != null)
        {
            secondaryElectricWrenchOverlay.sortingLayerID =
                secondaryWrenchRenderer.sortingLayerID;
            secondaryElectricWrenchOverlay.sortingOrder =
                secondaryWrenchRenderer.sortingOrder + 1;
            secondaryElectricWrenchOverlay.enabled = showElectric;
        }
        if (secondaryElectricWrenchOverlayAnimator != null)
            secondaryElectricWrenchOverlayAnimator.enabled = showElectric;
    }

    private void RefreshElectricWrenchPresentation()
    {
        bool show = IsElectricWrenchActive &&
            CanUseHeldWrench &&
            !isFullSpinAttack &&
            weaponSprite != null &&
            weaponSprite.enabled;

        if (electricWrenchOverlay != null)
            electricWrenchOverlay.enabled = show;

        if (electricWrenchOverlayAnimator != null)
            electricWrenchOverlayAnimator.enabled = show;

        if (show)
        {
            if (electricWrenchLoop == null)
            {
                electricWrenchLoop = SfxPlayer.StartLoop(
                    electricWrenchLoopSound,
                    transform,
                    gunAudioSource != null
                        ? gunAudioSource.outputAudioMixerGroup
                        : null);
            }
        }
        else
        {
            SfxPlayer.StopLoop(ref electricWrenchLoop);
        }
    }

    // Layered on top of the swing whoosh, only when the swing connects.
    private void PlayMeleeHitSound(MeleeWeaponData melee, bool fullSpin)
    {
        AudioClip clip = fullSpin && melee.fullSpinHitSound != null
            ? melee.fullSpinHitSound
            : melee.hitSound;

        PlayWeaponSfx(clip, gunAudioSource, hitPitchVariation);
    }

    /// <summary>Called by PlayerHealth when a projectile is deflected.</summary>
    public void PlayDeflectSound()
    {
        AudioSource source = deflectAudioSource != null ? deflectAudioSource : gunAudioSource;
        PlayWeaponSfx(deflectSound, source, hitPitchVariation);
    }

    private void PlayAttackSound()
    {
        if (currentWeapon != null)
            PlayWeaponSfx(currentWeapon.attackSound, gunAudioSource, attackPitchVariation);
    }

    /// <summary>
    /// One-shot through the same mixer group as 'source', with a random pitch per play. Each sound gets its own
    /// short-lived AudioSource, so overlapping shots each keep their own pitch (PlayOneShot on one shared source
    /// can't vary pitch per shot, and pitching the mixer group would bend every sound in it at once).
    /// </summary>
    private void PlayWeaponSfx(AudioClip clip, AudioSource source, float pitchVariation)
    {
        if (clip == null || source == null) return;
        SfxPlayer.Play(clip, transform.position, source.outputAudioMixerGroup, pitchVariation);
    }
}
