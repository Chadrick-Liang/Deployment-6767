using System.Collections.Generic;
using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Bullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    [SerializeField] private float lifetime = 5f;

    // Skill settings
    [Header("Ricochet")]
    [SerializeField] private LayerMask wallLayer;

    [Header("Piercing")]
    private int piercingRemaining;
    private HashSet<GameObject> hitEnemies = new();

    [Header("Wall Pin")]
    private float wallPinStunDuration;
    private float wallPinDistance;

    [Header("Magnetic Nails")]
    private bool homingEnabled;
    private float homingRadius;
    private float homingTurnSpeed;
    private Transform homingTarget;
    private RoomController homingRoom;

    [Header("Thrown Back")]
    private float knockbackChance;
    private float knockbackDistance;

    [Header("Audio")]
    [Tooltip("Plays when this bullet damages something (nail into an enemy, enemy shot into the player).")]
    [SerializeField] private AudioClip hitTargetSound;
    [Tooltip("Optional, for enemy bullets: plays when the bullet is stopped by a wall. Leave empty on the player's nails.")]
    [SerializeField] private AudioClip hitWallSound;
    [SerializeField, Range(0f, 0.5f)] private float pitchVariation = 0.08f;
    [Tooltip("Mixer group (Weapon for the player's nails, Enemies for enemy bullets).")]
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

    [Header("Skill Audio (player nails; plays through Audio Output above)")]
    [Tooltip("Ricochet Nails: plays each time the nail bounces off a wall.")]
    [SerializeField] private AudioClip ricochetWallSound;
    [Tooltip("Knockback: plays when the nail knocks an enemy back.")]
    [SerializeField] private AudioClip knockbackSound;
    [Tooltip("Magnetic Nails: plays when the nail locks on to an enemy.")]
    [SerializeField] private AudioClip magneticLockOnSound;
    [Tooltip("Magnetic Nails: woosh when the nail starts curving towards its target (once per target).")]
    [SerializeField] private AudioClip magneticCurveSound;
    [Tooltip("Magnetic Nails: the nail must need at least this many degrees of turning to count as curving.")]
    [SerializeField, Min(0f)] private float magneticCurveMinAngle = 8f;
    [Tooltip("Magnetic Nails: at most one lock-on sound per this many seconds, across ALL nails (rapid fire / Multi Nail " +
             "would otherwise stack one per nail).")]
    [SerializeField, Min(0f)] private float magneticLockOnCooldown = 0.45f;
    [Tooltip("Magnetic Nails: at most one curve sound per this many seconds, across all nails.")]
    [SerializeField, Min(0f)] private float magneticCurveCooldown = 0.6f;
    [Tooltip("Magnetic Nails: the curve sound is faded out after this many seconds. 0 = full clip.")]
    [SerializeField, Min(0f)] private float magneticCurveMaxDuration = 0.25f;

    // Shared by every nail, so the magnetic sounds are rate-limited globally.
    private static float nextMagneticLockOnTime, nextMagneticCurveTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetMagneticSoundTimers() => nextMagneticLockOnTime = nextMagneticCurveTime = 0f;

    private Transform lockOnSoundTarget; // target the lock-on sound last played for
    private bool curveSoundPlayed;       // woosh already played for the current target

    [Header("Deflect")]
    [Tooltip("Bullet sprite colour once the player deflects it (matches the wrench slash).")]
    [SerializeField] private Color deflectedColor = new Color(0.75f, 0.92f, 1f, 1f);
    [Tooltip("Glow colour once deflected. Needs a NailGlow on the bullet.")]
    [SerializeField] private Color deflectedGlowColor = new Color(0.55f, 0.85f, 1f, 1f);

    [Header("Impact VFX")]
    [Tooltip("Spawned where the bullet hits a wall or solid object (not enemies or the player). Leave empty for none.")]
    [SerializeField] private ShockImpact wallImpactPrefab;
    [Tooltip("Also play the impact effect each time the bullet ricochets off a wall.")]
    [SerializeField] private bool impactOnRicochet = true;
    [Tooltip("Impact size after the 1st, 2nd, 3rd... bounce (1 = prefab size). The last value repeats. " +
             "The final hit that destroys the nail uses the size for the bounces it made.")]
    [SerializeField, Min(0f)] private float[] impactScalePerBounce = { 1.3f, 1.6f, 2f };
    
    // Explosion when the wrench destroys this bullet.
    [Header("Projectile Destruction")]
    [SerializeField] private Animator bulletAnimator;
    [SerializeField] private string explosionTrigger = "Explode";
    [SerializeField] private string explosionStateName = "Explode";
    [Tooltip("Sound played when the Wrench destroys this projectile.")]
    [SerializeField] private AudioClip destroyedByWrenchSound;

