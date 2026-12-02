using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Artillery shell explosion for Boss 1's area strike, in pixel art (sharp, like Boss 2's effects):
/// a pixel explosion animation (e.g. FX_HeatExplosion) sitting on the impact point, extra pixel smoke
/// rising from it, and a strong orange light pulse for the glow. No debris, no camera shake.
/// Spawned at the impact point by AreaAttack's Impact feedback.
/// </summary>
public class SlamImpactFx : MonoBehaviour
{
    [Tooltip("Match the attack's Radius.")]
    [SerializeField] private float radius = 2.5f;

    [Header("Explosion (pixel sheet)")]
    [Tooltip("Explosion sprite sheet, e.g. FX_HeatExplosion (4x4 frames).")]
    [SerializeField] private Texture2D explosionSheet;
    [SerializeField] private int columns = 4;
    [SerializeField] private int rows = 4;
    [SerializeField] private float pixelsPerUnit = 40f;
    [Tooltip("Where the ground sits inside each frame (0 = bottom, 1 = top).")]
    [SerializeField] private float groundPivot = 0.2f;
    [Tooltip("Explosion size relative to the attack radius.")]
    [SerializeField] private float sizeMultiplier = 1.15f;
    [SerializeField] private float fps = 20f;

    [Header("Smoke (pixel sheet)")]
    [Tooltip("Smoke sprite sheet, e.g. FX_Smoke (4x4 frames).")]
    [SerializeField] private Texture2D smokeSheet;
    [SerializeField] private int smokePuffs = 3;
    [SerializeField] private Color smokeTint = new Color(0.8f, 0.75f, 0.72f, 0.95f);

    [Header("Light")]
    [SerializeField] private Light2D flashLight;
    [SerializeField] private Color lightColor = new Color(1f, 0.55f, 0.15f, 1f);
    [SerializeField] private float lightPeak = 8f;
    [SerializeField, Min(0.05f)] private float lightTime = 0.6f;

    private void Start() => StartCoroutine(Run());

    private IEnumerator Run()
    {
        Vector3 origin = transform.position;
        Material unlit = Telegraph.UnlitMaterial;

        if (explosionSheet != null)
        {
            Sprite[] frames = SpriteSheet.Grid(explosionSheet, columns, rows, pixelsPerUnit, new Vector2(0.5f, groundPivot));
            float frameWorld = explosionSheet.width / (float)columns / pixelsPerUnit;
            float scale = radius * 2f * sizeMultiplier / Mathf.Max(0.01f, frameWorld * 0.8f);
            SpriteAnimFx.Spawn(frames, origin, scale, fps, "Enemies", 8, unlit, Color.white);
        }

        if (smokeSheet != null)
        {
            Sprite[] smoke = SpriteSheet.Grid(smokeSheet, 4, 4, 70f, new Vector2(0.5f, 0.3f));
            for (int i = 0; i < smokePuffs; i++)
            {
                Vector2 o = new Vector2(Random.Range(-0.6f, 0.6f) * radius, Random.Range(0f, 0.3f) * radius);
                StartCoroutine(Puff(smoke, origin + (Vector3)o, 0.25f + 0.1f * i, unlit));
            }
        }

        for (float t = 0f; t < lightTime; t += Time.deltaTime)
        {
            float k = t / lightTime;
            if (flashLight != null)
            {
                flashLight.color = lightColor;
                flashLight.intensity = lightPeak * (1f - k) * (1f - k);
            }
            yield return null;
        }
        if (flashLight != null) flashLight.intensity = 0f;
    }

    private IEnumerator Puff(Sprite[] smoke, Vector3 pos, float delay, Material mat)
    {
        yield return new WaitForSeconds(delay);
        SpriteAnimFx.Spawn(smoke, pos, Random.Range(0.55f, 0.8f) * radius / 2.5f, 18f, "Enemies", 7, mat, smokeTint, new Vector2(0f, 0.8f));
    }
}
