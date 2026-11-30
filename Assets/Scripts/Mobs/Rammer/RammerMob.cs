using UnityEngine;
public class RammerMob : MobBase
{
    private enum State { Roam, Alert, Charge, Recover }

    [Header("Roaming")]
    [SerializeField] private float roamRadius = 3f;
    [SerializeField] private Vector2 roamPause = new Vector2(0.5f, 1.5f);

    [Header("Detection")]
    [SerializeField] private float detectRange = 6f;
    [SerializeField] private float yTolerance = 0.4f;

    [Header("Charge")]
    [SerializeField] private float alertDuration = 0.85f;
    [SerializeField] private float chargeSpeed = 8f;
    [SerializeField] private float chargeDuration = 1.09f;
    [SerializeField] private float recoverTime = 1f;

    [Header("Knockback")]
    [SerializeField] private float knockbackSpeed = 7f;
    [SerializeField] private float knockbackDuration = 0.15f;

    [Header("Rammer Audio")]
    [Tooltip("Wind-up when it spots the player and revs up.")]
    [SerializeField] private AudioClip chargeUpSound;
    [Tooltip("Loop while charging.")]
    [SerializeField] private AudioClip chargeLoopSound;
    [Tooltip("Plays when the charge slams into a wall.")]
    [SerializeField] private AudioClip wallCrashSound;
    [Tooltip("Plays when the charge rams the player.")]
    [SerializeField] private AudioClip ramHitSound;
    [Tooltip("Plays when it stops after a charge (dazed / recovering).")]
    [SerializeField] private AudioClip recoverSound;
    private AudioSource chargeLoop;

    private Animator anim;
    private SpriteRenderer sr;

    private State state = State.Roam;
    private float stateTimer;
    private Vector2 spawnPoint;
    private Vector2 roamTarget;
    private bool hasRoamTarget;
    private bool facingLeft;

    private Vector2 chargeDir;
    private float chargeTimer;
    private Vector2 lastPos;

    // Only active while charging; hits the player once per charge (MeleeHitbox resets on enable).
    private MeleeHitbox ramHitbox;

    protected override void Awake()
    {
        base.Awake();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();

        ramHitbox = CreateContactHitbox();
        ramHitbox.Hit += OnRamHit;
    }

    private void OnRamHit(IDamageable target)
    {
        PlaySfx(ramHitSound);

        // Shove the player along the charge direction, then stop on impact.
        if (target is Component c)
        {
            PlayerMovement pm = c.GetComponentInParent<PlayerMovement>();
            if (pm != null) pm.ApplyKnockback(chargeDir, knockbackSpeed, knockbackDuration);
        }

        EndCharge();
    }

    protected override void Start()
    {
        base.Start();

        spawnPoint = rb.position;
        lastPos = rb.position;
        stateTimer = Random.Range(roamPause.x, roamPause.y);
    }

    protected override void HandleAI()
    {
        switch (state)
        {
            case State.Roam:    Roam();    break;
            case State.Alert:   Alert();   break;
            case State.Charge:  Charge();  break;
            case State.Recover: Recover(); break;
        }

        lastPos = rb.position;
    }

    private void Roam()
    {
        if (PlayerInLine())
        {
            StartAlert();
            return;
        }

        if (!hasRoamTarget)
        {
            SetMoving(false);
            stateTimer -= Time.fixedDeltaTime;
            if (stateTimer <= 0f)
            {
                roamTarget = spawnPoint + Random.insideUnitCircle * roamRadius;
                hasRoamTarget = true;
            }
            return;
        }

        Vector2 toTarget = roamTarget - rb.position;
        float step = moveSpeed * Time.fixedDeltaTime;

        // Arrived, or stuck against a wall: pause, then pick a new point.
        bool arrived = toTarget.magnitude <= step;
        bool stuck = (rb.position - lastPos).magnitude < step * 0.2f && stateTimer < -0.25f;
        if (arrived || stuck)
        {
            hasRoamTarget = false;
            stateTimer = Random.Range(roamPause.x, roamPause.y);
            SetMoving(false);
            return;
        }

        stateTimer -= Time.fixedDeltaTime;   // counts down below 0 while walking, used for the stuck check
        Face(toTarget.x);
        SetMoving(true);
        rb.MovePosition(rb.position + toTarget.normalized * step);
    }