private bool isExploding;

    private Rigidbody2D rb;
    private Collider2D bulletCollider;
    private NailGlow glow; // optional: player nails only

    private int damage = 1;
    private GameObject owner;

    private int bouncesRemaining;
    private float bulletSpeed;

    /// <summary>How many surfaces this bullet has ricocheted off so far.</summary>
    public int BounceCount { get; private set; }
    /// <summary>Total ricochets this bullet was launched with.</summary>
    public int MaxBounces { get; private set; }

    /// <summary>How many enemies this bullet was launched able to pierce (0 = none).</summary>
    public int MaxPiercing { get; private set; }

    // Read-only flight state for visuals (e.g. Magnetic Nails' target marker and predicted path).
    public Transform HomingTarget => homingTarget;
    /// <summary>True while Magnetic Nails is active on this nail (whether or not it has a target yet).</summary>
    public bool IsHoming => homingEnabled;
    /// <summary>Where the nail is steering: the centre of the target's sprite.</summary>
    public Vector2 HomingAimPoint => homingTarget != null ? AimPointOf(homingTarget) : (Vector2)transform.position;
    public float HomingTurnSpeed => homingTurnSpeed;
    public float Speed => bulletSpeed;
    public Vector2 Direction => currentDirection;
    public LayerMask WallLayer => wallLayer;

    /// <summary>True if this bullet belongs to someone other than 'target' (e.g. an enemy shot at the player).</summary>
    public bool IsHostileTo(GameObject target) =>
        owner != null && target != null && owner.transform.root != target.transform.root;

    /// <summary>Rough radius of the bullet's collider, for contact tests against the wrench slash.</summary>
    public float ContactRadius
    {
        get
        {
            if (bulletCollider == null) return 0.05f;
            Vector3 e = bulletCollider.bounds.extents;
            return Mathf.Max(0.02f, Mathf.Min(e.x, e.y));
        }
    }

    /// <summary>This bullet's slot in the volley it was fired in (0-based), and the volley size.</summary>
    public int VolleyIndex { get; private set; }
    public int VolleyCount { get; private set; } = 1;

    /// <summary>Raised after each ricochet with the new BounceCount (1 = first bounce).</summary>
    public event System.Action<Bullet, int> Bounced;

    private Vector2 currentDirection;
    private Vector2 previousPosition;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        bulletCollider = GetComponent<Collider2D>();
        glow = GetComponent<NailGlow>();

        if (bulletAnimator == null)
        bulletAnimator = GetComponent<Animator>();

        rb.gravityScale = 0f;
        rb.collisionDetectionMode =
            CollisionDetectionMode2D.Continuous;

        // Trigger collider for hits; walls are found by raycast in FixedUpdate.
        bulletCollider.isTrigger = true;
    }

    private float dieAt;

    /// <summary>True once this nail has pinned an enemy (it stops flying; NailWallPin owns it).</summary>
    public bool IsPinned { get; private set; }

    void Start()
    {
        // Lifetime is checked in FixedUpdate (not Destroy(gameObject, lifetime)) so a pinned nail
        // isn't destroyed halfway through its pin.
        dieAt = Time.time + lifetime;
    }

    public void Launch(
        Vector2 direction,
        float speed,
        int bulletDamage = 1,
        GameObject bulletOwner = null,
        int ricochetCount = 0,
        int piercingCount = 0,
        float stunDuration = 0f,
        float stunDistance = 3f,
        float homingRadius = 0f,
        float homingTurnSpeed = 0f,
        float homingChance = 0f,
        float bulletKnockbackChance = 0f,
        float bulletKnockbackDistance = 0f,
        RoomController homingRoom = null
    )
    {
        damage = bulletDamage;
        owner = bulletOwner;
        this.homingRoom = homingRoom;

        bulletSpeed = speed;
        bouncesRemaining = Mathf.Max(0, ricochetCount);
        MaxBounces = bouncesRemaining;
        BounceCount = 0;
        piercingRemaining = Mathf.Max(0, piercingCount);
        MaxPiercing = piercingRemaining;

        currentDirection = direction.normalized;
        previousPosition = rb.position;

        wallPinStunDuration = Mathf.Max(0f, stunDuration);
        wallPinDistance = Mathf.Max(0f, stunDistance);
        hitEnemies.Clear();

        this.homingRadius = Mathf.Max(0f, homingRadius);
        this.homingTurnSpeed = Mathf.Max(0f, homingTurnSpeed);
        
        homingEnabled =
    this.homingRadius > 0f &&
    this.homingTurnSpeed > 0f &&
    Random.value <= Mathf.Clamp01(homingChance);

        homingTarget = null;
        lockOnSoundTarget = null;
        curveSoundPlayed = false;

        knockbackChance = Mathf.Clamp01(bulletKnockbackChance);
        knockbackDistance = bulletKnockbackDistance;

        rb.linearVelocity = currentDirection * bulletSpeed;
    }

    void FixedUpdate()
    {
        if (isExploding)
        return;

        if (!IsPinned && dieAt > 0f && Time.time >= dieAt)
        {
            Destroy(gameObject);
            return;
        }

        if (bulletSpeed <= 0f)
            return;
        
        UpdateHoming();

        float distance = bulletSpeed * Time.fixedDeltaTime;
        float castLength = distance + 0.05f;

        // Cast ahead to detect wall surfaces
        RaycastHit2D hit = Physics2D.Raycast(
            rb.position,
            currentDirection,
            castLength,
            wallLayer
        );

        // Doorways count as walls for bullets, even when the door is open, so shots
        // can't fly into the next room. Use whichever surface is reached first.
        if (TryHitDoorway(rb.position, rb.position + currentDirection * castLength,
                out float doorDistance, out Vector2 doorPoint, out Vector2 doorNormal) &&
            (hit.collider == null || doorDistance < hit.distance))
        {
            if (bouncesRemaining > 0)
            {
                Bounce(doorNormal, doorPoint);
                if (impactOnRicochet)
                    SpawnImpact(doorPoint);
            }
            else
            {
                SpawnImpact(doorPoint);
                PlaySound(hitWallSound);
                Destroy(gameObject);
            }

            previousPosition = rb.position;
            return;
        }

        if (hit.collider != null)
        {
            if (bouncesRemaining > 0)
            {
                Bounce(hit.normal, hit.point);
                if (impactOnRicochet)
                    SpawnImpact(hit.point);
            }
            else
            {
                SpawnImpact(hit.point);
                PlaySound(hitWallSound);
                Destroy(gameObject);
            }
        }

        previousPosition = rb.position;
    }

    // Magnetic Nails: steer towards the nearest reachable enemy.
    private void UpdateHoming()
{
    if (!homingEnabled)
        return;

    if (homingTarget == null)
    {
        homingTarget = FindNearestEnemy();

        if (homingTarget == null)
            return;
    }

    // Retarget if the current target died.
    MobBase mob = homingTarget.GetComponent<MobBase>();

    if (mob == null || mob.IsDead)
    {
        homingTarget = FindNearestEnemy();

        if (homingTarget == null)
            return;
    }

    // Every 3rd physics step, drop the target if the nail can no longer reach it,
    // so it doesn't curve after something it will miss.
    if (++reachCheckCounter % 3 == 0 &&
        !CanReach(homingTarget, rb.position, currentDirection))
    {
        homingTarget = FindNearestEnemy(); // another reachable enemy, or none
        if (homingTarget == null)
            return;
    }

    // Magnetic Nails audio: lock-on each time the nail takes a new target.
    if (homingTarget != lockOnSoundTarget)
    {
        lockOnSoundTarget = homingTarget;
        curveSoundPlayed = false;
        if (Time.time >= nextMagneticLockOnTime)
        {
            nextMagneticLockOnTime = Time.time + magneticLockOnCooldown;
            PlaySound(magneticLockOnSound);
        }
    }

    // Steer at the enemy's aim point, not its pivot (which is usually at its feet).
    Vector2 directionToTarget =
        AimPointOf(homingTarget) - rb.position;

    if (directionToTarget.sqrMagnitude < 0.0001f)
        return;

    directionToTarget.Normalize();

    // Gradually rotate towards the target.
    float angle = Vector2.SignedAngle(
    currentDirection,
    directionToTarget
);

float maxTurn = homingTurnSpeed * Time.fixedDeltaTime;

float turn = Mathf.Clamp(angle, -maxTurn, maxTurn);

// Magnetic Nails audio: woosh once when the nail actually starts bending towards this target.
if (!curveSoundPlayed && Mathf.Abs(angle) >= magneticCurveMinAngle)
{
    curveSoundPlayed = true;
    if (Time.time >= nextMagneticCurveTime && magneticCurveSound != null)
    {
        nextMagneticCurveTime = Time.time + magneticCurveCooldown;
        SfxPlayer.PlayFor(magneticCurveSound, transform.position, audioOutput, magneticCurveMaxDuration, pitchVariation);
    }
}

currentDirection =
    Quaternion.Euler(0f, 0f, turn) * currentDirection;

currentDirection.Normalize();

rb.linearVelocity = currentDirection * bulletSpeed;

float rotationAngle = Mathf.Atan2(
    currentDirection.y,
    currentDirection.x
) * Mathf.Rad2Deg;

transform.rotation = Quaternion.Euler(0f, 0f, rotationAngle);

}

