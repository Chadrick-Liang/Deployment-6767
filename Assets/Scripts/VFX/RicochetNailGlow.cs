using UnityEngine;

/// <summary>
/// Ricochet Nails: brightens the nail's glow each time it bounces, keeping its hue
/// (yellow -> bright yellow, pink -> bright pink...). It applies on top of whatever
/// colour the layers below produced, so it stacks with Multi-Nail and future glow skills.
/// Bounce 1 uses entry [0], bounce 2 uses [1], and so on (the last entry repeats
/// if a nail bounces more times than there are entries).
/// </summary>
[RequireComponent(typeof(Bullet))]
[RequireComponent(typeof(NailGlow))]
public class RicochetNailGlow : MonoBehaviour
{
    public const string LayerId = "ricochet";

    [Tooltip("How far the glow colour is pushed toward white after the 1st, 2nd, 3rd... bounce (0 = unchanged, 1 = pure white).")]
    [SerializeField, Range(0f, 1f)] private float[] whitenPerBounce = { 0.15f, 0.3f, 0.45f };

    [Tooltip("Glow opacity after the 1st, 2nd, 3rd... bounce. Never lowers the glow below its current opacity.")]
    [SerializeField, Range(0f, 1f)] private float[] glowAlphaPerBounce = { 0.7f, 0.85f, 1f };

    [Header("Pop")]
    [Tooltip("Glow size at the peak of the pop after the 1st, 2nd, 3rd... bounce (1 = no pop).")]
    [SerializeField, Min(1f)] private float[] popScalePerBounce = { 1.8f, 2.1f, 2.4f };
    [Tooltip("Seconds for the glow to shrink back after a pop.")]
    [SerializeField, Min(0.01f)] private float popDuration = 0.12f;

    [Header("Layer")]
    [Tooltip("Layer order. Higher is applied later (on top). Multi-nail uses 0.")]
    [SerializeField] private int order = 100;

    private Bullet bullet;
    private NailGlow glow;

    private void Awake()
    {
        bullet = GetComponent<Bullet>();
        glow = GetComponent<NailGlow>();
    }

    private void OnEnable() => bullet.Bounced += OnBounced;
    private void OnDisable() => bullet.Bounced -= OnBounced;

    private void OnBounced(Bullet b, int bounceCount)
    {
        float whiten = Pick(whitenPerBounce, bounceCount, 0f);
        float alpha = Pick(glowAlphaPerBounce, bounceCount, 0f);
        glow.SetLayer(LayerId, new Color(1f, 1f, 1f, alpha), whiten, order, GlowBlend.Brighten);
        glow.Pulse(Pick(popScalePerBounce, bounceCount, 1f), popDuration);
    }

    private static float Pick(float[] values, int bounceCount, float fallback)
    {
        if (values == null || values.Length == 0) return fallback;
        return values[Mathf.Clamp(bounceCount - 1, 0, values.Length - 1)];
    }
}
