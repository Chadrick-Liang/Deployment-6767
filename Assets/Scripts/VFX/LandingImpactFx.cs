using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Heavy landing (Boss 1's leap): a shockwave ring that expands across the floor (flattened for the top-down view),
/// a ring of pixel dust puffs, and a short light pulse. Spawned at the landing point by LeapAttack's Land feedback.
/// </summary>
public class LandingImpactFx : MonoBehaviour
{
    [Tooltip("Match the attack's Landing Radius.")]
    [SerializeField] private float radius = 2.5f;
    [Range(0.2f, 1f)] [SerializeField] private float groundAspect = 0.55f;

    [Header("Shockwave")]
    [Tooltip("Ring sprite, e.g. ShockRing.")]
    [SerializeField] private Sprite ringSprite;
    [SerializeField] private Color ringColor = new Color(1f, 0.75f, 0.45f, 1f);
    [SerializeField, Min(0.05f)] private float ringTime = 0.45f;

    [Header("Dust (pixel sheet)")]
    [Tooltip("Smoke sprite sheet, e.g. FX_Smoke (4x4 frames).")]
    [SerializeField] private Texture2D smokeSheet;
    [SerializeField] private int dustPuffs = 9;
    [SerializeField] private Color dustTint = new Color(0.75f, 0.7f, 0.66f, 0.9f);

    [Header("Light")]
    [SerializeField] private Light2D flashLight;
    [SerializeField] private Color lightColor = new Color(1f, 0.6f, 0.25f, 1f);
    [SerializeField] private float lightPeak = 4f;

    private void Start() => StartCoroutine(Run());

    private IEnumerator Run()
    {
        Vector3 origin = transform.position;
        Material unlit = Telegraph.UnlitMaterial;

        if (smokeSheet != null)
        {
            Sprite[] smoke = SpriteSheet.Grid(smokeSheet, 4, 4, 70f, new Vector2(0.5f, 0.3f));
            for (int i = 0; i < dustPuffs; i++)
            {
                float a = i * Mathf.PI * 2f / dustPuffs + Random.Range(-0.2f, 0.2f);
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * groundAspect);
                SpriteAnimFx.Spawn(smoke, origin + (Vector3)(dir * radius * 0.55f), Random.Range(0.35f, 0.5f), 20f, "Enemies", 6,
                                   unlit, dustTint, dir * 1.6f, 1, 13);
            }
        }

        SpriteRenderer ring = null;
        float ringWorld = 1f;
        if (ringSprite != null)
        {
            var go = new GameObject("Shockwave");
            go.transform.SetParent(transform, false);
            ring = go.AddComponent<SpriteRenderer>();
            ring.sprite = ringSprite;
            if (unlit != null) ring.sharedMaterial = unlit;
            ring.sortingLayerName = "Default";
            ring.sortingOrder = 3;
            ringWorld = Mathf.Max(0.01f, ringSprite.bounds.size.x);
        }

        for (float t = 0f; t < ringTime; t += Time.deltaTime)
        {
            float k = t / ringTime;
            float ease = 1f - (1f - k) * (1f - k);
            if (ring != null)
            {
                float d = Mathf.Lerp(0.3f, radius * 2.4f, ease) / ringWorld;
                ring.transform.localScale = new Vector3(d, d * groundAspect, 1f);
                Color c = ringColor; c.a = ringColor.a * (1f - k);
                ring.color = c;
            }
            if (flashLight != null) { flashLight.color = lightColor; flashLight.intensity = lightPeak * (1f - k); }
            yield return null;
        }
        if (ring != null) Destroy(ring.gameObject);
        if (flashLight != null) flashLight.intensity = 0f;
    }
}