// Cached lookups for AimPointOf, reset when the target changes.
private Transform aimCacheTarget;
private SpriteRenderer aimCacheRenderer;
private MobBase aimCacheMob;

/// <summary>Where homing aims on a target: the mob's AimPoint, else its sprite centre, else its position. Not cached.</summary>
public static Vector2 SpriteCentreOf(Transform target)
{
    MobBase mob = target.GetComponent<MobBase>();
    if (mob != null) return mob.AimPoint;   // mobs can define their own aim point

    SpriteRenderer sr = target.GetComponentInChildren<SpriteRenderer>();
    return sr != null && sr.enabled && sr.sprite != null ? (Vector2)sr.bounds.center : (Vector2)target.position;
}

private Vector2 AimPointOf(Transform target)
{
    if (target != aimCacheTarget)
    {
        aimCacheTarget = target;
        aimCacheMob = target.GetComponent<MobBase>();
        aimCacheRenderer = aimCacheMob == null ? target.GetComponentInChildren<SpriteRenderer>() : null;
    }

    if (aimCacheMob != null)
        return aimCacheMob.AimPoint;

    if (aimCacheRenderer != null && aimCacheRenderer.enabled && aimCacheRenderer.sprite != null)
        return aimCacheRenderer.bounds.center;

    return target.position;
}

