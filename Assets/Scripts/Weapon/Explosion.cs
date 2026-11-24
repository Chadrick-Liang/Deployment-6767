using System.Collections.Generic;
using UnityEngine;
public class Explosion : MonoBehaviour
{
    [Header("Damage")]
    [SerializeField] private int damage = 10;
    [SerializeField] private float radius = 0.5f;
    // Leave empty to hurt any IDamageable
    [SerializeField] private string targetTag = "Player";
    [SerializeField] private float damageDelay = 0f;

    [Header("Audio")]
    [Tooltip("The blast.")]
    [SerializeField] private AudioClip explosionSound;
    [Tooltip("Optional layer: debris / shrapnel falling after the blast.")]
    [SerializeField] private AudioClip debrisSound;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

    [Header("Size")]
    [SerializeField, Min(0.01f)] private float size = 1f;

    private bool dealtDamage;
    private float damageAt;

    // Damage radius in world units, including the prefab's scale and Size
    public float WorldRadius => radius * Mathf.Abs(transform.lossyScale.x);

    // World radius this prefab would have if spawned with the given size
    public float WorldRadiusAtSize(float spawnSize) => radius * Mathf.Abs(transform.localScale.x) * spawnSize;

    public static Explosion Spawn(Explosion prefab, Vector2 position, int damage, float size = 1f)
    {
        Explosion e = Instantiate(prefab, position, Quaternion.identity);
        e.damage = damage;
        e.size = size;
        e.ApplySize();
        return e;
    }

    private bool sizeApplied;

    private void Awake()
    {
        ApplySize();
    }

    private Vector3 baseScale;

    private void ApplySize()
    {
        if (!sizeApplied)
        {
            baseScale = transform.localScale;
            sizeApplied = true;
        }
        transform.localScale = baseScale * size;
    }

    private void Start()
    {
        SfxPlayer.Play(explosionSound, transform.position, audioOutput, 0.05f);
        SfxPlayer.Play(debrisSound, transform.position, audioOutput, 0.1f);

        damageAt = Time.time + damageDelay;
        if (damageDelay <= 0f) DealDamage();
    }

    private void Update()
    {
        if (!dealtDamage && Time.time >= damageAt) DealDamage();
    }

    public void OnExplosionEnd()
    {
        DealDamage();   // in case damageDelay was longer than the clip
        Destroy(gameObject);
    }

    private void DealDamage()
    {
        if (dealtDamage) return;
        dealtDamage = true;

        // Hit each target once, however many of its colliders are inside the blast.
        HashSet<IDamageable> hit = new HashSet<IDamageable>();
        foreach (Collider2D c in Physics2D.OverlapCircleAll(transform.position, WorldRadius))
        {
            if (!string.IsNullOrEmpty(targetTag) && !c.CompareTag(targetTag) && !c.transform.root.CompareTag(targetTag))
                continue;

            IDamageable target = c.GetComponentInParent<IDamageable>();
            if (target == null || !hit.Add(target)) continue;

            target.TakeDamage(damage);
        }
    }

    private void OnDrawGizmosSelected()
    {
        float r = Application.isPlaying ? WorldRadius : radius * Mathf.Abs(transform.lossyScale.x) * size;
        Gizmos.color = new Color(1f, 0.4f, 0f);
        Gizmos.DrawWireSphere(transform.position, r);
    }
}
