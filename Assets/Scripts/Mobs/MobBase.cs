using System.Collections;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Events;
using UnityEngine.Playables;

[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(BoxCollider2D))]
public abstract class MobBase : MonoBehaviour, IDamageable
{
    [Header("Stats")]
    [SerializeField] protected int maxHealth = 20;
    [SerializeField] protected float moveSpeed = 1.5f;
    [SerializeField] protected int damage = 5;

    [Header("Experience")]
    [SerializeField, Min(0)] protected int xpReward = 1;
    public int XpReward => xpReward;

    [Header("Damage Flash")]
    [SerializeField] protected Color flashColor = Color.red;
    [Tooltip("Total time the flicker lasts.")]
    [SerializeField] protected float flashDuration = 0.3f;
    [Tooltip("How many times it blinks red during the flicker.")]
    [SerializeField] protected int flashCount = 3;

    [Header("Death")]
    [Tooltip("Played on the mob's Animator when it dies, then the mob is removed. " +
             "Doesn't need a state in the Animator Controller. Leave empty to remove the mob instantly.")]
    [SerializeField] protected AnimationClip deathClip;

    [Header("Health Events")]
    [Tooltip("Invoked with (current health, max health) after every hit.")]
    public UnityEvent<int, int> OnHealthChanged = new UnityEvent<int, int>();
    [Tooltip("Invoked once when the mob dies.")]
    public UnityEvent OnDied = new UnityEvent();

    [Header("Toggle AI")]
    public bool ToggleAI;

    [Tooltip("Tag of the object this mob targets. If the tag is on a child of the player, the object with the player's Rigidbody2D is used.")]
    [SerializeField] protected string playerTag = "Player";

    public int Current => currentHealth;
    public int Max => maxHealth;
    public bool IsDead => isDead;

    /// <summary>While true, TakeDamage is ignored.</summary>
    public bool Invulnerable { get; set; }

    protected int currentHealth;
    protected Transform player;
    protected Rigidbody2D rb;
    protected BoxCollider2D body;          // the mob's solid hitbox (bullets hit this)
    protected Collider2D playerBody;       // the player's hurtbox (or its solid collider if it has none)
    protected bool isDead;

    private SpriteRenderer[] renderers;
    private Color[] originalColors;   // colours at startup
    private Color[] restColors;       // colours to return to after a flash (original or tinted)
    private Coroutine flashRoutine;
    private PlayableGraph deathGraph;

    /// Editor only: runs when the script is first added (or Reset from the component menu).
    /// Sets up the Rigidbody2D and fits the BoxCollider2D to the sprite, matching the other mobs.
    protected virtual void Reset()
    {
        Rigidbody2D body2D = GetComponent<Rigidbody2D>();
        body2D.bodyType = RigidbodyType2D.Dynamic;
        body2D.gravityScale = 0f;
        body2D.mass = 10f;
        body2D.freezeRotation = true;
        body2D.interpolation = RigidbodyInterpolation2D.Interpolate;
        body2D.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        BoxCollider2D box = GetComponent<BoxCollider2D>();
        box.isTrigger = false;
        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null && sr.sprite != null)
        {
            Bounds b = sr.sprite.bounds;
            box.offset = transform.InverseTransformPoint(sr.transform.TransformPoint(b.center));
            box.size = b.size;
        }