private Transform FindNearestEnemy() => FindNearestEnemyFrom(rb.position, currentDirection);

/// <summary>
/// The enemy this nail would lock onto if it were at 'from' flying 'direction' (same rules as the
/// real homing). Used by MagneticNailVisual to predict where the straight flight turns.
/// </summary>
public Transform FindHomingTargetFrom(Vector2 from, Vector2 direction) =>
    homingEnabled ? FindNearestEnemyFrom(from, direction) : null;

// Nearest valid enemy in range that the nail can actually reach (see CanReach).
// Enemies it would curve toward and miss are ignored.
private Transform FindNearestEnemyFrom(Vector2 from, Vector2 direction)
{
    Collider2D[] nearby = Physics2D.OverlapCircleAll(
        from,
        homingRadius,
        LayerMask.GetMask("Enemy")
    );

    List<MobBase> candidates = new List<MobBase>();

    foreach (Collider2D col in nearby)
    {
        MobBase mob = col.GetComponentInParent<MobBase>();

        if (mob == null || mob.IsDead || candidates.Contains(mob))
            continue;

        // Skip enemies in a different room from where the nail was fired. If either room is
        // unknown, don't filter; CanReach still rejects anything behind a wall or doorway.
        if (homingRoom != null && mob.Room != null && mob.Room != homingRoom)
            continue;
        
        // Don't home towards an enemy this bullet has already hit.
        if (hitEnemies.Contains(mob.gameObject))
        continue;

        if (owner != null &&
            mob.transform.root == owner.transform.root)
            continue;

        candidates.Add(mob);
    }

    // Nearest first (measured to where the nail would aim, not the pivot); take the first one it can reach.
    candidates.Sort((a, b) =>
        Vector2.Distance(from, a.AimPoint).CompareTo(
        Vector2.Distance(from, b.AimPoint)));

    foreach (MobBase mob in candidates)
        if (CanReach(mob.transform, from, direction))
            return mob.transform;

    return null;
}

