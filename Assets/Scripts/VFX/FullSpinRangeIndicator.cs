using UnityEngine;

/// <summary>
/// Light blue glowing circle on the ground showing the Wrench Full Spin's hit radius while it spins.
/// WeaponAttackController calls Show(radius) when the spin starts, Pulse() on the impact frame and Hide()
/// when it ends. Added to the Weapon at runtime if it isn't there; add it yourself to tweak the look.
/// Built from ProceduralSprites, unlit so dark rooms don't dim it.
/// </summary>
public class FullSpinRangeIndicator : MonoBehaviour
{
    [Header("Look")]
    [SerializeField] private Color glowColor = new Color(0.45f, 0.85f, 1f, 0.55f);
    [Tooltip("Crisp line exactly on the hit radius.")]
    [SerializeField] private Color edgeColor = new Color(0.7f, 0.95f, 1f, 0.9f);
    [Tooltip("Faint fill inside the circle.")]
    [SerializeField] private Color fillColor = new Color(0.45f, 0.85f, 1f, 0.12f);
    [Tooltip("Sorting order (Default layer). Above the floor, below the player's body.")]
    [SerializeField] private int sortingOrder = 2;

    [Header("Animation")]
    [SerializeField, Min(0f)] private float fadeInTime = 0.08f;
    [SerializeField, Min(0f)] private float fadeOutTime = 0.25f;
    [Tooltip("Starts this fraction of the radius and grows out to the full radius as it fades in.")]
    [SerializeField, Range(0.3f, 1f)] private float startScale = 0.7f;
    [Tooltip("Flash on the impact frame: brightness boost and a little outward pop.")]
    [SerializeField, Min(0f)] private float pulseBrightness = 1.8f;
    [SerializeField, Min(1f)] private float pulseScale = 1.08f;
    [SerializeField, Min(0.01f)] private float pulseTime = 0.18f;
    [Tooltip("Gentle shimmer while spinning. 0 = off.")]
    [SerializeField, Range(0f, 0.5f)] private float shimmer = 0.15f;

    private Transform followTarget;
    private GameObject root;
    private SpriteRenderer glow, edge, fill;

    private float radius = 1f;
    private float visibility;          // 0..1
    private bool showing;
    private float pulseTimer = -1f;
    private float growTimer;

    /// <summary>The circle is centred on this (the player root: Full Spin hits are measured from there).</summary>
    public void SetFollowTarget(Transform target) => followTarget = target;

    public void Show(float hitRadius)
    {
        Build();
        radius = Mathf.Max(0.05f, hitRadius);
        showing = true;
        growTimer = 0f;
        pulseTimer = -1f;
        if (visibility <= 0f) visibility = 0.001f;
        root.SetActive(true);
        Apply();
    }

    public void Pulse()
    {
        if (!showing) return;
        pulseTimer = 0f;
    }

    public void Hide()
    {
        showing = false;
    }

    private void Build()
    {
        if (root != null) return;

        // Not parented to the player, so sprite flipping / scaling never distorts the circle.
        root = new GameObject("Full Spin Range");
        fill = NewLayer("Fill", ProceduralSprites.SoftCircle, sortingOrder - 1);
        glow = NewLayer("Glow", ProceduralSprites.Ring, sortingOrder);
        edge = NewLayer("Edge", ProceduralSprites.ThinRing, sortingOrder);
        root.SetActive(false);
    }

    private SpriteRenderer NewLayer(string name, Sprite sprite, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        if (Telegraph.UnlitMaterial != null) sr.sharedMaterial = Telegraph.UnlitMaterial;
        return sr;
    }

    private void LateUpdate()
    {
        if (root == null || !root.activeSelf) return;

        float dt = Time.deltaTime;

        if (showing)
            visibility = fadeInTime <= 0f ? 1f : Mathf.MoveTowards(visibility, 1f, dt / fadeInTime);
        else
            visibility = fadeOutTime <= 0f ? 0f : Mathf.MoveTowards(visibility, 0f, dt / fadeOutTime);

        growTimer += dt;
        if (pulseTimer >= 0f)
        {
            pulseTimer += dt;
            if (pulseTimer >= pulseTime) pulseTimer = -1f;
        }

        if (visibility <= 0f && !showing)
        {
            root.SetActive(false);
            return;
        }

        Apply();
    }

    private void Apply()
    {
        if (followTarget != null)
            root.transform.position = followTarget.position;

        // Grow from startScale to full size while fading in.
        float grow = fadeInTime <= 0f ? 1f : Mathf.Clamp01(growTimer / fadeInTime);
        float scale = Mathf.Lerp(startScale, 1f, 1f - (1f - grow) * (1f - grow));

        float brightness = 1f;
        if (pulseTimer >= 0f)
        {
            float p = 1f - Mathf.Clamp01(pulseTimer / pulseTime);   // 1 -> 0
            brightness += (pulseBrightness - 1f) * p;
            scale *= Mathf.Lerp(1f, pulseScale, p);
        }

        if (shimmer > 0f && showing)
            brightness *= 1f + Mathf.Sin(Time.time * 18f) * shimmer * 0.5f;

        float r = radius * scale;

        // Sprites are 1 unit wide. Edge (ThinRing) line sits at 0.985 of its half-width,
        // Glow (Ring) peaks at 0.88, Fill (SoftCircle) fades out to the edge.
        edge.transform.localScale = Vector3.one * (r / (0.5f * 0.985f));
        glow.transform.localScale = Vector3.one * (r / (0.5f * 0.88f));
        fill.transform.localScale = Vector3.one * (r * 2f);

        SetColor(glow, glowColor, brightness);
        SetColor(edge, edgeColor, brightness);
        SetColor(fill, fillColor, brightness);
    }

    private void SetColor(SpriteRenderer sr, Color c, float brightness)
    {
        Color o = c;
        o.a = Mathf.Clamp01(c.a * visibility * brightness);
        sr.color = o;
    }

    private void OnDisable()
    {
        showing = false;
        visibility = 0f;
        if (root != null) root.SetActive(false);
    }

    private void OnDestroy()
    {
        if (root != null) Destroy(root);
    }
}
