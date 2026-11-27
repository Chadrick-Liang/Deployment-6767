using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Brief muzzle flash at the gun's fire point: a glow sprite and a small 2D light that pop on
/// when <see cref="Flash"/> is called and fade out over <see cref="duration"/>.
/// Only one per player, so the light is cheap. Put it on (or under) the FirePoint.
/// </summary>
[DisallowMultipleComponent]
public class MuzzleFlash : MonoBehaviour
{
    public SpriteRenderer flashSprite;
    public Light2D flashLight;

    [Tooltip("Seconds the flash takes to fade out.")]
    public float duration = 0.06f;
    public float lightIntensity = 1.2f;
    [Tooltip("Random size variation per shot (±).")]
    [Range(0f, 0.5f)] public float sizeVariation = 0.2f;

    float timer;
    Vector3 spriteBaseScale;
    Color spriteBaseColor;

    void Awake()
    {
        if (flashSprite != null)
        {
            spriteBaseScale = flashSprite.transform.localScale;
            spriteBaseColor = flashSprite.color;
        }
        SetVisible(false);
    }

    /// <summary>Call once per shot.</summary>
    public void Flash()
    {
        timer = duration;
        if (flashSprite != null)
        {
            flashSprite.transform.localScale = spriteBaseScale * (1f + Random.Range(-sizeVariation, sizeVariation));
            flashSprite.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }
        SetVisible(true);
        Apply(1f);
    }

    void Update()
    {
        if (timer <= 0f) return;
        timer -= Time.deltaTime;
        if (timer <= 0f) { SetVisible(false); return; }
        Apply(timer / duration);
    }

    void Apply(float k)
    {
        if (flashSprite != null)
        {
            Color c = spriteBaseColor;
            c.a *= k;
            flashSprite.color = c;
        }
        if (flashLight != null) flashLight.intensity = lightIntensity * k;
    }

    void SetVisible(bool on)
    {
        if (flashSprite != null) flashSprite.enabled = on;
        if (flashLight != null) flashLight.enabled = on;
    }
}