private const float ReachCheckMaxDistance = 10f; // how far ahead a reach check looks (world units)
private const float ReachHitDistance = 0.25f;    // this close to the enemy's centre counts as a hit
private int reachCheckCounter;

/// <summary>
/// Simulates this nail's homing from 'from' along 'direction' and returns true if it would hit
/// 'target'. False if it would miss, hit a wall or doorway first, or not arrive within
/// ReachCheckMaxDistance. Assumes the target doesn't move.
/// </summary>
public bool CanReach(Transform target, Vector2 from, Vector2 direction)
{
    if (target == null || bulletSpeed <= 0f || homingTurnSpeed <= 0f)
        return false;

    float dt = Time.fixedDeltaTime;
    float stepLength = bulletSpeed * dt;
    int maxSteps = Mathf.CeilToInt(ReachCheckMaxDistance / stepLength);
    float maxTurn = homingTurnSpeed * dt;
    Vector2 aim = SpriteCentreOf(target);
    Collider2D[] targetColliders = target.GetComponentsInChildren<Collider2D>();

    Vector2 pos = from;
    Vector2 dir = direction.sqrMagnitude > 0f ? direction.normalized : Vector2.right;

    for (int i = 0; i < maxSteps; i++)
    {
        Vector2 toTarget = aim - pos;
        float dist = toTarget.magnitude;
        if (dist <= ReachHitDistance || TouchesAny(targetColliders, pos))
            return true;

        float angle = Vector2.SignedAngle(dir, toTarget / Mathf.Max(0.0001f, dist));
        dir = (Vector2)(Quaternion.Euler(0f, 0f, Mathf.Clamp(angle, -maxTurn, maxTurn)) * dir);
        dir.Normalize();

        Vector2 next = pos + dir * stepLength;
        if (Physics2D.Raycast(pos, dir, stepLength, wallLayer).collider != null ||
            TryHitDoorway(pos, next, out _, out _, out _))
            return false;

        pos = next;
    }

    return false;
}

