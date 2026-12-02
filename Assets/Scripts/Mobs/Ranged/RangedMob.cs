using UnityEngine;

public class RangedMob : MobBase
{
    [Header("Range")]
    [SerializeField] private float shootRange = 5f;
    [SerializeField] private float rangeBuffer = 0.5f;

    [Header("Shooting")]
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField] private Transform firePoint;
    [SerializeField] private float bulletSpeed = 6f;
    [SerializeField] private float fireCooldown = 1.5f;
    [SerializeField] private float fireDelay = 0.2f;
    [SerializeField] private float shotDuration = 0.5f;

    [Header("Ranged Audio")]
    [Tooltip("Plays when it starts aiming / charging a shot.")]
    [SerializeField] private AudioClip windupSound;
    [Tooltip("Plays when the bullet is fired.")]
    [SerializeField] private AudioClip fireSound;

    private Animator anim;
    private SpriteRenderer sr;

    private bool inRange;
    private bool facingLeft;
    private float nextFireTime;

    private bool shooting;
    private float shotTimer;
    private bool bulletFired;

    private float firePointX;

    protected override void Awake()
    {
        base.Awake();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        if (firePoint != null) firePointX = Mathf.Abs(firePoint.localPosition.x);
    }

    protected override void HandleAI()
    {
        if (shooting)
        {
            UpdateShot();
            return;
        }

        Vector2 toPlayer = player.position - transform.position;
        float distance = toPlayer.magnitude;

        if (distance <= shootRange) inRange = true;
        else if (distance > shootRange + rangeBuffer) inRange = false;

        if (Mathf.Abs(toPlayer.x) > 0.01f)
            facingLeft = toPlayer.x < 0;
        ApplyFacing();

        if (anim != null) anim.SetBool("IsMoving", !inRange);
        SetMoveLoop(!inRange);

        if (!inRange)
        {
            rb.MovePosition(rb.position + toPlayer.normalized * moveSpeed * Time.fixedDeltaTime);
        }
        else if (Time.time >= nextFireTime)
        {
            StartShot();
        }
    }

    private void StartShot()
    {
        shooting = true;
        shotTimer = 0f;
        bulletFired = false;
        nextFireTime = Time.time + fireCooldown;
        SetMoveLoop(false);
        PlaySfx(windupSound);

        if (anim != null)
        {
            anim.SetBool("IsMoving", false);
            anim.SetTrigger("Attack");
        }
    }

    private void UpdateShot()
    {
        shotTimer += Time.fixedDeltaTime;

        if (!bulletFired && shotTimer >= fireDelay)
        {
            bulletFired = true;
            Fire();
        }

        if (shotTimer >= shotDuration)
            shooting = false;
    }

    private void Fire()
    {
        if (bulletPrefab == null)
        {
            Debug.LogWarning($"{name}: no Bullet Prefab assigned.");
            return;
        }

        Vector2 spawnPos = firePoint != null ? (Vector2)firePoint.position : rb.position;

        // Aim at where the player is right now
        Vector2 dir = (Vector2)player.position - spawnPos;
        if (dir.sqrMagnitude < 0.0001f) dir = facingLeft ? Vector2.left : Vector2.right;
        dir.Normalize();

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Bullet bullet = Instantiate(bulletPrefab, spawnPos, Quaternion.Euler(0f, 0f, angle));
        bullet.Launch(dir, bulletSpeed, damage, gameObject);
        PlaySfx(fireSound);
    }

    private void ApplyFacing()
    {
        if (sr != null) sr.flipX = facingLeft;

        if (firePoint != null)
        {
            Vector3 p = firePoint.localPosition;
            p.x = facingLeft ? -firePointX : firePointX;
            firePoint.localPosition = p;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, shootRange);
        Gizmos.color = new Color(0f, 1f, 1f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, shootRange + rangeBuffer);
    }

    // for getting stunned skill
    protected override void OnStunStarted()
{
    shooting = false;
    shotTimer = 0f;
    bulletFired = false;

    SetMoveLoop(false);

    if (anim != null)
        anim.SetBool("IsMoving", false);
}

protected override void OnStunEnded()
{
    // AI resumes automatically through MobBase.FixedUpdate().
}

    protected override void OnKnockbackStarted()
{
    shooting = false;
    shotTimer = 0f;
    bulletFired = false;

    SetMoveLoop(false);

    if (anim != null)
    {
        anim.SetBool("IsMoving", false);
        anim.ResetTrigger("Attack");
    }
}

}
