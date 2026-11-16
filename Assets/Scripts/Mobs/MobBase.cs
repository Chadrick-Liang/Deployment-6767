using System.Collections;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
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

    protected int currentHealth;
    protected Transform player;
    protected Rigidbody2D rb;
    protected bool isDead;

    private SpriteRenderer[] renderers;
    private Color[] originalColors;
    private Coroutine flashRoutine;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        originalColors = new Color[renderers.Length];
        for (int i = 0; i < renderers.Length; i++)
            originalColors[i] = renderers[i].color;
    }

    protected virtual void Start()
    {
        currentHealth = maxHealth;

        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
        else Debug.LogWarning($"{name}: no object tagged 'Player' found.");
    }

    protected virtual void FixedUpdate()
    {
        if (isDead || player == null) return;

        HandleAI();
    }

    protected abstract void HandleAI();

    public virtual void TakeDamage(int amount)
    {
        if (isDead) return;

        currentHealth -= amount;

        if (currentHealth <= 0)
        {
            Die();
            return;
        }

        Flash();
    }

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
            for (int i = 0; i < renderers.Length; i++)
                if (renderers[i] != null) renderers[i].color = originalColors[i];
            yield return wait;
        }

        flashRoutine = null;
    }

    protected virtual void Die()
    {
        if (isDead) return;

        isDead = true;

        // Award XP to the player
        if (player != null)
        {
            PlayerExperience experience =
                player.GetComponent<PlayerExperience>();

            if (experience != null)
            {
                experience.AddXP(xpReward);
            }
        }

        Destroy(gameObject);
    }
}
