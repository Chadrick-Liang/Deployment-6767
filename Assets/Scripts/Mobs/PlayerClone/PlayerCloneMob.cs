using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// An enemy that looks and fights like the player (final boss, phase 1: spawned from the pods).
///   Nail Gun: keeps its distance, strafes, stops to aim, then fires at the player.
///   Wrench:   walks up to the player and swings the wrench in the same arc as the player's swing.
/// Which one it is comes from the Weapon Data asset (the player's NailGun or Wrench asset).
///
/// Prefab layout (copied from the player's VISUAL pieces only, with the same local positions as Player.prefab):
///   PlayerClone (this + Rigidbody2D + BoxCollider2D, layer Enemy, NOT tagged Player)
///   ├── Body          SpriteRenderer + Animator (Player.controller) + PlayerCloneAnimationRelay
///   └── Weapon        the aim pivot (on the gun hand, as seen facing right)
///       └── Weapon Sprite
///           └── FirePoint (+ MuzzleFlash, optional)
/// Leave out PlayerMovement, PlayerHealth, WeaponAttackController, WeaponAim, WeaponSwing, skills and lights.
///
/// When spawning clones, parent them under the arena: bullets ignore everything under the shooter's root
/// object, so clones under the same root never shoot each other.
/// </summary>
public class PlayerCloneMob : MobBase
{
    public enum CloneWeapon { NailGun, Wrench }

    [Header("Clone Visuals")]
    [Tooltip("The Body child's Animator (found automatically if empty).")]
    [SerializeField] private Animator bodyAnimator;
    [Tooltip("The Body child's SpriteRenderer (found automatically if empty).")]
    [SerializeField] private SpriteRenderer bodyRenderer;
    [Tooltip("Start straight in Idle instead of the player's TeleportIn animation (clones come out of pods).")]
    [SerializeField] private bool skipTeleportIn = true;
    [Tooltip("The object rotated toward the player (the player's 'Weapon' object).")]
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private SpriteRenderer weaponRenderer;
    [Tooltip("Optional. Found under the Fire Point if empty.")]
    [SerializeField] private MuzzleFlash muzzleFlash;
    [Tooltip("Tint so the clone reads as an enemy. White = no tint.")]
    [SerializeField] private Color cloneTint = new Color(1f, 0.55f, 0.6f, 1f);
    [Tooltip("The clone only turns around once the player is at least this far to the other side (world units). " +
             "Stops it flipping back and forth when the player is straight above or below it.")]
    [SerializeField, Min(0f)] private float turnDeadZone = 0.3f;

    [Header("Weapon")]
    [Tooltip("The player's NailGun or Wrench asset. Decides how the clone fights, and supplies the sprite, " +
             "attack/hit sounds and (for the wrench) the swing range and slash effect.")]
    [SerializeField] private WeaponData weaponData;
    [Tooltip("Only used when Weapon Data is empty.")]
    [SerializeField] private CloneWeapon fallbackWeapon = CloneWeapon.NailGun;
    [SerializeField] private float attackCooldown = 1.4f;
    [Tooltip("Clones push away from each other within this distance (enemies don't collide with each other).")]
    [SerializeField] private float separationRadius = 0.8f;

