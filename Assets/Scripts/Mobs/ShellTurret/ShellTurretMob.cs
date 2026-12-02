using UnityEngine;

public class ShellTurretMob : MobBase
{
    private enum State { Hidden, PoppingOut, Exposed, Shooting, Retracting }

    [Header("Detection")]
    [SerializeField] private float detectRange = 5f;

    [Header("Shell Timing")]
    [SerializeField] private float shellAnimTime = 0.52f;
    [SerializeField] private float exposedTime = 0.75f;
    [SerializeField] private float hideCooldown = 1.5f;

    [Header("Shooting")]
    [SerializeField] private Bullet bulletPrefab;
    [SerializeField] private float bulletSpeed = 6f;
    [SerializeField, Min(1)] private int shotsPerBurst = 3;
    [SerializeField] private float timeBetweenShots = 0.6f;

    [Header("Turret Audio")]
    [Tooltip("Plays when the shell opens.")]
    [SerializeField] private AudioClip popOutSound;
    [Tooltip("Plays when it hides back in its shell.")]
    [SerializeField] private AudioClip retractSound;
    [Tooltip("Plays on each shot.")]
    [SerializeField] private AudioClip fireSound;

    private Animator anim;
    private SpriteRenderer sr;

    private State state = State.Hidden;
    private float stateTimer;
    private int shotsFired;
    private bool facingLeft;

    public bool InShell => state == State.Hidden;

    protected override void Awake()
    {
        base.Awake();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        rb.bodyType = RigidbodyType2D.Kinematic;
        rb.linearVelocity = Vector2.zero;

        EnterHidden(0f);
    }

    protected override void HandleAI()
    {
        stateTimer -= Time.fixedDeltaTime;

        switch (state)
        {
            case State.Hidden:
                if (stateTimer <= 0f && PlayerInRange()) StartPopOut();
                break;

            case State.PoppingOut:
                FacePlayer();
                if (stateTimer <= 0f)
                {
                    state = State.Exposed;
                    stateTimer = exposedTime;
                }
                break;

            case State.Exposed:
                FacePlayer();
                if (stateTimer <= 0f)
                {
                    state = State.Shooting;
                    shotsFired = 0;
                    stateTimer = 0f;   // first shot this step
                }
                break;

            case State.Shooting:
                FacePlayer();
                if (stateTimer > 0f) break;

                if (shotsFired < shotsPerBurst)
                {
                    StartShot();
                    shotsFired++;
                    // After the last shot, stay exposed a while before closing.
                    stateTimer = shotsFired < shotsPerBurst ? timeBetweenShots : exposedTime;
                }
                else
                {
                    StartRetract();
                }
                break;

            case State.Retracting:
                if (stateTimer <= 0f) EnterHidden(hideCooldown);
                break;
        }
    }

    private void EnterHidden(float cooldown)
    {
        state = State.Hidden;
        stateTimer = cooldown;
        Invulnerable = true;
        if (anim != null) anim.SetBool("IsOut", false);
        SetMoveLoop(false);
    }

    private void StartPopOut()
    {
        state = State.PoppingOut;
        stateTimer = shellAnimTime;
        Invulnerable = false;   // exposed from the moment the shell opens
        FacePlayer();
        if (anim != null) anim.SetBool("IsOut", true);
        PlaySfx(popOutSound);
        SetMoveLoop(true);   // turret: the move loop is its servo / machinery hum while out of the shell
    }

    private void StartRetract()
    {
        state = State.Retracting;
        stateTimer = shellAnimTime;   // still hittable until fully back in
        PlaySfx(retractSound);
        if (anim != null)
        {
            anim.ResetTrigger("Attack");   // never carry a leftover shot into the next pop-out
            anim.SetBool("IsOut", false);
        }
    }

    private void StartShot()
    {
        if (anim != null) anim.SetTrigger("Attack");
        else OnShoot();   // no animator: fire straight away
    }

    public void OnShoot()
    {
        if (isDead || IsStunned || player == null) return;

        if (bulletPrefab == null)
        {
            Debug.LogWarning($"{name}: no Bullet Prefab assigned.");
            return;
        }
        Vector2 spawnPos = BodyCenter();

        Vector2 dir = PlayerCenter() - spawnPos;
        if (dir.sqrMagnitude < 0.0001f) dir = facingLeft ? Vector2.left : Vector2.right;
        dir.Normalize();

        float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
        Bullet bullet = Instantiate(bulletPrefab, spawnPos, Quaternion.Euler(0f, 0f, angle));
        bullet.Launch(dir, bulletSpeed, damage, gameObject);
        PlaySfx(fireSound);
    }


    private bool PlayerInRange()
    {
        return (PlayerCenter() - BodyCenter()).sqrMagnitude <= detectRange * detectRange;
    }

    private void FacePlayer()
    {
        float xDir = PlayerCenter().x - BodyCenter().x;
        if (Mathf.Abs(xDir) > 0.01f) facingLeft = xDir < 0f;

        if (sr != null) sr.flipX = facingLeft;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(BodyCenter(), detectRange);
    }

    // for getting stunned skill
    protected override void OnStunStarted()
{
    SetMoveLoop(false);
}

protected override void OnStunEnded()
{
    // Shell state timer resumes automatically.
}

    protected override void OnKnockbackStarted()
{
    state = State.Hidden;
    stateTimer = hideCooldown;
    shotsFired = 0;

    Invulnerable = true;

    SetMoveLoop(false);

    if (anim != null)
    {
        anim.ResetTrigger("Attack");
        anim.SetBool("IsOut", false);
    }
}

}
