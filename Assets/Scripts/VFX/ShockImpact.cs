using UnityEngine;

/// <summary>
/// Simple impact effect spawned where a bullet hits a wall or a solid object:
/// a ring that expands outwards and fades, plus a quick flash at the centre.
/// Destroys itself when done.
/// </summary>
public class ShockImpact : MonoBehaviour
{
    [Header("Timing")]
    [SerializeField, Min(0.05f)] private float duration = 0.25f;
    [Tooltip("Fraction of the duration the centre flash is visible.")]
    [SerializeField, Range(0.05f, 1f)] private float flashPortion = 0.4f;

    [Header("Look")]
    [Tooltip("Matches the bullet's glow colour.")]
    [SerializeField] private Color color = new Color(0.357f, 0.925f, 0.945f, 0.75f);
    [SerializeField] private SpriteRenderer ring;
    [SerializeField] private SpriteRenderer flash;
    [SerializeField, Min(0f)] private float ringStartScale = 0.3f;
    [SerializeField, Min(0f)] private float ringEndScale = 1.6f;
    [SerializeField, Min(0f)] private float flashScale = 1.2f;

    private float age;
    private float sizeMultiplier = 1f;

    /// <summary>Spawns the effect at a hit point. The surface normal is accepted for callers but not needed by a ring.</summary>
    public static ShockImpact Spawn(ShockImpact prefab, Vector2 point, Vector2 surfaceNormal)
    {
        if (prefab == null)
            return null;
        return Instantiate(prefab, point, Quaternion.identity);
    }

    /// <summary>Recolour the effect (e.g. to the bullet's glow). Keeps this effect's own alpha.</summary>
    public void SetColor(Color c)
    {
        color = new Color(c.r, c.g, c.b, color.a);
    }

    /// <summary>Scale the ring and flash size (1 = prefab size). Call right after Spawn.</summary>
    public void SetSizeMultiplier(float multiplier)
    {
        sizeMultiplier = Mathf.Max(0f, multiplier);
    }

    private void Start()
    {
        Apply(0f);
        Destroy(gameObject, duration);
    }

    private void Update()
    {
        age += Time.deltaTime;
        Apply(Mathf.Clamp01(age / duration));
    }

    private void Apply(float t)
    {
        if (ring != null)
        {
            float ease = 1f - (1f - t) * (1f - t); // fast out, slows as it grows
            ring.transform.localScale = Vector3.one * (Mathf.Lerp(ringStartScale, ringEndScale, ease) * sizeMultiplier);
            ring.color = WithAlpha(color, color.a * (1f - t));
        }

        if (flash != null)
        {
            float f = Mathf.Clamp01(t / flashPortion);
            flash.transform.localScale = Vector3.one * (flashScale * sizeMultiplier);
            // Brighter-than-glow pop that fades out quickly.
            Color bright = Color.Lerp(color, Color.white, 0.5f);
            flash.color = WithAlpha(bright, (1f - f) * (1f - f));
        }
    }

    private static Color WithAlpha(Color c, float a)
    {
        c.a = a;
        return c;
    }
}
