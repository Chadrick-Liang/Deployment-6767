using System.Collections;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Boss health. Implements IDamageable so the existing Bullet script damages it automatically.
/// Put this on the ROOT of the boss (Bullet searches parents for IDamageable).
/// </summary>
public class BossHealth : MonoBehaviour, IDamageable
{
    [Header("Health")]
    [SerializeField] private int maxHealth = 100;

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

    /// <summary>Set true to make the boss immune (phase transition, airborne during the leap...).</summary>
    public bool Invulnerable { get; set; }

    private Color defaultColor = Color.white;   // the sprite's colour at startup
    private Color originalColor = Color.white;  // the colour the sprite returns to after a hit flash
    private Coroutine flashRoutine;

    void Awake()
    {
        Current = maxHealth;

        if (spriteRenderer == null)
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
        {
            defaultColor = spriteRenderer.color;
            originalColor = defaultColor;
        }
    }

    /// <summary>Called by anything that hurts the boss (your Bullet script calls this).</summary>
    public void TakeDamage(int amount)
    {
        if (IsDead || Invulnerable || amount <= 0) return;

        Current = Mathf.Max(0, Current - amount);
        OnHealthChanged.Invoke(Current, maxHealth);

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(Flash());

        if (IsDead)
            OnDied.Invoke();
    }

    /// <summary>Tints the sprite (used by attack stages). Hit flashes still work and return to this tint.</summary>
    public void SetTint(Color tint)
    {
        originalColor = tint;
        if (flashRoutine == null && spriteRenderer != null)
            spriteRenderer.color = tint;
    }

    /// <summary>Removes any attack tint.</summary>
    public void ClearTint()
    {
        SetTint(defaultColor);
    }

    // Briefly turns the sprite red when hit.
    private IEnumerator Flash()
    {
        if (spriteRenderer == null) yield break;

        spriteRenderer.color = hitFlashColor;
        yield return new WaitForSeconds(flashDuration);
        spriteRenderer.color = originalColor;
        flashRoutine = null;
    }
}