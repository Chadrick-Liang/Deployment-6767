using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Flickering light for fire effects. Put it on a child Light2D of a fire sprite: the light follows
/// the sprite's visibility (fades out with it) and flickers around the Inspector intensity.
/// </summary>
[RequireComponent(typeof(Light2D))]
public class FireGlow : MonoBehaviour
{
    [Tooltip("The fire sprite this light belongs to. Found in the parents if left empty.")]
    [SerializeField] private SpriteRenderer source;
    [SerializeField] private float flickerSpeed = 9f;
    [Range(0f, 1f)] [SerializeField] private float flickerAmount = 0.35f;
    [Tooltip("Seconds to fade in/out when the sprite appears or disappears.")]
    [SerializeField, Min(0.01f)] private float fadeTime = 0.15f;

    private Light2D lightSource;
    private float baseIntensity;
    private float seed;
    private float shown;

    private void Awake()
    {
        lightSource = GetComponent<Light2D>();
        baseIntensity = lightSource.intensity;
        lightSource.intensity = 0f;
        seed = Random.value * 100f;
        if (source == null) source = GetComponentInParent<SpriteRenderer>();
    }

    private void Update()
    {
        float visible = source != null && source.enabled && source.sprite != null ? source.color.a : 0f;
        shown = Mathf.MoveTowards(shown, visible, Time.deltaTime / fadeTime);

        float n = Mathf.PerlinNoise(seed, Time.time * flickerSpeed);
        float flicker = 1f - flickerAmount + flickerAmount * 2f * n;
        lightSource.intensity = baseIntensity * shown * flicker;
    }
}
