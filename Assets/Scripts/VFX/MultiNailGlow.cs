using UnityEngine;

/// <summary>
/// Multi-Nail Shot: gives each nail in a volley its own glow colour.
/// Nail 0 keeps the prefab's default glow (yellow); nail 1 uses nailColors[0],
/// nail 2 uses nailColors[1], and so on (wrapping if the volley is larger).
/// Does nothing for single-nail shots.
/// </summary>
[RequireComponent(typeof(Bullet))]
[RequireComponent(typeof(NailGlow))]
public class MultiNailGlow : MonoBehaviour
{
    public const string LayerId = "multiNail";

    [Tooltip("Colours for the extra nails. The first nail always keeps the default glow.")]
    [SerializeField] private Color[] nailColors =
    {
        new Color(0.3f, 0.6f, 1f),    // blue
        new Color(1f, 0.35f, 0.75f),  // pink
        new Color(0.4f, 1f, 0.4f),    // green
    };

    [Tooltip("1 = the extra nails take their colour fully; lower blends it with the default glow.")]
    [SerializeField, Range(0f, 1f)] private float strength = 1f;

    [Tooltip("Layer order. Lower is applied first (underneath). Ricochet darkening uses 100.")]
    [SerializeField] private int order = 0;

    // Start runs after RangedWeaponData has called SetVolley/Launch on the new bullet.
    private void Start()
    {
        Bullet bullet = GetComponent<Bullet>();
        if (bullet.VolleyCount <= 1 || bullet.VolleyIndex == 0 ||
            nailColors == null || nailColors.Length == 0)
            return;

        Color c = nailColors[(bullet.VolleyIndex - 1) % nailColors.Length];
        GetComponent<NailGlow>().SetLayer(LayerId, c, strength, order, GlowBlend.Tint);
    }
}
