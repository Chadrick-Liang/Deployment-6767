using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A projectile that steers toward a target for its whole lifetime, then fades out and disappears.
/// HomingAttack spawns it and calls Launch(). The prefab needs a trigger Collider2D;
/// the Rigidbody2D is added and set up automatically.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(Collider2D))]
public class HomingProjectile : MonoBehaviour
{
    [Header("Defaults (overridden by Launch)")]
    [SerializeField] private float speed = 6f;
    [Tooltip("Max turn speed in degrees per second. Lower = easier to dodge.")]
    [SerializeField] private float turnRate = 120f;
    [Tooltip("Seconds the projectile lives (and keeps homing).")]
    [SerializeField] private float lifetime = 5f;
    [SerializeField] private int damage = 1;

    [Header("Visuals")]
    [Tooltip("Sprites fade out over this many seconds at the end of the lifetime. 0 = no fade.")]
    [SerializeField, Min(0f)] private float fadeOutDuration = 0.4f;

    [Header("Events")]
    public UnityEvent onHit = new UnityEvent();
    public UnityEvent onExpire = new UnityEvent();

    private Rigidbody2D rb;
    private Transform target;
    private GameObject owner;
    private LayerMask damageLayers = ~0;
    private Vector2 direction = Vector2.right;

    private float age;
    private bool launched;
    private bool finished;

    private SpriteRenderer[] renderers;
    private float[] baseAlpha;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Kinematic;   // moved by code, not physics
        rb.gravityScale = 0f;

        // Remember each sprite's starting alpha for the end-of-life fade.
        renderers = GetComponentsInChildren<SpriteRenderer>();
        baseAlpha = new float[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            baseAlpha[i] = renderers[i].color.a;
    }

    /// <summary>Configures and starts the projectile. Called by HomingAttack right after spawning.</summary>
    public void Launch(
        Vector2 startDirection,
        Transform homingTarget,
        GameObject projectileOwner,
        LayerMask layersToDamage,
        float projectileSpeed,
        float projectileTurnRate,
        float projectileLifetime,
        int projectileDamage)
    {
        direction = startDirection.normalized;
        target = homingTarget;
        owner = projectileOwner;
        damageLayers = layersToDamage;
        speed = projectileSpeed;
        turnRate = projectileTurnRate;
        lifetime = projectileLifetime;
        damage = projectileDamage;

        launched = true;
        rb.linearVelocity = direction * speed;
        transform.right = direction;   // +X faces the travel direction
    }

    void FixedUpdate()
    {
        if (!launched || finished) return;

        age += Time.fixedDeltaTime;
        if (age >= lifetime)
        {
            Expire();
            return;
        }

        // Turn toward the target, at most turnRate degrees per second.
        if (target != null)
        {
            Vector2 desired = ((Vector2)target.position - rb.position).normalized;

            float current = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            float wanted = Mathf.Atan2(desired.y, desired.x) * Mathf.Rad2Deg;
            float next = Mathf.MoveTowardsAngle(current, wanted, turnRate * Time.fixedDeltaTime);

            direction = new Vector2(
                Mathf.Cos(next * Mathf.Deg2Rad),
                Mathf.Sin(next * Mathf.Deg2Rad));
        }

        rb.linearVelocity = direction * speed;
        transform.right = direction;   // +X faces the travel direction
    }

    // Fade the sprites out during the last 'fadeOutDuration' seconds.
    void Update()
    {
        if (!launched || finished || fadeOutDuration <= 0f) return;

        float remaining = lifetime - age;
        if (remaining >= fadeOutDuration) return;

        float factor = Mathf.Clamp01(remaining / fadeOutDuration);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null) continue;
            Color c = renderers[i].color;
            c.a = baseAlpha[i] * factor;
            renderers[i].color = c;
        }
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (!launched || finished) return;

        // Ignore the boss that fired it.
        if (owner != null && other.transform.root == owner.transform.root)
            return;

        // On a damage layer (the player): hurt it and disappear.
        if (((1 << other.gameObject.layer) & damageLayers.value) != 0)
        {
            // Pass through a dashing player.
            PlayerMovement movement = other.GetComponentInParent<PlayerMovement>();
            if (movement != null && movement.IsDashing)
                return;

            IDamageable damageable = other.GetComponentInParent<IDamageable>();
            if (damageable != null) damageable.TakeDamage(damage);

            Hit();
            return;
        }

        // Solid obstacle (wall etc.): disappear. Ignore other triggers.
        if (!other.isTrigger)
            Hit();
    }

    private void Hit()
    {
        finished = true;
        onHit.Invoke();
        Destroy(gameObject);
    }

    private void Expire()
    {
        finished = true;
        onExpire.Invoke();
        Destroy(gameObject);
    }
}