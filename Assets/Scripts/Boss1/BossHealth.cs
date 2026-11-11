
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Boss health and damage system.
/// Implements IDamageable so bullets can damage the boss.
/// Awards XP to the player when the boss dies.
/// </summary>
public class BossHealth : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 100;

    [Header("Experience Reward")]
    [SerializeField, Min(0)] private int xpReward = 10;

    [Header("Hit Feedback")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private Color hitFlashColor = Color.red;
    [SerializeField] private float flashDuration = 0.08f;

    [Header("Events")]
    [Tooltip("Invoked with (current health, max health) after every hit.")]
    public UnityEvent<int, int> OnHealthChanged = new UnityEvent<int, int>();

    public UnityEvent OnDied = new UnityEvent();

    public int Current { get; private set; }
    public int Max => maxHealth;
    public bool IsDead => Current <= 0;

    /// <summary>
    /// Set true to make the boss immune to damage.
    /// </summary>
    public bool Invulnerable { get; set; }

    private Color defaultColor = Color.white;
    private Color originalColor = Color.white;
    private Coroutine flashRoutine;

    private bool xpAwarded = false;

    private void Awake()
    {
        Current = maxHealth;

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }

        if (spriteRenderer != null)
        {
            defaultColor = spriteRenderer.color;
            originalColor = defaultColor;
        }
    }

    /// <summary>
    /// Called when the boss takes damage.
    /// </summary>
    public void TakeDamage(int amount)
    {
        if (IsDead || Invulnerable || amount <= 0)
            return;

        Current = Mathf.Max(0, Current - amount);

        OnHealthChanged.Invoke(Current, maxHealth);

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
        }

        flashRoutine = StartCoroutine(Flash());

        if (IsDead)
        {
            AwardXP();
            OnDied.Invoke();
        }
    }

    /// <summary>
    /// Finds the player and awards XP once.
    /// </summary>
    private void AwardXP()
    {
        if (xpAwarded)
            return;

        GameObject player =
            GameObject.FindGameObjectWithTag("Player");

        if (player == null)
        {
            Debug.LogWarning(
                "[BossHealth] Player not found!"
            );
            return;
        }

        // Search the tagged GameObject first.
        PlayerExperience experience =
            player.GetComponent<PlayerExperience>();

        // Search parent GameObjects.
        if (experience == null)
        {
            experience =
                player.GetComponentInParent<PlayerExperience>();
        }

        // Search child GameObjects.
        if (experience == null)
        {
            experience =
                player.GetComponentInChildren<PlayerExperience>();
        }

        if (experience == null)
        {
            Debug.LogWarning(
                $"[BossHealth] PlayerExperience not found " +
                $"on {player.name} or its parent/child objects!"
            );
            return;
        }

        xpAwarded = true;

        experience.AddXP(xpReward);

        Debug.Log(
            $"[BossHealth] Boss defeated! " +
            $"Awarded {xpReward} XP."
        );
    }

    /// <summary>
    /// Changes the boss sprite tint.
    /// </summary>
    public void SetTint(Color tint)
    {
        originalColor = tint;

        if (flashRoutine == null && spriteRenderer != null)
        {
            spriteRenderer.color = tint;
        }
    }

    /// <summary>
    /// Restores the original sprite colour.
    /// </summary>
    public void ClearTint()
    {
        SetTint(defaultColor);
    }

    /// <summary>
    /// Briefly flashes red when taking damage.
    /// </summary>
    private IEnumerator Flash()
    {
        if (spriteRenderer == null)
        {
            flashRoutine = null;
            yield break;
        }

        spriteRenderer.color = hitFlashColor;

        yield return new WaitForSeconds(flashDuration);

        if (spriteRenderer != null)
        {
            spriteRenderer.color = originalColor;
        }

        flashRoutine = null;
    }
}
