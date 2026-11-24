using System.Collections;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Rigidbody2D))]
public abstract class MobBase : MonoBehaviour, IDamageable
{
    [Header("Stats")]
    [SerializeField] protected int maxHealth = 20;
    [SerializeField] protected float moveSpeed = 1.5f;
    [SerializeField] protected int damage = 5;

    [Header("Rewards")]
    [SerializeField, Min(0)] protected int xpReward = 1;
    [SerializeField, Min(0)] protected int ramReward = 0;

    [Header("Damage Flash")]
    [SerializeField] protected Color flashColor = Color.red;
    [Tooltip("Total time the flicker lasts.")]
    [SerializeField] protected float flashDuration = 0.3f;
    [Tooltip("How many times it blinks red during the flicker.")]
    [SerializeField] protected int flashCount = 3;

    [Header("Health Events")]
    [Tooltip("Invoked with (current health, max health) after every hit.")]
    public UnityEvent<int, int> OnHealthChanged = new UnityEvent<int, int>();
    [Tooltip("Invoked once when the mob dies.")]
    public UnityEvent OnDied = new UnityEvent();

    public int Current => currentHealth;
    public int Max => maxHealth;
    public bool IsDead => isDead;

    /// <summary>While true, TakeDamage is ignored.</summary>
    public bool Invulnerable { get; set; }

    protected int currentHealth;
    protected Transform player;
    protected Rigidbody2D rb;
    protected bool isDead;

    private SpriteRenderer[] renderers;
    private Color[] originalColors;   // colours at startup
    private Color[] restColors;       // colours to return to after a flash (original or tinted)
    private Coroutine flashRoutine;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        // Set here (not Start) so health bars reading Current in their Start always see the right value.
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
        AwardRAM();
        OnDied.Invoke();
        OnDeath();
    }

    /// <summary>What happens to the body after death. Default: removed immediately.</summary>
    protected virtual void OnDeath()
    {
        Destroy(gameObject);
    }

    private void AwardXP()
    {
        if (xpReward <= 0) return;

        if (player == null)
        {
            GameObject p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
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

    private void AwardRAM()
    {
        if (ramReward <= 0)
            return;

        if (RAMManager.Instance != null)
        {
            RAMManager.Instance.AddRAM(ramReward);
        }
        else
        {
            Debug.LogWarning($"{name}: RAMManager not found!");
        }
    }
}