        int enemyLayer = LayerMask.NameToLayer("Enemy");
        if (enemyLayer >= 0) gameObject.layer = enemyLayer;
    }

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        body = GetComponent<BoxCollider2D>();

        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        currentHealth = maxHealth;

        renderers = GetFlashRenderers();
        originalColors = new Color[renderers.Length];
        restColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
        {
            originalColors[i] = renderers[i].color;
            restColors[i] = originalColors[i];
        }
    }

    protected virtual void Start()
    {
        player = FindPlayer();
        if (player == null) Debug.LogWarning($"{name}: no object tagged '{playerTag}' found.");

        if (player != null)
        {
            // Aim at the body (the hurtbox), not the feet collider.
            PlayerMovement pm = player.GetComponent<PlayerMovement>();
            if (pm != null && pm.Hurtbox != null) playerBody = pm.Hurtbox;
            else
                foreach (Collider2D c in player.GetComponentsInChildren<Collider2D>())
                    if (!c.isTrigger) { playerBody = c; break; }
        }
    }

    /// <summary>
    /// The player's root: the object with its Rigidbody2D (and solid collider).
    /// The tag may also sit on a child (e.g. the sprite "Body"), and FindGameObjectWithTag returns any of the
    /// tagged objects, so climb from whichever one we got to the body that owns it.
    /// </summary>
    protected Transform FindPlayer()
    {
        GameObject p = GameObject.FindGameObjectWithTag(playerTag);
        if (p == null) return null;

        Rigidbody2D body2D = p.GetComponentInParent<Rigidbody2D>();
        return body2D != null ? body2D.transform : p.transform;
    }

    // middle of this mob's visible body. Sprite pivots are at the feet
    protected Vector2 BodyCenter()
    {
        SpriteRenderer s = GetComponentInChildren<SpriteRenderer>();
        if (s != null && s.sprite != null) return s.bounds.center;
        return ColliderCenter(body != null ? body : GetComponent<Collider2D>(), transform);
    }

    protected Vector2 PlayerCenter()
    {
        return ColliderCenter(playerBody, player);
    }

    // fallback if the collider is missing
    protected static Vector2 ColliderCenter(Collider2D col, Transform fallback)
    {
        if (col != null) return col.bounds.center;
        return fallback != null ? (Vector2)fallback.position : Vector2.zero;
    }

    protected MeleeHitbox CreateContactHitbox(float sizeScale = 1f)
    {
        GameObject go = new GameObject("ContactHitbox");
        go.transform.SetParent(transform, false);

        int hitboxLayer = LayerMask.NameToLayer("EnemyHitbox");
        if (hitboxLayer >= 0) go.layer = hitboxLayer;
        else Debug.LogWarning($"{name}: no 'EnemyHitbox' layer, contact hitbox may not touch the player.");

        BoxCollider2D box = go.AddComponent<BoxCollider2D>();
        box.isTrigger = true;
        if (body != null)
        {
            box.offset = body.offset;
            box.size = body.size * sizeScale;
        }

        MeleeHitbox hitbox = go.AddComponent<MeleeHitbox>();
        hitbox.Init(damage, transform, LayerMask.GetMask("Player"));

        go.SetActive(false);
        return hitbox;
    }

    protected virtual void FixedUpdate()
    {
        if (isDead || player == null) return;
        if (ToggleAI){
            HandleAI();
        }
    }

    protected abstract void HandleAI();

    /// <summary>The sprites that flash/tint. Defaults to every SpriteRenderer under this object.</summary>
    protected virtual SpriteRenderer[] GetFlashRenderers()
    {
        return GetComponentsInChildren<SpriteRenderer>(true);
    }

    public virtual void TakeDamage(int amount)
    {
        if (isDead || Invulnerable || amount <= 0) return;

        currentHealth = Mathf.Max(0, currentHealth - amount);
        OnHealthChanged.Invoke(currentHealth, maxHealth);

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        Flash();
    }

    // ------------------------------------------------------------ flash / tint

    protected void Flash()
    {
        if (renderers.Length == 0 || flashCount <= 0) return;

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        float half = flashDuration / (flashCount * 2f);
        WaitForSeconds wait = new WaitForSeconds(half);

        for (int n = 0; n < flashCount; n++)
        {
            foreach (SpriteRenderer r in renderers)
                if (r != null) r.color = flashColor;
            yield return wait;
            ApplyRestColors();
            yield return wait;
        }

        flashRoutine = null;
    }

    /// <summary>Tints the mob's sprites until ClearTint is called. Damage flashes return to this tint.</summary>
    public void SetTint(Color tint)
    {
        for (int i = 0; i < restColors.Length; i++)
            restColors[i] = tint;

        if (flashRoutine == null) ApplyRestColors();
    }

    /// <summary>Restores the sprites' original colours.</summary>
    public void ClearTint()
    {
        for (int i = 0; i < restColors.Length; i++)
            restColors[i] = originalColors[i];

        if (flashRoutine == null) ApplyRestColors();
    }

    private void ApplyRestColors()
    {
        for (int i = 0; i < renderers.Length; i++)
            if (renderers[i] != null) renderers[i].color = restColors[i];
    }

    // ------------------------------------------------------------ death

    protected void Die()
    {
        if (isDead) return;

        isDead = true;

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
            flashRoutine = null;
            ApplyRestColors();
        }

        AwardXP();
        OnDied.Invoke();
        OnDeath();
    }

    /// <summary>What happens to the body after death. Default: plays deathClip (if set), then removes the mob.</summary>
    protected virtual void OnDeath()
    {
        Animator animator = GetComponent<Animator>();
        if (deathClip == null || animator == null)
        {
            Destroy(gameObject);
            return;
        }

        // The corpse stops moving and can't be hit or touch the player.
        // Child colliders (e.g. contact hitboxes) are attached to this body, so this turns them off too.
        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        // Play the clip directly on the Animator, overriding its controller,
        // so every mob can share one clip without a Death state in each controller.
        AnimationPlayableUtilities.PlayClip(animator, deathClip, out deathGraph);
        StartCoroutine(RemoveAfterDeathClip());
    }

    private IEnumerator RemoveAfterDeathClip()
    {
        yield return new WaitForSeconds(deathClip.length);
        Destroy(gameObject);
    }

    protected virtual void OnDestroy()
    {
        if (deathGraph.IsValid()) deathGraph.Destroy();
    }

    private void AwardXP()
    {
        if (xpReward <= 0) return;

        if (player == null) player = FindPlayer();
        if (player == null) return;

        PlayerExperience experience = player.GetComponentInParent<PlayerExperience>();
        if (experience == null) experience = player.GetComponentInChildren<PlayerExperience>();

        if (experience != null)
        {
            Debug.Log(
                $"[Mob XP] {gameObject.name} " +
                $"(Instance ID: {GetInstanceID()}) " +
                $"awarding {xpReward} XP.",
                gameObject
            );

            experience.AddXP(xpReward);
        }
        else
        {
            Debug.LogWarning(
                $"{name}: PlayerExperience not found on " +
                $"{player.name} or its parents/children."
            );
        }
    }
}
