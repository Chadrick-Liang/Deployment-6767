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

    [Header("Projectiles")]
    [Tooltip("Prefab with a HomingProjectile on it.")]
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

    [Header("Visuals / Animation (per stage)")]
    [Tooltip("While the circle fills (the charging-up animation).")]
    [SerializeField] private AttackFeedback chargeFeedback = new AttackFeedback { animatorTrigger = "BarrageCharge" };
    [Tooltip("When the projectiles are released (e.g. muzzle flash / release animation).")]
    [SerializeField] private AttackFeedback fireFeedback = new AttackFeedback { animatorTrigger = "BarrageFire" };

    [Header("Audio")]
    [Tooltip("The attack's one sound: plays as the charge-up starts (missiles launch after Charge Time) and is cut when the attack ends.")]
    [SerializeField] private AudioClip attackSound;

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
        PlayAttackSound(attackSound);
        chargeFeedback.Play(Boss, Boss.Position, Boss.transform);

        Telegraph charge = SpawnFillTelegraph(Boss.Position, chargeRadius, chargeColor, Boss.transform);
        yield return FillTelegraph(charge, chargeTime);
        CloseTelegraph();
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

    // Creates one projectile from the prefab and launches it.
    private void SpawnProjectile(Vector2 position, Vector2 direction)
    {
        if (projectilePrefab == null)
        {
            Debug.LogError("HomingAttack: assign the Projectile Prefab.", this);
            return;
        }
        GameObject go = Instantiate(projectilePrefab, position, Quaternion.identity);

        HomingProjectile projectile = go.GetComponent<HomingProjectile>();
        if (projectile == null)
        {
            Debug.LogError("HomingAttack: the projectile prefab needs a HomingProjectile component.", this);
            Destroy(go);
            return;
        }

        projectile.Launch(direction, Boss.Player, Boss.gameObject, Boss.DamageLayers,
            projectileSpeed, turnRate, projectileLifetime, damage);
    }

    public override void Cancel()
    {
        base.Cancel();
        ForceStopFeedbacks(chargeFeedback, fireFeedback);
    }
}
