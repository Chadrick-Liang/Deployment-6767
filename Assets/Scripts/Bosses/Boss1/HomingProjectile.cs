using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// A projectile that steers toward a target for its whole lifetime, then fades out and disappears.
/// Normally spawned and configured by HomingAttack through Launch(), but you can also put this on
/// your own prefab (it needs a Collider2D set to Is Trigger; the Rigidbody2D is handled automatically).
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
    [Tooltip("Rotate the object so its +X (right) axis faces the travel direction.")]
    [SerializeField] private bool rotateToVelocity = true;
    [Tooltip("Sprites fade out over this many seconds at the end of the lifetime. 0 = no fade.")]
    [SerializeField, Min(0f)] private float fadeOutDuration = 0.4f;

    [Header("Effects (optional prefabs)")]
    [Tooltip("Spawned where the projectile hits something.")]
    [SerializeField] private GameObject hitEffectPrefab;
    [Tooltip("Spawned where the projectile runs out of time.")]
    [SerializeField] private GameObject expireEffectPrefab;
    [Tooltip("Spawned effects are destroyed after this many seconds.")]
    [SerializeField] private float effectLifetime = 1f;

    [Header("Events")]
    public UnityEvent onHit = new UnityEvent();
    public UnityEvent onExpire = new UnityEvent();

    private AudioSource flightLoop;
    private AudioClip hitSound;
    private UnityEngine.Audio.AudioMixerGroup audioOutput;

    /// <summary>Optional sounds, handed over by HomingAttack right after Launch.</summary>
    public void SetAudio(AudioClip loop, AudioClip hit, UnityEngine.Audio.AudioMixerGroup output)
    {
        hitSound = hit;
        audioOutput = output;
        SfxPlayer.StopLoop(ref flightLoop);
        flightLoop = SfxPlayer.StartLoop(loop, transform, output);
    }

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
        rb.bodyType = RigidbodyType2D.Kinematic;   // we steer it ourselves
        rb.gravityScale = 0f;

        // Remember sprite alphas so the end-of-life fade can restore proportions.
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
        if (rotateToVelocity) transform.right = direction;
    }

    void FixedUpdate()
    {
        if (!launched || finished) return;

        // Lifetime: stop when time is up.
        age += Time.fixedDeltaTime;
        if (age >= lifetime)
        {
            Expire();
            return;
        }

        // Homing: rotate our travel direction toward the target, limited by turnRate.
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
        if (rotateToVelocity) transform.right = direction;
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

        // Ignore the boss that fired us.
        if (owner != null && other.transform.root == owner.transform.root)
            return;

        // Something we're allowed to damage (the player): hurt it and disappear.
        if (((1 << other.gameObject.layer) & damageLayers.value) != 0)
        {
            IDamageable damageable = other.GetComponentInParent<IDamageable>();
            if (damageable != null) damageable.TakeDamage(damage);

            Hit();
            return;
        }

        // Solid obstacle (wall etc.): disappear. Other triggers are ignored.
        if (!other.isTrigger)
            Hit();
    }

    private void Hit()
    {
        finished = true;
        onHit.Invoke();
        SfxPlayer.Play(hitSound, transform.position, audioOutput, 0.08f);
        SpawnEffect(hitEffectPrefab);
        Destroy(gameObject);
    }

    private void Expire()
    {
        finished = true;
        onExpire.Invoke();
        SpawnEffect(expireEffectPrefab);
        Destroy(gameObject);
    }

    private void SpawnEffect(GameObject prefab)
    {
        if (prefab == null) return;
        GameObject fx = Instantiate(prefab, transform.position, Quaternion.identity);
        if (effectLifetime > 0f) Destroy(fx, effectLifetime);
    }
}