private static bool TouchesAny(Collider2D[] colliders, Vector2 point)
{
    if (colliders == null) return false;
    foreach (Collider2D c in colliders)
        if (c != null && c.enabled && !c.isTrigger && c.OverlapPoint(point))
            return true;
    return false;
}

    private void Bounce(Vector2 normal, Vector2 hitPoint)
    {
        currentDirection = Vector2.Reflect(
            currentDirection,
            normal
        ).normalized;

        bouncesRemaining--;

        // Move slightly away from wall
        rb.position = hitPoint + normal * 0.1f;

        rb.linearVelocity =
            currentDirection * bulletSpeed;

        float angle = Mathf.Atan2(
            currentDirection.y,
            currentDirection.x
        ) * Mathf.Rad2Deg;

        transform.rotation =
            Quaternion.Euler(0f, 0f, angle);

        BounceCount++;
        PlaySound(ricochetWallSound);
        Bounced?.Invoke(this, BounceCount);
    }

    /// <summary>Stops the nail where it is so it can act as a pin (no more flying, hits or homing).</summary>
    public void BeginPin()
    {
        IsPinned = true;
        bulletSpeed = 0f;
        rb.linearVelocity = Vector2.zero;
        bulletCollider.enabled = false;
        homingEnabled = false;
        homingTarget = null;
    }

    /// <summary>Spawns this nail's wall impact ring (glow colour, bounce size) at a point.</summary>
    public void SpawnImpactAt(Vector2 point) => SpawnImpact(point);

    /// <summary>Call before Launch: where this bullet sits in a multi-bullet volley.</summary>
    public void SetVolley(int index, int count)
    {
        VolleyCount = Mathf.Max(1, count);
        VolleyIndex = Mathf.Clamp(index, 0, VolleyCount - 1);
    }

    /// <summary>
    /// Does the segment a->b cross a doorway? Each door's blocker box spans the doorway along its
    /// longer side; crossing the box's centre line within that span counts as a hit.
    /// </summary>
    private static bool TryHitDoorway(Vector2 a, Vector2 b,
        out float distance, out Vector2 point, out Vector2 normal)
    {
        distance = float.MaxValue;
        point = Vector2.zero;
        normal = Vector2.zero;
        bool found = false;
        float segmentLength = (b - a).magnitude;

        var doors = Door.Active;
        for (int i = 0; i < doors.Count; i++)
        {
            Door door = doors[i];
            if (door == null) continue;
            BoxCollider2D box = door.Blocker as BoxCollider2D;
            if (box == null) continue;

            Transform t = box.transform;
            Vector2 la = (Vector2)t.InverseTransformPoint(a) - box.offset;
            Vector2 lb = (Vector2)t.InverseTransformPoint(b) - box.offset;

            bool spanX = box.size.x >= box.size.y;
            float halfSpan = (spanX ? box.size.x : box.size.y) * 0.5f;
            float acrossA = spanX ? la.y : la.x;
            float acrossB = spanX ? lb.y : lb.x;

            if (acrossA * acrossB >= 0f) continue; // didn't cross the doorway line

            float f = acrossA / (acrossA - acrossB);
            Vector2 lp = Vector2.Lerp(la, lb, f);
            if (Mathf.Abs(spanX ? lp.x : lp.y) > halfSpan) continue; // passed beside the doorway

            float d = f * segmentLength;
            if (d >= distance) continue;

            distance = d;
            point = Vector2.Lerp(a, b, f);
            Vector2 acrossAxis = t.TransformDirection(spanX ? Vector3.up : Vector3.right);
            normal = acrossAxis.normalized * Mathf.Sign(acrossA); // faces back toward the shooter's side
            found = true;
        }

        return found;
    }

    private void SpawnImpact(Vector2 point)
    {
        if (wallImpactPrefab == null)
            return;

        ShockImpact impact = ShockImpact.Spawn(wallImpactPrefab, point);
        if (impact == null)
            return;

        // Grows with each ricochet so bounces read even when the nail is too fast to follow.
        if (BounceCount > 0 && impactScalePerBounce != null && impactScalePerBounce.Length > 0)
            impact.SetSizeMultiplier(
                impactScalePerBounce[Mathf.Min(BounceCount, impactScalePerBounce.Length) - 1]);

        // Ring takes the nail's current (stacked) glow colour.
        if (glow != null)
            impact.SetColor(glow.CurrentColor);
    }

    private void PlaySound(AudioClip clip)
    {
        SfxPlayer.Play(clip, transform.position, audioOutput, pitchVariation);
    }

    /// <summary>