    private void StartAlert()
    {
        state = State.Alert;
        stateTimer = alertDuration;
        hasRoamTarget = false;

        Face(player.position.x - rb.position.x);
        SetMoving(false);
        if (anim != null) anim.SetTrigger("Alert");
        PlaySfx(chargeUpSound);
    }

    private void Alert()
    {
        // Keep turning to face the player during the wind-up.
        Face(player.position.x - rb.position.x);

        stateTimer -= Time.fixedDeltaTime;
        if (stateTimer <= 0f) StartCharge();
    }

    private void StartCharge()
    {
        state = State.Charge;
        chargeDir = facingLeft ? Vector2.left : Vector2.right;   // straight along the Y line
        chargeTimer = 0f;
        lastPos = rb.position;

        ramHitbox.gameObject.SetActive(true);
        if (anim != null) anim.SetBool("IsCharging", true);
        StopLoopSfx(ref chargeLoop);
        chargeLoop = StartLoopSfx(chargeLoopSound);
    }

    private void Charge()
    {
        float step = chargeSpeed * Time.fixedDeltaTime;

        // If we barely moved last step, we hit a wall: stop early.
        if (chargeTimer > 0f && (rb.position - lastPos).magnitude < step * 0.2f)
        {
            PlaySfx(wallCrashSound);
            EndCharge();
            return;
        }

        chargeTimer += Time.fixedDeltaTime;
        rb.MovePosition(rb.position + chargeDir * step);

        if (chargeTimer >= chargeDuration) EndCharge();
    }

    private void EndCharge()
    {
        if (state != State.Charge) return;

        ramHitbox.gameObject.SetActive(false);
        state = State.Recover;
        stateTimer = recoverTime;
        if (anim != null) anim.SetBool("IsCharging", false);
        StopLoopSfx(ref chargeLoop);
        PlaySfx(recoverSound);
    }

    private void Recover()
    {
        SetMoving(false);
        stateTimer -= Time.fixedDeltaTime;
        if (stateTimer <= 0f)
        {
            state = State.Roam;
            stateTimer = Random.Range(roamPause.x, roamPause.y);
        }
    }

    private bool PlayerInLine()
    {
        // Compare body centers, not pivots (the rammer's pivot is at its feet).
        Vector2 toPlayer = PlayerCenter() - ColliderCenter(body, transform);
        return Mathf.Abs(toPlayer.y) <= yTolerance && Mathf.Abs(toPlayer.x) <= detectRange;
    }

    private void Face(float xDir)
    {
        if (Mathf.Abs(xDir) > 0.01f) facingLeft = xDir < 0f;
        if (sr != null) sr.flipX = facingLeft;
    }

    private void SetMoving(bool moving)
    {
        if (anim != null) anim.SetBool("IsMoving", moving);
        SetMoveLoop(moving);
    }

    // ---------------- Gizmos ----------------

    private void OnDrawGizmosSelected()
    {
        Vector3 home = Application.isPlaying ? (Vector3)spawnPoint : transform.position;

        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(home, roamRadius);

        // Detection strip: the player must be inside this box to trigger a charge.
        Gizmos.color = Color.yellow;
        Collider2D c = body != null ? body : GetComponent<Collider2D>();
        Gizmos.DrawWireCube(ColliderCenter(c, transform), new Vector3(detectRange * 2f, yTolerance * 2f, 0f));

        // How far a full charge travels to each side (speed x duration).
        float reach = chargeSpeed * chargeDuration;
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position + Vector3.left * reach,
                        transform.position + Vector3.right * reach);
    }

    // Stun interruption
protected override void OnStunStarted()
{
    InterruptMovement();
}

// Knockback interruption
protected override void OnKnockbackStarted()
{
    InterruptMovement();
}

// Shared interruption logic
private void InterruptMovement()
{
    // Stop the active charge and enter recovery.
    if (state == State.Charge)
    {
        EndCharge();
    }
    else
    {
        state = State.Recover;
        stateTimer = recoverTime;

        if (ramHitbox != null)
            ramHitbox.gameObject.SetActive(false);

        if (anim != null)
            anim.SetBool("IsCharging", false);

        SetMoving(false);
        StopLoopSfx(ref chargeLoop);
    }
}

}
