using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Artillery shell explosion for Boss 1's area strike (orange, top-down):
///   - a white-hot flash,
///   - a flat blast that spreads across the floor (an oval, so it sits on the ground),
///   - a tall fire column that rises from the impact and burns down from yellow-orange to dark,
///   - smaller blasts popping around it,
///   - a thick column of smoke and a strong orange light pulse.
/// No debris, no sparks, no camera shake. Spawned at the impact point by AreaAttack's Impact feedback.
/// </summary>
public class SlamImpactFx : MonoBehaviour
{
    [Tooltip("Match the attack's Radius.")]
    [SerializeField] private float radius = 2.5f;
    [Tooltip("Height / width of the floor blast (top-down).")]
    [Range(0.2f, 1f)] [SerializeField] private float groundAspect = 0.55f;
    [Tooltip("Height of the fire column, as a multiple of the radius.")]
    [SerializeField] private float columnHeight = 2.2f;
    [SerializeField] private Color flashColor = new Color(1f, 0.95f, 0.8f, 1f);
    [SerializeField] private Color fireHot = new Color(1f, 0.7f, 0.25f, 1f);
    [SerializeField] private Color fireCool = new Color(0.55f, 0.18f, 0.04f, 1f);
    [SerializeField, Min(0.05f)] private float flashTime = 0.12f;
    [SerializeField, Min(0.05f)] private float fireTime = 0.8f;
    [SerializeField] private Color smokeColor = new Color(0.32f, 0.28f, 0.26f, 0.85f);
    [SerializeField] private int smokePuffs = 28;
    [Tooltip("Smaller blasts popping around the impact right after it.")]
    [SerializeField] private int secondaryBlasts = 3;
    [SerializeField] private Light2D flashLight;
    [SerializeField] private float lightPeak = 9f;

    private void Start() => StartCoroutine(Run());

    private IEnumerator Run()
    {
        Vector2 origin = transform.position;
        SpriteRenderer ground = NewSprite("GroundBlast", ProceduralSprites.SoftCircle, fireHot, 7);
        SpriteRenderer column = NewSprite("FireColumn", ProceduralSprites.SoftCircle, fireHot, 9);
        SpriteRenderer flash = NewSprite("Flash", ProceduralSprites.SoftCircle, flashColor, 10);

        // Smoke: a thick column rising out of the blast.
        ParticleSystem smoke = ParticleFactory.Steam(transform, smokeColor, "Enemies", 8);
        var main = smoke.main;
        main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3f);
        main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.8f);
        main.gravityModifier = -0.35f;
        var shape = smoke.shape;
        shape.radius = radius * 0.35f;
        shape.arc = 100f;
        shape.rotation = new Vector3(0f, 0f, 40f);   // mostly upward
        StartCoroutine(SmokeBursts(smoke, origin));

        for (int i = 0; i < secondaryBlasts; i++)
        {
            Vector2 o = Random.insideUnitCircle * radius * 0.8f;
            StartCoroutine(Secondary(Random.Range(0.06f, 0.28f), origin + new Vector2(o.x, o.y * groundAspect)));
        }

        float end = Mathf.Max(fireTime, flashTime) + 0.1f;
        for (float t = 0f; t < end; t += Time.deltaTime)
        {
            float f = Mathf.Clamp01(t / flashTime);
            flash.transform.localScale = Vector3.one * radius * Mathf.Lerp(0.6f, 1.6f, f);
            SetAlpha(flash, flashColor.a * (1f - f));

            float k = Mathf.Clamp01(t / fireTime);
            float grow = 1f - (1f - k) * (1f - k) * (1f - k);
            Color fc = Color.Lerp(fireHot, fireCool, k);

            // Floor blast: wide, flat oval.
            float g = radius * 2f * Mathf.Lerp(0.4f, 1.5f, grow);
            ground.transform.localScale = new Vector3(g, g * groundAspect, 1f);
            Color gc = fc; gc.a = 1f - k;
            ground.color = gc;

            // Fire column: tall, rises from the impact point.
            float w = radius * Mathf.Lerp(0.8f, 1.5f, grow) * (1f - 0.35f * k);
            float h = radius * columnHeight * Mathf.Lerp(0.3f, 1.15f, grow);
            column.transform.localScale = new Vector3(w, h, 1f);
            column.transform.position = origin + Vector2.up * h * 0.4f;
            Color cc = Color.Lerp(Color.Lerp(flashColor, fireHot, 0.75f), fireCool, k);
            cc.a = 1f - k * k;
            column.color = cc;

            if (flashLight != null)
            {
                flashLight.color = Color.Lerp(fireHot, fireCool, k);
                flashLight.intensity = lightPeak * (1f - k) * (1f - k);
            }
            yield return null;
        }
        SetAlpha(ground, 0f);
        SetAlpha(column, 0f);
        // AttackFeedback removes the effect after its Effect Duration; the smoke finishes until then.
    }

    private IEnumerator SmokeBursts(ParticleSystem smoke, Vector2 origin)
    {
        // Spread over a moment so it reads as a rolling column, not a single puff.
        int left = smokePuffs;
        for (int i = 0; i < 4 && left > 0; i++)
        {
            int n = Mathf.Min(left, Mathf.CeilToInt(smokePuffs / 4f));
            ParticleFactory.EmitAt(smoke, origin + Vector2.up * radius * 0.3f * i, n);
            left -= n;
            yield return new WaitForSeconds(0.08f);
        }
    }

    // A smaller pop of fire somewhere inside the blast area.
    private IEnumerator Secondary(float delay, Vector2 position)
    {
        yield return new WaitForSeconds(delay);
        SpriteRenderer pop = NewSprite("Pop", ProceduralSprites.SoftCircle, fireHot, 9);
        const float time = 0.4f;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            float s = radius * Mathf.Lerp(0.4f, 1.1f, 1f - (1f - k) * (1f - k));
            pop.transform.localScale = new Vector3(s, s * 1.2f, 1f);
            pop.transform.position = position + Vector2.up * s * 0.35f;
            Color c = Color.Lerp(flashColor, fireCool, k);
            c.a = 1f - k;
            pop.color = c;
            yield return null;
        }
        Destroy(pop.gameObject);
    }

    private SpriteRenderer NewSprite(string name, Sprite sprite, Color color, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        if (Telegraph.UnlitMaterial != null) sr.sharedMaterial = Telegraph.UnlitMaterial;
        sr.sortingLayerName = "Enemies";
        sr.sortingOrder = order;
        return sr;
    }

    private static void SetAlpha(SpriteRenderer sr, float a)
    {
        Color c = sr.color;
        c.a = a;
        sr.color = c;
    }
}
