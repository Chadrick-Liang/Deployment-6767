using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Extra punch for Boss 1's sword swing (the red arc itself is in the Slash animation frames):
/// a quick red light flash over the arc and sparks where the blade scrapes the floor.
/// Spawned by DashAttack's Swing feedback; it detaches from the boss but keeps following it.
/// Offsets are for the boss facing right and are mirrored when it faces left.
/// </summary>
public class SlashGlowFx : MonoBehaviour
{
    [SerializeField] private Light2D glow;
    [SerializeField] private Color glowColor = new Color(1f, 0.12f, 0.1f, 1f);
    [SerializeField] private float glowPeak = 3.5f;
    [Tooltip("Seconds the flash lasts.")]
    [SerializeField, Min(0.05f)] private float glowTime = 0.3f;
    [SerializeField] private Vector2 glowOffset = new Vector2(1.3f, 0.4f);

    [Header("Sparks")]
    [Tooltip("Where the blade hits the floor, from the boss' pivot (facing right).")]
    [SerializeField] private Vector2 sparkOffset = new Vector2(1.2f, -1.1f);
    [Tooltip("When the blade hits the floor in the Slash animation.")]
    [SerializeField, Min(0f)] private float sparkDelay = 0.07f;
    [SerializeField] private int sparkCount = 35;
    [Tooltip("A few sparks along the arc as the swing starts.")]
    [SerializeField] private int arcSparkCount = 12;
    [Tooltip("Soft glow texture for the sparks (the enemy bullet's BulletGlow).")]
    [SerializeField] private Texture2D sparkGlowTexture;
    [SerializeField] private Color sparkHot = new Color(1f, 0.55f, 0.35f, 1f);
    [SerializeField] private Color sparkCool = new Color(1f, 0.2f, 0.12f, 1f);
    [SerializeField, Min(0.1f)] private float lifetime = 0.8f;

    private Transform follow;
    private float facing = 1f;
    private ParticleSystem sparks;

    private void Awake()
    {
        BossController boss = GetComponentInParent<BossController>();
        follow = boss != null ? boss.transform : transform.parent;
        if (boss != null && !boss.FacingRight) facing = -1f;

        transform.SetParent(null, true);
        transform.localScale = Vector3.one;
        transform.rotation = Quaternion.identity;

        sparks = ParticleFactory.GlowOrbs(transform, sparkGlowTexture, sparkHot, sparkCool, "Enemies", 12);
        if (glow != null) { glow.color = glowColor; glow.intensity = 0f; }
        StartCoroutine(Run());
    }

    private IEnumerator Run()
    {
        bool groundSparks = false;
        ParticleFactory.EmitAt(sparks, Offset(glowOffset), arcSparkCount);

        for (float t = 0f; t < lifetime; t += Time.deltaTime)
        {
            if (follow != null) transform.position = follow.position;
            if (glow != null)
            {
                glow.transform.position = Offset(glowOffset);
                float k = t / glowTime;
                glow.intensity = k >= 1f ? 0f : glowPeak * (k < 0.2f ? k / 0.2f : 1f - (k - 0.2f) / 0.8f);
            }
            if (!groundSparks && t >= sparkDelay)
            {
                groundSparks = true;
                ParticleFactory.EmitAt(sparks, Offset(sparkOffset), sparkCount);
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    private Vector2 Offset(Vector2 o) => (Vector2)transform.position + new Vector2(o.x * facing, o.y);
}
