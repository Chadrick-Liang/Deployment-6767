using System.Collections;
using UnityEngine;

/// <summary>
/// Attack 4 (phase 2): charge up, then fire homing projectiles that follow the player for a few seconds.
/// The projectile behaviour itself lives in HomingProjectile.cs.
///
/// Sequence:  charge-up (circle fills)  ->  projectiles fire outward in a ring, one after another  ->  recovery
/// </summary>
public class HomingAttack : BossAttack
{
    [Header("Charge-up")]
    [SerializeField] private float chargeTime = 1.2f;
    [Tooltip("Size of the charge-up circle around the boss.")]
    [SerializeField] private float chargeRadius = 1.5f;
    [SerializeField] private Color chargeColor = new Color(1f, 0.55f, 0.1f, 0.6f);
    [Tooltip("Show the charge-up as a white ring that closes in (same style as the artillery strike) instead of a filling disc.")]
    [SerializeField] private bool useRingWarning = true;
    [SerializeField] private Color ringColor = Color.white;

    [Header("Projectiles")]
    [Tooltip("Optional prefab with a HomingProjectile on it. If empty, a plain orb is created in code.")]
    [SerializeField] private GameObject projectilePrefab;
    [SerializeField] private int projectileCount = 4;
    [Tooltip("Delay between each projectile.")]
    [SerializeField] private float shotInterval = 0.15f;
    [Tooltip("How far from the boss' centre the projectiles appear.")]
    [SerializeField] private float spawnOffset = 1f;
    [SerializeField] private float projectileSpeed = 6f;
    [Tooltip("Degrees per second. Lower = wider turns = easier to dodge.")]
    [SerializeField] private float turnRate = 120f;
    [Tooltip("Seconds each projectile keeps homing before it disappears.")]
    [SerializeField] private float projectileLifetime = 5f;
    [SerializeField] private int damage = 1;
    [SerializeField] private float recoveryTime = 1.2f;

    [Header("Fallback Projectile (used only when no prefab is assigned)")]
    [SerializeField] private Color fallbackColor = new Color(1f, 0.5f, 0.1f, 1f);
    [SerializeField] private float fallbackSize = 0.5f;

    [Header("Visuals / Animation (per stage)")]
    [Tooltip("While the circle fills (the charging-up animation).")]
    [SerializeField] private AttackFeedback chargeFeedback = new AttackFeedback { animatorTrigger = "BarrageCharge" };
    [Tooltip("When the projectiles are released (e.g. muzzle flash / release animation).")]
    [SerializeField] private AttackFeedback fireFeedback = new AttackFeedback { animatorTrigger = "BarrageFire" };

    [Header("Projectile Audio")]
    [Tooltip("Plays as each projectile launches.")]
    [SerializeField] private AudioClip projectileLaunchSound;
    [Tooltip("Loop on each projectile while it flies (tracking hum).")]
    [SerializeField] private AudioClip projectileLoopSound;
    [Tooltip("Plays when a projectile hits the player or a wall.")]
    [SerializeField] private AudioClip projectileHitSound;

    protected override void Reset()
    {
        base.Reset();
        availableFromPhase = 2;
    }

    protected override void Awake()
    {
        base.Awake();
        InitFeedbacks(chargeFeedback, fireFeedback);
    }

    public override IEnumerator Execute()
    {
        // ---- 1. Charge-up: a circle around the boss fills ----
        Boss.Stop();
        Boss.FacePlayer();
        chargeFeedback.Play(Boss, Boss.Position, Boss.transform);

        if (useRingWarning)
        {
            ring = TargetReticle.Spawn(Boss.Position, chargeRadius, null, ringColor);
            for (float t = 0f; t < chargeTime; t += Time.deltaTime)
            {
                ring.transform.position = Boss.Position;   // stays on the boss
                ring.SetProgress(t / chargeTime, true);
                yield return null;
            }
            Destroy(ring.gameObject);
            ring = null;
        }
        else
        {
            Telegraph charge = SpawnFillTelegraph(Boss.Position, chargeRadius, chargeColor, Boss.transform);
            yield return FillTelegraph(charge, chargeTime);
            CloseTelegraph();
        }
        chargeFeedback.Stop();

        // ---- 2. Fire: projectiles leave in a ring (random starting angle), then curve toward the player ----
        fireFeedback.Play(Boss, Boss.Position, Boss.transform);

        float startAngle = Random.Range(0f, 360f);
        for (int i = 0; i < projectileCount; i++)
        {
            float angle = (startAngle + 360f * i / projectileCount) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

            SpawnProjectile(Boss.Position + dir * spawnOffset, dir);
            yield return new WaitForSeconds(shotInterval);
        }

        // ---- 3. Recovery ----
        yield return new WaitForSeconds(recoveryTime);
        fireFeedback.Stop();
    }

    // Creates one projectile (from the prefab, or a plain orb) and launches it.
    private void SpawnProjectile(Vector2 position, Vector2 direction)
    {
        GameObject go = projectilePrefab != null
            ? Instantiate(projectilePrefab, position, Quaternion.identity)
            : CreateFallbackProjectile(position);

        HomingProjectile projectile = go.GetComponent<HomingProjectile>();
        if (projectile == null)
        {
            Debug.LogError("HomingAttack: the projectile prefab needs a HomingProjectile component.", this);
            Destroy(go);
            return;
        }

        projectile.Launch(direction, Boss.Player, Boss.gameObject, Boss.DamageLayers,
            projectileSpeed, turnRate, projectileLifetime, damage);
        projectile.SetAudio(projectileLoopSound, projectileHitSound, Boss.AudioOutput);
        Boss.PlaySfx(projectileLaunchSound);
    }

    // Plain orb so the attack works before you have projectile art.
    private GameObject CreateFallbackProjectile(Vector2 position)
    {
        GameObject go = new GameObject("HomingProjectile");
        go.transform.position = position;
        go.transform.localScale = Vector3.one * fallbackSize;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = Telegraph.GetCircleSprite();
        sr.color = fallbackColor;
        if (Telegraph.UnlitMaterial != null) sr.sharedMaterial = Telegraph.UnlitMaterial;   // stays bright in dark rooms
        sr.sortingLayerName = "Enemies";
        sr.sortingOrder = 5;

        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.5f;   // the sprite is 1 unit wide

        go.AddComponent<HomingProjectile>();   // its Rigidbody2D is added automatically
        return go;
    }

    private TargetReticle ring;

    public override void Cancel()
    {
        base.Cancel();
        if (ring != null) { Destroy(ring.gameObject); ring = null; }
        ForceStopFeedbacks(chargeFeedback, fireFeedback);
    }
}
