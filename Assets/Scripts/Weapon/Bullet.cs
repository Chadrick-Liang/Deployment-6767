
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class Bullet : MonoBehaviour
{
    [Header("Bullet Settings")]
    [SerializeField] private float lifetime = 5f;

    private Rigidbody2D rb;
    private int damage = 1;
    private GameObject owner;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        rb.gravityScale = 0f;
        rb.collisionDetectionMode =
            CollisionDetectionMode2D.Continuous;
    }

    void Start()
    {
        Destroy(gameObject, lifetime);
    }

    public void Launch(
        Vector2 direction,
        float speed,
        int bulletDamage = 1,
        GameObject bulletOwner = null
    )
    {
        damage = bulletDamage;
        owner = bulletOwner;

        rb.linearVelocity =
            direction.normalized * speed;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        // Ignore collisions with the shooter
        if (owner != null &&
            other.transform.root == owner.transform.root)
        {
            return;
        }

        // Check for a damageable target
        MonoBehaviour[] components =
            other.GetComponentsInParent<MonoBehaviour>();

        foreach (MonoBehaviour component in components)
        {
            if (component is IDamageable damageable)
            {
                damageable.TakeDamage(damage);
                break;
            }
        }

        // Destroy bullet on impact
        Destroy(gameObject);
    }
}
