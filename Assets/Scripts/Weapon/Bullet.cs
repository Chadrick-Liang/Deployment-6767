
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Bullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    [SerializeField] private float lifetime = 5f;

    [Header("Ricochet")]
    [SerializeField] private LayerMask wallLayer;

    [Header("Audio")]
    [Tooltip("Plays when this bullet damages something (nail into an enemy, enemy shot into the player).")]
    [SerializeField] private AudioClip hitTargetSound;
    [Tooltip("Optional, for enemy bullets: plays when the bullet is stopped by a wall. Leave empty on the player's nails.")]
    [SerializeField] private AudioClip hitWallSound;
    [SerializeField, Range(0f, 0.5f)] private float pitchVariation = 0.08f;
    [Tooltip("Mixer group (Weapon for the player's nails, Enemies for enemy bullets).")]
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

    private Rigidbody2D rb;
    private Collider2D bulletCollider;

    private int damage = 1;
    private GameObject owner;

    private int bouncesRemaining;
    private float bulletSpeed;

    private Vector2 currentDirection;
    private Vector2 previousPosition;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        bulletCollider = GetComponent<Collider2D>();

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
        int ricochetCount = 0
    )
    {
        damage = bulletDamage;
        owner = bulletOwner;

        bulletSpeed = speed;
        bouncesRemaining = Mathf.Max(0, ricochetCount);

        currentDirection = direction.normalized;
        previousPosition = rb.position;

        rb.linearVelocity = currentDirection * bulletSpeed;
    }

    void FixedUpdate()
    {
        if (bulletSpeed <= 0f)
            return;

        float distance = bulletSpeed * Time.fixedDeltaTime;

        // Cast ahead to detect wall surfaces
        RaycastHit2D hit = Physics2D.Raycast(
            rb.position,
            currentDirection,
            distance + 0.05f,
            wallLayer
        );

        if (hit.collider != null)
        {
            if (bouncesRemaining > 0)
            {
                Bounce(hit.normal, hit.point);
            }
            else
            {
                PlaySound(hitWallSound);
                Destroy(gameObject);
            }
        }

        previousPosition = rb.position;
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
    }

    private void PlaySound(AudioClip clip)
    {
        SfxPlayer.Play(clip, transform.position, audioOutput, pitchVariation);
    }

    // for defleting bullets using the deflect skill
    public bool Deflect(GameObject newOwner)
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

    // Transfer ownership to the Player.
    owner = newOwner;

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

    Debug.Log($"[Deflect] Projectile redirected towards {originalShooter.name}");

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
                Debug.Log($"Bullet hit damageable: {component.name}");
                
                damageable.TakeDamage(damage);
                PlaySound(hitTargetSound);
                Destroy(gameObject);
                return;
            }
        }

        // Not a damageable target. Only stop on solid obstacles
        // (non-trigger colliders). Ignore unrelated trigger volumes
        // such as room-encounter zones so the bullet keeps flying.
        if (!other.isTrigger)
        {
            PlaySound(hitWallSound);
            Destroy(gameObject);
        }
    }
}