/// Plays the projectile explosion when destroyed by the Wrench.
/// The projectile remains alive until its explosion animation finishes.
/// </summary>
public bool PlayExplosion()
{
    if (isExploding)
        return false;

    isExploding = true;

    // Stop all projectile behaviour.
    bulletSpeed = 0f;
    homingEnabled = false;
    homingTarget = null;

    if (rb != null)
        rb.linearVelocity = Vector2.zero;

    if (bulletCollider != null)
        bulletCollider.enabled = false;

    // Played at this position, separate from the projectile.
    PlaySound(destroyedByWrenchSound);

    // Projectiles with no explosion animation (e.g. the final boss hands' projectiles) would
    // freeze in mid-air until the wait times out, so pop them straight away instead.
    if (!HasExplosionAnimation())
    {
        StartCoroutine(PopAndDestroy());
        return true;
    }

    bulletAnimator.ResetTrigger(explosionTrigger);
    bulletAnimator.SetTrigger(explosionTrigger);

    StartCoroutine(DestroyAfterExplosion());

    return true;
}
private bool HasExplosionAnimation()
{
    if (bulletAnimator == null || bulletAnimator.runtimeAnimatorController == null || !bulletAnimator.isActiveAndEnabled)
        return false;

    bool hasTrigger = false;
    foreach (AnimatorControllerParameter p in bulletAnimator.parameters)
        if (p.type == AnimatorControllerParameterType.Trigger && p.name == explosionTrigger) { hasTrigger = true; break; }

    return hasTrigger && bulletAnimator.HasState(0, Animator.StringToHash(explosionStateName));
}

// Quick shrink + fade where it was stopped, for projectiles that have no explosion animation.
private IEnumerator PopAndDestroy()
{
    const float duration = 0.12f;
    Vector3 startScale = transform.localScale;
    SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>();
    Color[] startColors = new Color[renderers.Length];
    for (int i = 0; i < renderers.Length; i++) startColors[i] = renderers[i].color;

    float t = 0f;
    while (t < duration)
    {
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / duration);
        transform.localScale = startScale * Mathf.Lerp(1f, 1.4f, k);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Color c = startColors[i];
            c.a *= 1f - k;
            renderers[i].color = c;
        }
        yield return null;
    }

    Destroy(gameObject);
}

