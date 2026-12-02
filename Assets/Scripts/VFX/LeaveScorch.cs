using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Leaves a dark scorch mark on the floor under this object. The mark stays while the object exists,
/// lingers for a moment after it's gone, then fades away.
/// </summary>
public class LeaveScorch : MonoBehaviour
{
    [Tooltip("Optional sprite. Empty = a soft generated blob.")]
    [SerializeField] private Sprite sprite;
    [SerializeField] private Vector2 size = new Vector2(1.5f, 0.9f);
    [SerializeField] private Vector2 offset = new Vector2(0f, -0.35f);
    [SerializeField] private Color color = new Color(0.04f, 0.025f, 0.02f, 0.8f);
    [Tooltip("Random size variation (fraction).")]
    [Range(0f, 0.5f)] [SerializeField] private float sizeVariation = 0.15f;
    [SerializeField, Min(0f)] private float lingerTime = 3f;
    [SerializeField, Min(0.05f)] private float fadeTime = 2f;
    [SerializeField] private string sortingLayer = "Default";
    [Tooltip("Above the floor tilemap (0) and walls (1).")]
    [SerializeField] private int sortingOrder = 2;

    [Header("Embers")]
    [Tooltip("Glowing centre that cools down after the fire is gone. Needs an unlit sprite material (Sprite-Unlit-Default). Empty = no embers.")]
    [SerializeField] private Material emberMaterial;
    [SerializeField] private Color emberColor = new Color(1f, 0.35f, 0.08f, 0.55f);
    [Range(0.1f, 1f)] [SerializeField] private float emberSize = 0.55f;
    [SerializeField, Min(0.05f)] private float emberCoolTime = 1.5f;

    [Header("Audio")]
    [Tooltip("Optional sizzle when the mark appears.")]
    [SerializeField] private AudioClip sizzleSound;
    [SerializeField] private AudioMixerGroup output;

    private void Start()
    {
        var go = new GameObject("Scorch");
        go.transform.position = transform.position + (Vector3)offset;
        float v = 1f + Random.Range(-sizeVariation, sizeVariation);
        go.transform.localScale = new Vector3(size.x * v, size.y * v, 1f);

        var sr = go.AddComponent<SpriteRenderer>();   // default 2D material is lit, so it stays dark
        sr.sprite = sprite != null ? sprite : ProceduralSprites.SoftCircle;
        sr.color = color;
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;

        SpriteRenderer ember = null;
        if (emberMaterial != null)
        {
            var e = new GameObject("Embers");
            e.transform.SetParent(go.transform, false);
            e.transform.localScale = Vector3.one * emberSize;
            ember = e.AddComponent<SpriteRenderer>();
            ember.sprite = ProceduralSprites.SoftCircle;
            ember.sharedMaterial = emberMaterial;
            ember.color = emberColor;
            ember.sortingLayerName = sortingLayer;
            ember.sortingOrder = sortingOrder + 1;
        }

        go.AddComponent<ScorchFade>().Init(gameObject, lingerTime, fadeTime, ember, emberCoolTime);
        SfxPlayer.Play(sizzleSound, transform.position, output, 0.1f);
    }
}

/// <summary>Runtime helper for LeaveScorch: waits for its source to disappear, then fades and removes itself.</summary>
public class ScorchFade : MonoBehaviour
{
    private GameObject source;
    private float linger, fade, timer;
    private SpriteRenderer sr, ember;
    private float startAlpha, emberAlpha, emberCool;

    public void Init(GameObject src, float lingerTime, float fadeTime, SpriteRenderer emberSprite = null, float emberCoolTime = 1f)
    {
        source = src;
        linger = lingerTime;
        fade = fadeTime;
        sr = GetComponent<SpriteRenderer>();
        startAlpha = sr.color.a;
        ember = emberSprite;
        emberCool = emberCoolTime;
        if (ember != null) emberAlpha = ember.color.a;
    }

    private void Update()
    {
        if (source != null) return;
        timer += Time.deltaTime;

        if (ember != null)
        {
            float e = Mathf.Clamp01(timer / emberCool);
            Color ec = ember.color;
            ec.a = emberAlpha * (1f - e) * (0.85f + 0.15f * Mathf.Sin(Time.time * 12f + transform.position.x));
            ember.color = ec;
            if (e >= 1f) { Destroy(ember.gameObject); ember = null; }
        }

        if (timer < linger) return;

        float k = Mathf.Clamp01((timer - linger) / fade);
        Color c = sr.color;
        c.a = startAlpha * (1f - k);
        sr.color = c;
        if (k >= 1f) Destroy(gameObject);
    }
}
