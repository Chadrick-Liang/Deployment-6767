using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Bullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    [SerializeField] private float lifetime = 5f;

    // skills related 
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

    [Header("Thrown Back")]
    private float knockbackChance;
    private float knockbackDistance;

    // audio and impact effects
    [Header("Audio")]
    [Tooltip("Plays when this bullet damages something (nail into an enemy, enemy shot into the player).")]
    [SerializeField] private AudioClip hitTargetSound;
    [Tooltip("Optional, for enemy bullets: plays when the bullet is stopped by a wall. Leave empty on the player's nails.")]
    [SerializeField] private AudioClip hitWallSound;
    [SerializeField, Range(0f, 0.5f)] private float pitchVariation = 0.08f;
    [Tooltip("Mixer group (Weapon for the player's nails, Enemies for enemy bullets).")]
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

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
    public int BouncesRemaining => bouncesRemaining;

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

        rb.gravityScale = 0f;
        rb.collisionDetectionMode =
            CollisionDetectionMode2D.Continuous;

        // Keep trigger collision for enemy/boss damage
        bulletCollider.isTrigger = true;
    }

    void Start()
    {
        Destroy(gameObject, lifetime);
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
        float bulletKnockbackChance = 0f,
        float bulletKnockbackDistance = 0f
    )
    {
        damage = bulletDamage;
        owner = bulletOwner;

        bulletSpeed = speed;
        bouncesRemaining = Mathf.Max(0, ricochetCount);
        MaxBounces = bouncesRemaining;
        BounceCount = 0;
        piercingRemaining = Mathf.Max(0, piercingCount);

        currentDirection = direction.normalized;
        previousPosition = rb.position;

        wallPinStunDuration = Mathf.Max(0f, stunDuration);
        wallPinDistance = Mathf.Max(0f, stunDistance);
        hitEnemies.Clear();

        this.homingRadius = Mathf.Max(0f, homingRadius);
        this.homingTurnSpeed = Mathf.Max(0f, homingTurnSpeed);
        
        homingEnabled = this.homingRadius > 0f &&
                this.homingTurnSpeed > 0f;

        homingTarget = null;

        knockbackChance = Mathf.Clamp01(bulletKnockbackChance);
        knockbackDistance = bulletKnockbackDistance;

        rb.linearVelocity = currentDirection * bulletSpeed;
    }

    void FixedUpdate()
    {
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
                    SpawnImpact(doorPoint, doorNormal);
            }
            else
            {
                SpawnImpact(doorPoint, doorNormal);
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
                    SpawnImpact(hit.point, hit.normal);
            }
            else
            {
                SpawnImpact(hit.point, hit.normal);
                PlaySound(hitWallSound);
                Destroy(gameObject);
            }
        }

        previousPosition = rb.position;
    }

    // for magnetic nails skill
    private void UpdateHoming()
{
    if (!homingEnabled)
        return;

    // Find a target if we don't have one.
    if (homingTarget == null)
    {
        homingTarget = FindNearestEnemy();

        if (homingTarget == null)
            return;
    }

    // Check whether the target is still alive and nearby.
    MobBase mob = homingTarget.GetComponent<MobBase>();

    if (mob == null || mob.IsDead)
    {
        homingTarget = FindNearestEnemy();

        if (homingTarget == null)
            return;
    }

    Vector2 directionToTarget =
        (Vector2)homingTarget.position - rb.position;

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

private Transform FindNearestEnemy()
{
    Collider2D[] nearby = Physics2D.OverlapCircleAll(
        rb.position,
        homingRadius,
        LayerMask.GetMask("Enemy")
    );

    Transform nearest = null;
    float nearestDistance = float.MaxValue;

    foreach (Collider2D col in nearby)
    {
        MobBase mob = col.GetComponentInParent<MobBase>();

        if (mob == null || mob.IsDead)
            continue;
        
        // Don't home towards an enemy this bullet has already hit.
        if (hitEnemies.Contains(mob.gameObject))
        continue;

        if (owner != null &&
            mob.transform.root == owner.transform.root)
            continue;

        float distance = Vector2.Distance(
            rb.position,
            mob.transform.position
        );

        if (distance < nearestDistance)
        {
            nearestDistance = distance;
            nearest = mob.transform;
        }
    }

    return nearest;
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
        Bounced?.Invoke(this, BounceCount);
    }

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

    private void SpawnImpact(Vector2 point, Vector2 normal)
    {
        if (wallImpactPrefab == null)
            return;

        ShockImpact impact = ShockImpact.Spawn(wallImpactPrefab, point, normal);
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

    // for defleting bullets using the deflect skill
    public bool Deflect(GameObject newOwner, float damageMultiplier = 1f)
    {
    if (newOwner == null || owner == null)
        return false;

    // Remember the original enemy shooter.
    Transform originalShooter = owner.transform;

    // Find the direction from the bullet to its original shooter.
    Vector2 direction =
        ((Vector2)originalShooter.position - rb.position).normalized;

    if (direction.sqrMagnitude < 0.0001f)
        return false;

    // Increase projectile damage.
    int originalDamage = damage;

    damage = Mathf.RoundToInt(
        damage * Mathf.Max(1f, damageMultiplier)
    );

    // Transfer ownership to the Player.
    owner = newOwner;

    // Recolour right away (same frame) so it reads as "the player's bullet now".
    if (TryGetComponent(out SpriteRenderer bodySprite))
        bodySprite.color = deflectedColor;
    if (glow != null)
        glow.SetLayer("deflect", deflectedGlowColor, 1f, 50, GlowBlend.Tint);

    // Redirect the projectile.
    currentDirection = direction;
    rb.linearVelocity = currentDirection * bulletSpeed;

    // Reset ricochet tracking for now.
    bouncesRemaining = 0;

    // Rotate the projectile to face its new direction.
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

        // Ignore walls here; raycast handles them
        bool isWall =
            (wallLayer.value &
            (1 << other.gameObject.layer)) != 0;

        if (isWall)
            return;

        
// Check whether this is the Player.
PlayerHealth playerHealth =
    other.GetComponentInParent<PlayerHealth>();

// Attempt projectile deflection before applying damage.
if (playerHealth != null)
{
    if (playerHealth.TryDeflectProjectile(this))
    {
        Debug.Log("[Deflect] Player successfully deflected projectile!");
        return;
    }
}

// Check for damageable targets.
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

        // If this was our current target, find another one.
if (component is MobBase hitMob &&
    homingTarget == hitMob.transform)
{
    homingTarget = null;
}

        Debug.Log($"Bullet hit damageable: {component.name}");

        damageable.TakeDamage(damage);
        PlaySound(hitTargetSound);

        // Wall Pin: stun enemies if they are close enough to a wall.
if (component is MobBase mob)
{
    mob.TryStunNearWall(
        wallPinDistance,
        wallPinStunDuration,
        wallLayer
    );
}
        // Nailgun knockback skill
if (knockbackChance > 0f &&
    knockbackDistance > 0f &&
    Random.value <= knockbackChance &&
    component is MobBase knockbackMob)
{
    knockbackMob.ApplyKnockback(currentDirection, knockbackDistance);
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

        // Not a damageable target. Only stop on solid obstacles
        // (non-trigger colliders). Ignore unrelated trigger volumes
        // such as room-encounter zones so the bullet keeps flying.
        if (!other.isTrigger)
        {
            Vector2 hitPoint = other.ClosestPoint(rb.position);
            Vector2 hitNormal = rb.position - hitPoint;
            if (hitNormal.sqrMagnitude < 0.0001f)
                hitNormal = -currentDirection;
            SpawnImpact(hitPoint, hitNormal);

            PlaySound(hitWallSound);
            Destroy(gameObject);
        }
    }
}
