
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Bullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    [SerializeField] private float lifetime = 5f;

    [Header("Ricochet")]
    [SerializeField] private LayerMask wallLayer;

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

        // Check for damageable targets
        MonoBehaviour[] components =
            other.GetComponentsInParent<MonoBehaviour>();

        foreach (MonoBehaviour component in components)
        {
            if (component is IDamageable damageable)
            {
                damageable.TakeDamage(damage);
                Destroy(gameObject);
                return;
            }
        }

        // Not a damageable target. Only stop on solid obstacles
        // (non-trigger colliders). Ignore unrelated trigger volumes
        // such as room-encounter zones so the bullet keeps flying.
        if (!other.isTrigger)
        {
            Destroy(gameObject);
        }
    }
}