    [Header("Nail Gun")]
    [Tooltip("An ENEMY bullet (e.g. RangedProjectile or a variant with the nail sprite), not the player's nail.")]
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField] private Transform firePoint;
    [Tooltip("Walks closer while the player is further than this.")]
    [SerializeField] private float shootRange = 6f;
    [Tooltip("Backs off while the player is closer than this.")]
    [SerializeField] private float preferredDistance = 3.5f;
    [SerializeField] private float bulletSpeed = 9f;
    [Tooltip("Time the clone stands still aiming before it fires (the player's dodge window).")]
    [SerializeField] private float aimWindup = 0.35f;
    [SerializeField] private int bulletsPerShot = 1;
    [SerializeField, Range(0f, 90f)] private float spreadAngle = 0f;
    [Tooltip("Sideways speed (fraction of Move Speed) while waiting for the next shot. 0 = stand still.")]
    [SerializeField, Range(0f, 1f)] private float strafeSpeed = 0.5f;

    [Header("Wrench")]
    [Tooltip("Walks toward the player until this close, then swings.")]
    [SerializeField] private float approachDistance = 0.9f;
    [Tooltip("Swing reach and hit radius when Weapon Data isn't a melee weapon (otherwise taken from it).")]
    [SerializeField] private float fallbackMeleeRange = 1f;
    [SerializeField] private float fallbackHitRadius = 0.5f;
    [Tooltip("Whole swing: raise, strike, recover (the player's is 1 / attack rate = 0.5s).")]
    [SerializeField, Min(0.1f)] private float swingDuration = 0.5f;
    [Tooltip("Extra pause with the wrench raised before it strikes (the player's dodge window).")]
    [SerializeField, Min(0f)] private float windupHold = 0.2f;
    [Tooltip("Layers the swing can hit. Set to Player.")]
    [SerializeField] private LayerMask playerLayers;

    [Header("Wrench Dash")]
    [Tooltip("Dash at the player from mid range, then swing out of the dash.")]
    [SerializeField] private bool dashEnabled = true;
    [Tooltip("Only dashes when the player is at least this far away (closer = a normal swing).")]
    [SerializeField, Min(0f)] private float dashMinDistance = 1.8f;
    [Tooltip("Only dashes when the player is at most this far away (further = walks closer first).")]
    [SerializeField, Min(0f)] private float dashMaxDistance = 4.5f;
    [Tooltip("The player's dash is 15.")]
    [SerializeField, Min(0f)] private float dashSpeed = 14f;
    [Tooltip("Longest a dash lasts. It stops early once it reaches Approach Distance.")]
    [SerializeField, Min(0.05f)] private float dashDuration = 0.3f;
    [SerializeField, Min(0f)] private float dashCooldown = 3f;
    [Tooltip("The clone flashes and stands still this long before dashing (the player's warning).")]
    [SerializeField, Min(0f)] private float dashWindup = 0.35f;
    [SerializeField] private Color dashTelegraphTint = new Color(1f, 0.95f, 0.5f, 1f);
    [Tooltip("Star glint on the wrench tip before the dash (like the player's Full Spin glint). Found on the weapon sprite if empty.")]
    [SerializeField] private WeaponGlint dashGlint;
    [Tooltip("Also tint the whole clone with Dash Telegraph Tint during the warning (the old look). Off when a glint is used.")]
    [SerializeField] private bool tintDashTelegraph = false;
    [Tooltip("Wrench held raised this long after the dash before it strikes (shorter than a normal swing's hold).")]
    [SerializeField, Min(0f)] private float dashSwingHold = 0.05f;
    [SerializeField] private bool invulnerableWhileDashing = false;
    [SerializeField] private AudioClip dashSound;
    [Tooltip("Seconds between afterimages during the dash. 0 = no afterimages.")]
    [SerializeField, Min(0f)] private float afterimageInterval = 0.04f;
    [SerializeField, Min(0.05f)] private float afterimageLife = 0.2f;
    [SerializeField] private Color afterimageColor = new Color(1f, 0.15f, 0.18f, 0.55f);

    [Header("Slash Colour")]
    [Tooltip("Material for the wrench slash, e.g. Assets/Materials/CloneSlashRed.mat (Custom/Sprite Color Remap) to draw the " +
             "player's blue slash in red. Slash Tint multiplies it. Empty = the player's slash look.")]
    [SerializeField] private Material slashGlowMaterial;
    [SerializeField] private Color slashTint = new Color(1f, 0.12f, 0.15f, 0.9f);
    [Tooltip("A copy of the slash drawn on top in this colour so its bright core still shows. Alpha 0 = none.")]
    [SerializeField] private Color slashCoreTint = new Color(1f, 0.7f, 0.65f, 0.55f);

    [Header("Swing Arc (same defaults as the player's WeaponSwing)")]
    [SerializeField, Range(0f, 1f)] private float impactTime = 0.5f;
    [SerializeField, Range(0.05f, 0.8f)] private float windupEnd = 0.32f;
    [SerializeField, Range(0.1f, 0.95f)] private float strikeEnd = 0.6f;
    [SerializeField] private float windupAngle = 75f;
    [SerializeField] private float strikeAngle = -45f;
    [SerializeField] private Vector2 windupHandOffset = new Vector2(-0.08f, 0.18f);
    [SerializeField] private Vector2 strikeHandOffset = new Vector2(0.12f, -0.1f);

    [Header("Death")]
    [SerializeField] private float deathDestroyDelay = 0.8f;
    [Tooltip("Optional glitch look (moving / hit / violent death). Found on this object if empty.")]
    [SerializeField] private CloneGlitchFx glitchFx;

    private static readonly int SpeedParam = Animator.StringToHash("Speed");
    private static readonly int ShootParam = Animator.StringToHash("Shoot");
    private static readonly int MeleeParam = Animator.StringToHash("Melee");
    private static readonly int HitParam = Animator.StringToHash("Hit");
    private static readonly int DieParam = Animator.StringToHash("Die");
    private static readonly int SlashTrigger = Animator.StringToHash("Slash");
    private static readonly int SlashHiddenState = Animator.StringToHash("Hidden");
    private static readonly int IdleState = Animator.StringToHash("Idle");

    private static readonly List<PlayerCloneMob> activeClones = new List<PlayerCloneMob>();

    // Statics survive play sessions when domain reload is off.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => activeClones.Clear();
    private SpriteRenderer slashCore;

    private readonly HashSet<int> animParams = new HashSet<int>();
    private CloneWeapon mode;
    private MeleeWeaponData meleeData;

    private bool attacking;
    private float nextAttackTime;
    private Vector2 aimDir = Vector2.right;
    private bool facingLeft;
    private float strafeSign = 1f;
    private float nextDashTime;
    private float nextStrafeFlip;

    // Rest pose, mirrored for facing left (same idea as WeaponAim).
    private Vector2 gunHandOffset;
    private float weaponSpriteOffsetY;
    private float firePointOffsetY;

    private Animator slashAnimator;
    private SpriteRenderer slashRenderer;

    private CloneWeapon Mode => mode;
    private float MeleeRange => meleeData != null ? meleeData.normalAttackRange : fallbackMeleeRange;
    private float HitRadius => meleeData != null ? meleeData.hitRadius : fallbackHitRadius;

    // ---------------------------------------------------------------- setup

    protected override void Awake()
    {
        if (bodyAnimator == null) bodyAnimator = GetComponentInChildren<Animator>();
        if (bodyRenderer == null && bodyAnimator != null) bodyRenderer = bodyAnimator.GetComponent<SpriteRenderer>();
        if (muzzleFlash == null && firePoint != null) muzzleFlash = firePoint.GetComponentInChildren<MuzzleFlash>(true);
        if (playerLayers.value == 0) playerLayers = LayerMask.GetMask("Player");
        if (glitchFx == null) glitchFx = GetComponent<CloneGlitchFx>();
        if (dashGlint == null && weaponRenderer != null) dashGlint = weaponRenderer.GetComponent<WeaponGlint>();

        meleeData = weaponData as MeleeWeaponData;
        mode = weaponData is MeleeWeaponData ? CloneWeapon.Wrench
             : weaponData is RangedWeaponData ? CloneWeapon.NailGun
             : fallbackWeapon;

        if (weaponData != null && weaponRenderer != null && weaponData.weaponSprite != null)
            weaponRenderer.sprite = weaponData.weaponSprite;

        // Same as the player (WeaponAttackController): melee weapons sit right on the pivot;
        // only guns keep the sprite's offset (which lines the nozzle up with the aim).
        if (mode == CloneWeapon.Wrench && weaponRenderer != null)
            weaponRenderer.transform.localPosition = Vector3.zero;

        base.Awake();   // collects the sprites for tint/flash (the slash below is created after, so it isn't tinted)

        if (bodyAnimator != null && bodyAnimator.runtimeAnimatorController != null)
        {
            foreach (AnimatorControllerParameter p in bodyAnimator.parameters)
                animParams.Add(p.nameHash);

            // The clone shares Player.controller, whose first state is the player's TeleportIn.
            // Clones come out of pods, so skip it and start in Idle.
            if (skipTeleportIn && bodyAnimator.HasState(0, IdleState))
                bodyAnimator.Play(IdleState, 0, 0f);
        }

        if (weaponPivot != null)
            gunHandOffset = new Vector2(Mathf.Abs(weaponPivot.localPosition.x), weaponPivot.localPosition.y);
        if (weaponRenderer != null)
        {
            weaponSpriteOffsetY = weaponRenderer.transform.localPosition.y;
            if (bodyRenderer != null)
            {
                weaponRenderer.sortingLayerID = bodyRenderer.sortingLayerID;
                weaponRenderer.sortingOrder = bodyRenderer.sortingOrder + 1;
            }
        }
        if (firePoint != null) firePointOffsetY = firePoint.localPosition.y;

        if (mode == CloneWeapon.Wrench) CreateSlashVisual();
    }

    protected override void Start()
    {
        base.Start();
        if (cloneTint != Color.white) SetTint(cloneTint);
        // Stagger so a wave of clones doesn't attack in perfect sync.
        nextAttackTime = Time.time + Random.Range(0.4f, attackCooldown);
        strafeSign = Random.value < 0.5f ? -1f : 1f;
    }

    private void OnEnable() => activeClones.Add(this);
    private void OnDisable() => activeClones.Remove(this);

    // ---------------------------------------------------------------- AI (FixedUpdate)

    protected override void HandleAI()
    {
        if (attacking) return;

        Vector2 toPlayer = PlayerCenter() - BodyCenter();
        float distance = toPlayer.magnitude;
        Vector2 dirToPlayer = distance > 0.0001f ? toPlayer / distance : aimDir;
        bool canAttack = Time.time >= nextAttackTime;
        Vector2 move = Vector2.zero;

        if (Mode == CloneWeapon.NailGun)
        {
            if (distance > shootRange) move = dirToPlayer;
            else if (distance < preferredDistance) move = -dirToPlayer;
            else if (canAttack) { StartCoroutine(ShootRoutine()); return; }
            else move = Strafe(dirToPlayer);
        }
        else
        {
            bool dashReady = dashEnabled && canAttack && Time.time >= nextDashTime;
            if (dashReady && distance >= dashMinDistance && distance <= dashMaxDistance)
            { StartCoroutine(DashSwingRoutine()); return; }

            if (distance > approachDistance) move = dirToPlayer;
            else if (canAttack) { StartCoroutine(SwingRoutine()); return; }
        }

        move += Separation();
        if (move.sqrMagnitude > 1f) move.Normalize();

        bool moving = move.sqrMagnitude > 0.01f;
        rb.MovePosition(rb.position + move * moveSpeed * Time.fixedDeltaTime);
        SetSpeed(moving ? moveSpeed : 0f);
        SetMoveLoop(moving);
    }

    // Aim every frame (not just at physics rate) so the gun tracks the player smoothly.
    private void LateUpdate()
    {
        if (slashCore != null)
        {
            slashCore.sprite = slashRenderer.sprite;
            slashCore.flipX = slashRenderer.flipX;
            slashCore.flipY = slashRenderer.flipY;
        }
        if (isDead || attacking || !ToggleAI || player == null || IsStunned) return;
        Aim(PlayerCenter() - PivotPosition());
    }

    private Vector2 Strafe(Vector2 dirToPlayer)
    {
        if (strafeSpeed <= 0f) return Vector2.zero;
        if (Time.time >= nextStrafeFlip)
        {
            strafeSign = -strafeSign;
            nextStrafeFlip = Time.time + Random.Range(1.2f, 2.5f);
        }
        return new Vector2(-dirToPlayer.y, dirToPlayer.x) * strafeSign * strafeSpeed;
    }

    private Vector2 Separation()
    {
        Vector2 push = Vector2.zero;
        foreach (PlayerCloneMob other in activeClones)
        {
            if (other == this || other.isDead) continue;
            Vector2 away = rb.position - other.rb.position;
            float d = away.magnitude;
            if (d < separationRadius && d > 0.0001f)
                push += away / d * (1f - d / separationRadius);
        }
        return push;
    }

    // ---------------------------------------------------------------- nail gun

    private IEnumerator ShootRoutine()
    {
        BeginAttack();
        Aim(PlayerCenter() - PivotPosition());

        // Stand still aiming (tracking the player) for the windup.
        float t = 0f;
        while (t < aimWindup)
        {
            if (IsStunned) { attacking = false; yield break; }
            Aim(PlayerCenter() - PivotPosition());
            t += Time.deltaTime;
            yield return null;
        }

        Trigger(ShootParam);
        if (weaponData != null) PlaySfx(weaponData.attackSound);
        if (muzzleFlash != null) muzzleFlash.Flash();
        FireNails();

        yield return new WaitForSeconds(0.15f);
        attacking = false;
    }

    private void FireNails()
    {
        if (bulletPrefab == null)
        {
            Debug.LogWarning($"{name}: no Bullet Prefab assigned.", this);
            return;
        }

        Vector2 origin = firePoint != null ? (Vector2)firePoint.position : BodyCenter();
        Vector2 dir = PlayerCenter() - origin;
        if (dir.sqrMagnitude < 0.0001f) dir = aimDir;
        dir.Normalize();

        int count = Mathf.Max(1, bulletsPerShot);
        for (int i = 0; i < count; i++)
        {
            float offset = count == 1 ? 0f : Mathf.Lerp(-spreadAngle / 2f, spreadAngle / 2f, (float)i / (count - 1));
            Vector2 d = Quaternion.Euler(0f, 0f, offset) * dir;
            float angle = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;

            Bullet bullet = Instantiate(bulletPrefab, origin, Quaternion.Euler(0f, 0f, angle));
            bullet.Launch(d, bulletSpeed, damage, gameObject);
        }
    }

    // ---------------------------------------------------------------- wrench

    /// <summary>Close range: a normal swing.</summary>
    private IEnumerator SwingRoutine()
    {
        BeginAttack();
        yield return Swing(windupHold);
        attacking = false;
    }

    /// <summary>Mid range: flash (telegraph), dash at the player, then swing straight out of the dash.</summary>
    private IEnumerator DashSwingRoutine()
    {
        BeginAttack();
        nextDashTime = Time.time + dashCooldown;

        // 1. Telegraph: glint on the wrench (or the old tint) and keep tracking the player.
        bool useTint = tintDashTelegraph || dashGlint == null;
        if (useTint) SetTint(dashTelegraphTint);
        if (dashGlint != null) dashGlint.Play();
        float t = 0f;
        while (t < dashWindup)
        {
            if (IsStunned) { RestoreTint(); attacking = false; yield break; }
            Aim(PlayerCenter() - PivotPosition());
            t += Time.deltaTime;
            yield return null;
        }
        RestoreTint();

        // 2. Dash in a straight line toward where the player was when it launched (so it can be dodged).
        Vector2 dir = PlayerCenter() - BodyCenter();
        dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : aimDir;
        AudioSource dashSrc = PlaySfxFor(dashSound, dashDuration);
        if (invulnerableWhileDashing) Invulnerable = true;

        float elapsed = 0f, nextGhost = 0f;
        while (elapsed < dashDuration && !IsStunned)
        {
            if (Vector2.Distance(BodyCenter(), PlayerCenter()) <= approachDistance) break;   // close enough: swing now
            rb.linearVelocity = dir * dashSpeed;   // velocity, so walls still stop it
            if (elapsed >= nextGhost) { SpawnAfterimage(); nextGhost += afterimageInterval; }
            yield return new WaitForFixedUpdate();
            elapsed += Time.fixedDeltaTime;
        }
        rb.linearVelocity = Vector2.zero;
        SfxPlayer.Cut(dashSrc, 0.08f);   // the dash can end early (close enough / stunned)
        if (invulnerableWhileDashing) Invulnerable = false;
        if (IsStunned) { attacking = false; yield break; }

        // 3. Swing out of the dash (short hold: the dash itself was the warning).
        yield return Swing(dashSwingHold);
        attacking = false;
    }

    private void RestoreTint()
    {
        if (cloneTint != Color.white) SetTint(cloneTint);
        else ClearTint();
    }

    /// <summary>A fading copy of the body sprite left behind during the dash.</summary>
    private void SpawnAfterimage()
    {
        if (bodyRenderer == null || bodyRenderer.sprite == null || afterimageInterval <= 0f) return;

        var go = new GameObject("Dash Afterimage");
        go.transform.SetPositionAndRotation(bodyRenderer.transform.position, bodyRenderer.transform.rotation);
        go.transform.localScale = bodyRenderer.transform.lossyScale;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = bodyRenderer.sprite;
        sr.flipX = bodyRenderer.flipX;
        sr.sharedMaterial = bodyRenderer.sharedMaterial;
        sr.sortingLayerID = bodyRenderer.sortingLayerID;
        sr.sortingOrder = bodyRenderer.sortingOrder - 1;
        sr.color = afterimageColor;

        StartCoroutine(FadeAfterimage(sr));
        Destroy(go, afterimageLife + 0.05f);   // cleans up even if the clone dies mid-fade
    }

    private IEnumerator FadeAfterimage(SpriteRenderer sr)
    {
        float t = 0f;
        while (t < afterimageLife && sr != null)
        {
            Color c = afterimageColor;
            c.a *= 1f - t / afterimageLife;
            sr.color = c;
            t += Time.deltaTime;
            yield return null;
        }
    }

    /// <summary>The player's swing (WeaponSwing): raise, hold, strike through the aim direction, recover.</summary>
    private IEnumerator Swing(float hold)
    {
        Vector2 dir = PlayerCenter() - PivotPosition();
        Aim(dir);
        dir = aimDir;   // locked for the whole swing, like the player's
        float aimAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

        Vector3 rest = weaponPivot != null ? weaponPivot.localPosition : Vector3.zero;
        Vector3 raised = rest + Rotate(windupHandOffset, aimAngle);
        Vector3 follow = rest + Rotate(strikeHandOffset, aimAngle);
        float raisedAngle = aimAngle + windupAngle;
        float followAngle = aimAngle + strikeAngle;

        if (weaponData != null) PlaySfx(weaponData.attackSound);

        // 1. Raise the wrench, then hold it there for a moment (telegraph).
        yield return Animate(swingDuration * windupEnd, k =>
            Pose(Vector3.LerpUnclamped(rest, raised, Mathf.SmoothStep(0f, 1f, k)),
                 Mathf.LerpUnclamped(aimAngle, raisedAngle, Mathf.SmoothStep(0f, 1f, k))));
        if (hold > 0f) yield return new WaitForSeconds(hold);
        if (IsStunned) { RestPose(rest, aimAngle); yield break; }

        // 2. Strike: body swing clip + slash effect + damage at the impact point.
        Trigger(MeleeParam);
        StartSlash(aimAngle);
        bool damaged = false;
        float strikeTime = swingDuration * (strikeEnd - windupEnd);
        float impactAt = Mathf.InverseLerp(windupEnd, strikeEnd, Mathf.Clamp(impactTime, windupEnd, strikeEnd));
        yield return Animate(strikeTime, k =>
        {
            float e = 1f - Mathf.Pow(1f - k, 3f);
            Pose(Vector3.LerpUnclamped(raised, follow, e), Mathf.LerpUnclamped(raisedAngle, followAngle, e));
            if (!damaged && k >= impactAt) { damaged = true; DealSwingDamage(dir); }
        });
        if (!damaged) DealSwingDamage(dir);

        // 3. Recover back to the rest pose.
        yield return Animate(swingDuration * (1f - strikeEnd), k =>
            Pose(Vector3.LerpUnclamped(follow, rest, Mathf.SmoothStep(0f, 1f, k)),
                 Mathf.LerpUnclamped(followAngle, aimAngle, Mathf.SmoothStep(0f, 1f, k))));

        RestPose(rest, aimAngle);
        StopSlash();
    }

    private void DealSwingDamage(Vector2 dir)
    {
        // Same hit shape as MeleeWeaponData.AttackWithRange, but only the player's layer,
        // so a clone's swing never hits other clones or the pods.
        Vector2 center = BodyCenter() + dir * MeleeRange;
        foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, HitRadius, playerLayers))
        {
            PlayerHealth target = hit.GetComponentInParent<PlayerHealth>();
            if (target == null) continue;
            target.TakeDamage(damage);
            if (meleeData != null) PlaySfx(meleeData.hitSound);
            break;
        }
    }

    private IEnumerator Animate(float duration, System.Action<float> step)
    {
        float t = 0f;
        while (t < duration)
        {
            step(t / duration);
            t += Time.deltaTime;
            yield return null;
        }
        step(1f);
    }

    private void Pose(Vector3 localPosition, float worldAngle)
    {
        if (weaponPivot == null) return;
        weaponPivot.localPosition = localPosition;
        weaponPivot.rotation = Quaternion.Euler(0f, 0f, worldAngle);
    }

    private void RestPose(Vector3 rest, float aimAngle) => Pose(rest, aimAngle);

    // ---------------------------------------------------------------- slash effect (as WeaponSwing, but owned by the clone)

    private void CreateSlashVisual()
    {
        var go = new GameObject("Melee Slash");
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);

        slashRenderer = go.AddComponent<SpriteRenderer>();
        slashAnimator = go.AddComponent<Animator>();
        if (bodyRenderer != null)
        {
            slashRenderer.sharedMaterial = bodyRenderer.sharedMaterial;
            slashRenderer.sortingLayerID = bodyRenderer.sortingLayerID;
            slashRenderer.sortingOrder = bodyRenderer.sortingOrder + 2;
        }
        if (slashGlowMaterial != null)
        {
            // Red silhouette of the slash, with a soft copy of the artwork on top for its bright core.
            slashRenderer.sharedMaterial = slashGlowMaterial;
            slashRenderer.color = slashTint;
            if (slashCoreTint.a > 0f)
            {
                var core = new GameObject("Melee Slash Core");
                core.layer = gameObject.layer;
                core.transform.SetParent(go.transform, false);
                slashCore = core.AddComponent<SpriteRenderer>();
                slashCore.sharedMaterial = Telegraph.UnlitMaterial;
                slashCore.color = slashCoreTint;
                slashCore.sortingLayerID = slashRenderer.sortingLayerID;
                slashCore.sortingOrder = slashRenderer.sortingOrder + 1;
            }
        }
        if (meleeData != null && meleeData.SlashAnimatorController != null)
            slashAnimator.runtimeAnimatorController = meleeData.SlashAnimatorController;
        StopSlash();
    }

    private void StartSlash(float aimAngle)
    {
        if (slashAnimator == null || meleeData == null || slashAnimator.runtimeAnimatorController == null) return;

        Transform s = slashAnimator.transform;
        s.position = (Vector3)BodyCenter() + Rotate(meleeData.SlashOffset, aimAngle);
        s.rotation = Quaternion.Euler(0f, 0f, aimAngle + meleeData.SlashAngleOffset);
        s.localScale = Vector3.one * meleeData.SlashScale;

        float target = swingDuration * Mathf.Max(0.001f, meleeData.SlashEndTime - meleeData.SlashStartTime);
        float clip = 0f;
        foreach (AnimationClip c in slashAnimator.runtimeAnimatorController.animationClips)
            if (c != null && c.name == "MeleeSlash") { clip = c.length; break; }

        slashAnimator.speed = clip > 0f ? clip / target : 1f;
        slashAnimator.ResetTrigger(SlashTrigger);
        slashAnimator.SetTrigger(SlashTrigger);
    }

    private void StopSlash()
    {
        if (slashAnimator == null) return;
        if (slashAnimator.runtimeAnimatorController == null)
        {
            if (slashRenderer != null) slashRenderer.sprite = null;
            return;
        }
        slashAnimator.ResetTrigger(SlashTrigger);
        slashAnimator.speed = 1f;
        slashAnimator.Play(SlashHiddenState, 0, 0f);
        slashAnimator.Update(0f);
    }

    // ---------------------------------------------------------------- aiming / presentation (as WeaponAim, without the mouse)

    private Vector2 PivotPosition() => weaponPivot != null ? (Vector2)weaponPivot.position : BodyCenter();

    /// <summary>Faces the body, moves the weapon to the gun hand and rotates it toward a direction.</summary>
    private void Aim(Vector2 direction)
    {
        if (direction.sqrMagnitude < 0.0001f) return;
        aimDir = direction.normalized;

        // Facing is decided from the body's centre, not the gun pivot: the pivot jumps to the other hand
        // when the clone turns, which would flip the answer straight back. Then only turn once the player
        // is clearly on the other side.
        if (player != null)
        {
            float dx = PlayerCenter().x - BodyCenter().x;
            if (facingLeft && dx > turnDeadZone) facingLeft = false;
            else if (!facingLeft && dx < -turnDeadZone) facingLeft = true;
        }
        bool left = facingLeft;

        if (bodyRenderer != null) bodyRenderer.flipX = left;

        if (weaponPivot != null)
        {
            weaponPivot.localPosition = new Vector3(left ? -gunHandOffset.x : gunHandOffset.x, gunHandOffset.y,
                                                    weaponPivot.localPosition.z);
            weaponPivot.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(aimDir.y, aimDir.x) * Mathf.Rad2Deg);
        }

        if (weaponRenderer == null) return;

        // Past 90 degrees the gun would be upside down: flip it, and mirror its offset and the
        // fire point so the nails still leave from the nozzle.
        weaponRenderer.flipY = left;
        if (Mathf.Abs(weaponSpriteOffsetY) > 0.0001f)
        {
            Vector3 p = weaponRenderer.transform.localPosition;
            p.y = left ? -weaponSpriteOffsetY : weaponSpriteOffsetY;
            weaponRenderer.transform.localPosition = p;
        }
        if (firePoint != null)
        {
            Vector3 fp = firePoint.localPosition;
            fp.y = left ? -firePointOffsetY : firePointOffsetY;
            firePoint.localPosition = fp;
        }
    }

    private void BeginAttack()
    {
        attacking = true;
        nextAttackTime = Time.time + attackCooldown;
        rb.linearVelocity = Vector2.zero;
        SetSpeed(0f);
        SetMoveLoop(false);
    }

    private void SetSpeed(float speed)
    {
        if (bodyAnimator != null && animParams.Contains(SpeedParam)) bodyAnimator.SetFloat(SpeedParam, speed);
    }

    private void Trigger(int param)
    {
        if (bodyAnimator != null && animParams.Contains(param)) bodyAnimator.SetTrigger(param);
    }

    private static Vector3 Rotate(Vector2 offset, float angle) => Quaternion.Euler(0f, 0f, angle) * (Vector3)offset;

    // ---------------------------------------------------------------- damage / death

    public override void TakeDamage(int amount)
    {
        bool wasAlive = !isDead;
        int before = currentHealth;
        base.TakeDamage(amount);
        if (wasAlive && !isDead && currentHealth < before)
        {
            Trigger(HitParam);
            if (glitchFx != null) glitchFx.Spike();
        }
    }

    /// <summary>
    /// Last clone standing (final boss phase 1): new tint, faster and more aggressive, angrier glitch.
    /// Multipliers: speed > 1 = faster, cooldown < 1 = attacks more often.
    /// </summary>
    public void Enrage(Color tint, float speedMultiplier, float cooldownMultiplier)
    {
        if (isDead) return;
        cloneTint = tint;
        afterimageColor = new Color(tint.r, tint.g, tint.b, afterimageColor.a);
        RestoreTint();
        moveSpeed *= speedMultiplier;
        dashSpeed *= Mathf.Sqrt(speedMultiplier);
        attackCooldown *= cooldownMultiplier;
        dashCooldown *= cooldownMultiplier;
        nextAttackTime = Mathf.Min(nextAttackTime, Time.time + 0.4f);
        if (glitchFx != null) glitchFx.SetEnraged(tint);
    }

    // The base OnDeath looks for an Animator on the root; the clone's lives on Body.
    protected override void OnDeath()
    {
        StopAllCoroutines();
        attacking = true;
        StopSlash();
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;
        if (weaponRenderer != null) weaponRenderer.enabled = false;
        Trigger(DieParam);
        float delay = deathDestroyDelay;
        if (glitchFx != null && glitchFx.isActiveAndEnabled)
        {
            glitchFx.PlayDeath();
            delay = Mathf.Max(delay, glitchFx.DeathDuration + 0.05f);
        }
        Destroy(gameObject, delay);
    }

    private void OnDrawGizmosSelected()
    {
        bool wrench = weaponData != null ? weaponData is MeleeWeaponData : fallbackWeapon == CloneWeapon.Wrench;
        if (wrench)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, approachDistance);
            return;
        }
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, shootRange);
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, preferredDistance);
    }
}