private IEnumerator DestroyAfterExplosion()
{
    // Wait until the Animator enters the explosion state.
    float waitTimeout = 1f;
    float waited = 0f;

    while (!bulletAnimator.GetCurrentAnimatorStateInfo(0)
               .IsName(explosionStateName))
    {
        waited += Time.deltaTime;

        if (waited >= waitTimeout)
        {
            Debug.LogWarning(
                $"Bullet explosion state '{explosionStateName}' was not found. Destroying projectile.",
                this
            );

            Destroy(gameObject);
            yield break;
        }

        yield return null;
    }

    // Wait until the explosion animation finishes.
    while (bulletAnimator.GetCurrentAnimatorStateInfo(0).IsName(explosionStateName) &&
           bulletAnimator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f)
    {
        yield return null;
    }

    Destroy(gameObject);
}

    // Sends an enemy bullet back at its shooter, now owned by newOwner. Returns false if it can't be deflected.
    public bool Deflect(GameObject newOwner, float damageMultiplier = 1f)
    {
    if (newOwner == null || owner == null)
        return false;

    // Already ours (e.g. the player's own nail, or a bullet deflected earlier).
    if (owner.transform.root == newOwner.transform.root)
        return false;

    // Final boss (Director) projectiles can't be deflected.
    MobBase shooter = owner.GetComponent<MobBase>();
    if (shooter != null && shooter.IsFinalBoss)
        return false;

    Transform originalShooter = owner.transform;

    // Aim back at the shooter's aim point (where Magnetic Nails steer), not its pivot.
    Vector2 direction =
        (AimPointOf(originalShooter) - rb.position).normalized;

    if (direction.sqrMagnitude < 0.0001f)
        return false;

    // Multiplier never lowers damage.
    int originalDamage = damage;

    damage = Mathf.RoundToInt(
        damage * Mathf.Max(1f, damageMultiplier)
    );

    owner = newOwner;

    // Recolour right away so it looks like the player's bullet now.
    if (TryGetComponent(out SpriteRenderer bodySprite))
        bodySprite.color = deflectedColor;
    if (glow != null)
        glow.SetLayer("deflect", deflectedGlowColor, 1f, 50, GlowBlend.Tint);

    currentDirection = direction;
    rb.linearVelocity = currentDirection * bulletSpeed;

    // Deflected bullets don't ricochet.
    bouncesRemaining = 0;

    // Face the new direction.
    float angle = Mathf.Atan2(
        direction.y,
        direction.x
    ) * Mathf.Rad2Deg;

    transform.rotation = Quaternion.Euler(0f, 0f, angle);

    Debug.Log(
        $"[Deflect] Projectile redirected towards {originalShooter.name} | " +
        $"Original Damage: {originalDamage} | " +
        $"New Damage: {damage}"
    );

    return true;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        // Ignore the shooter
        if (owner != null &&
            other.transform.root == owner.transform.root)
            return;

        // No friendly fire: a bullet fired by an enemy passes through other enemies.
        // A deflected bullet belongs to the player (see Deflect), so it hits enemies again.
        if (owner != null &&
            owner.GetComponent<MobBase>() != null &&
            other.GetComponentInParent<MobBase>() != null)
            return;

        // Ignore walls here; raycast handles them
        bool isWall =
            (wallLayer.value &
            (1 << other.gameObject.layer)) != 0;

        if (isWall)
            return;

        
PlayerHealth playerHealth =
    other.GetComponentInParent<PlayerHealth>();

// If it's the player, try to deflect before applying damage.
if (playerHealth != null)
{
    // Dashing player: the bullet flies straight through instead of being used up.
    PlayerMovement movement = playerHealth.GetComponentInParent<PlayerMovement>();
    if (movement != null && movement.IsDashing)
        return;

    if (playerHealth.TryDeflectProjectile(this))
    {
        Debug.Log("[Deflect] Player successfully deflected projectile!");
        return;
    }
}

MonoBehaviour[] components =
    other.GetComponentsInParent<MonoBehaviour>();

        foreach (MonoBehaviour component in components)
{
    if (component is IDamageable damageable)
    {
        GameObject enemyRoot = component.gameObject;

        // Prevent hitting the same enemy multiple times.
        if (hitEnemies.Contains(enemyRoot))
            return;

        hitEnemies.Add(enemyRoot);

        // Drop it as the homing target so the nail picks another.
if (component is MobBase hitMob &&
    homingTarget == hitMob.transform)
{
    homingTarget = null;
}

        Debug.Log($"Bullet hit damageable: {component.name}");

        damageable.TakeDamage(damage);
        PlaySound(hitTargetSound);

        // Wall Pin: if the enemy is touching a wall behind it, the nail pins (stuns) it and stops.
        // Otherwise Knockback may push the enemy along the nail's direction, up to a wall,
        // so a later nail can pin it.
        if (component is MobBase mob && !mob.IsDead && !mob.ImmuneToCrowdControl)   // CC-immune enemies (bosses) skip both
        {
            bool knockbackRolled =
                knockbackChance > 0f &&
                knockbackDistance > 0f &&
                Random.value <= knockbackChance;

            NailWallPin pin = wallPinStunDuration > 0f ? GetComponent<NailWallPin>() : null;
            RaycastHit2D wallHit = default;
            bool wallBehind = pin != null &&
                mob.TryFindWallAlong(currentDirection, wallPinDistance, wallLayer, out wallHit);
            bool atWall = wallBehind &&
                wallHit.distance <= Mathf.Max(pin.TouchDistance, mob.KnockbackWallPadding + 0.01f);

            if (atWall)
            {
                pin.Pin(mob, currentDirection, wallHit, wallPinStunDuration);
                return;
            }

            if (knockbackRolled)
            {
                bool wasKnockedBack = mob.IsKnockedBack;
                mob.ApplyKnockback(currentDirection, knockbackDistance);
                if (!wasKnockedBack && mob.IsKnockedBack)
                    PlaySound(knockbackSound);
            }
        }

        // Continue travelling if piercing is available.
        if (piercingRemaining > 0)
        {
            piercingRemaining--;
            return;
        }

        Destroy(gameObject);
        return;
    }
}

        // Not damageable: stop only on solid (non-trigger) colliders,
        // so trigger zones like room encounters don't block bullets.
        if (!other.isTrigger)
        {
            SpawnImpact(other.ClosestPoint(rb.position));

            PlaySound(hitWallSound);
            Destroy(gameObject);
        }
    }
}
