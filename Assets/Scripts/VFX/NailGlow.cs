using System.Collections.Generic;
using UnityEngine;

public enum GlowBlend
{
    /// <summary>Lerp RGB toward the layer colour by strength (alpha kept).</summary>
    Tint,
    /// <summary>Multiply RGB by the layer colour, scaled by strength (alpha kept).</summary>
    Multiply,
    /// <summary>Lerp RGBA toward the layer colour by strength (alpha included).</summary>
    Override,
    /// <summary>Lerp RGB toward white by strength (hue kept, paler/brighter); alpha raised to at least the layer's alpha.</summary>
    Brighten
}

/// <summary>
/// Owns the colour of a bullet's glow sprite. Skills never write the colour directly:
/// each one sets its own named layer, and layers are blended over the prefab's base
/// glow colour in ascending 'order'. So effects stack (e.g. multi-nail tint, then the
/// ricochet shift on top), and new skills just add another layer.
/// </summary>
[DisallowMultipleComponent]
public class NailGlow : MonoBehaviour
{
    [Tooltip("The glow sprite. If empty, uses a child named \"Glow\".")]
    [SerializeField] private SpriteRenderer glowRenderer;

    private struct Layer
    {
        public string id;
        public Color color;
        public float strength;
        public int order;
        public GlowBlend blend;
        public int sequence; // tie-break: earlier SetLayer wins position
    }

    private readonly List<Layer> layers = new List<Layer>();
    private Color baseColor = Color.white;
    private int nextSequence;
    private bool initialised;

    public Color BaseColor => baseColor;
    public Color CurrentColor { get; private set; }

    /// <summary>Raised whenever the stacked glow colour changes (for effects that follow it, e.g. trails).</summary>
    public event System.Action<Color> Changed;

    // Size pulse ("pop"), shared by any skill that wants a moment of emphasis.
    private Vector3 baseScale = Vector3.one;
    private float pulsePeak = 1f;
    private float pulseDuration;
    private float pulseAge;
    private bool pulsing;

    private void Awake()
    {
        Init();
    }

    private void Init()
    {
        if (initialised) return;
        initialised = true;

        if (glowRenderer == null)
        {
            Transform child = transform.Find("Glow");
            if (child != null) glowRenderer = child.GetComponent<SpriteRenderer>();
        }

        if (glowRenderer != null)
        {
            baseColor = glowRenderer.color;
            baseScale = glowRenderer.transform.localScale;
        }

        CurrentColor = baseColor;
    }

    /// <summary>
    /// Briefly scale the glow up to 'peakScale' times its size, then ease back over 'duration'.
    /// A new pulse replaces a running one (the bigger peak wins if one is still near its start).
    /// </summary>
    public void Pulse(float peakScale, float duration)
    {
        Init();
        if (glowRenderer == null || duration <= 0f) return;

        float currentPeak = pulsing ? Mathf.Lerp(pulsePeak, 1f, pulseAge / pulseDuration) : 1f;
        pulsePeak = Mathf.Max(peakScale, currentPeak);
        pulseDuration = duration;
        pulseAge = 0f;
        pulsing = true;
        ApplyPulse();
    }

    private void Update()
    {
        if (!pulsing) return;
        pulseAge += Time.deltaTime;
        ApplyPulse();
    }

    private void ApplyPulse()
    {
        float t = Mathf.Clamp01(pulseAge / pulseDuration);
        float ease = 1f - (1f - t) * (1f - t) * (1f - t); // snaps out fast, settles slowly
        glowRenderer.transform.localScale = baseScale * Mathf.Lerp(pulsePeak, 1f, ease);
        if (t >= 1f) pulsing = false;
    }

    /// <summary>Add or replace a named glow layer. Lower order is applied first.</summary>
    public void SetLayer(string id, Color color, float strength = 1f, int order = 0,
        GlowBlend blend = GlowBlend.Tint)
    {
        Init();

        int index = layers.FindIndex(l => l.id == id);
        Layer layer = new Layer
        {
            id = id,
            color = color,
            strength = Mathf.Clamp01(strength),
            order = order,
            blend = blend,
            sequence = index >= 0 ? layers[index].sequence : nextSequence++
        };

        if (index >= 0) layers[index] = layer;
        else layers.Add(layer);

        Refresh();
    }

    public void ClearLayer(string id)
    {
        if (layers.RemoveAll(l => l.id == id) > 0)
            Refresh();
    }

    public bool HasLayer(string id) => layers.Exists(l => l.id == id);

    private void Refresh()
    {
        layers.Sort((a, b) => a.order != b.order
            ? a.order.CompareTo(b.order)
            : a.sequence.CompareTo(b.sequence));

        Color c = baseColor;
        foreach (Layer l in layers)
        {
            switch (l.blend)
            {
                case GlowBlend.Tint:
                {
                    float a = c.a;
                    c = Color.Lerp(c, l.color, l.strength);
                    c.a = a;
                    break;
                }
                case GlowBlend.Multiply:
                {
                    Color m = Color.Lerp(Color.white, l.color, l.strength);
                    c = new Color(c.r * m.r, c.g * m.g, c.b * m.b, c.a);
                    break;
                }
                case GlowBlend.Override:
                    c = Color.Lerp(c, l.color, l.strength);
                    break;
                case GlowBlend.Brighten:
                {
                    float a = Mathf.Max(c.a, l.color.a);
                    c = Color.Lerp(c, Color.white, l.strength);
                    c.a = a;
                    break;
                }
            }
        }

        CurrentColor = c;
        if (glowRenderer != null)
            glowRenderer.color = c;
        Changed?.Invoke(c);
    }
}
