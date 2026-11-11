using UnityEngine;

/// <summary>
/// Roams around its spawn point. When the player lines up on roughly the same Y,
/// it plays an alert, then charges horizontally at them for a short distance.
/// Animator parameters: Bool "IsMoving", Trigger "Alert", Bool "IsCharging".
/// </summary>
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

    private Animator anim;
    private SpriteRenderer sr;
    private Collider2D body;
    private Collider2D playerBody;

    private State state = State.Roam;
    private float stateTimer;
    private Vector2 spawnPoint;
    private Vector2 roamTarget;
    private bool hasRoamTarget;
    private bool facingLeft;

    private Vector2 chargeDir;
    private float chargeTimer;
    private bool hitThisCharge;
    private Vector2 lastPos;

    protected override void Awake()
    {
        base.Awake();
        anim = GetComponent<Animator>();
        sr = GetComponent<SpriteRenderer>();
        body = GetComponent<Collider2D>();
    }

    protected override void Start()
    {
        base.Start();

        // Use the player's solid (non-trigger) collider to find the middle of their body.
        if (player != null)
            foreach (Collider2D c in player.GetComponentsInChildren<Collider2D>())
                if (!c.isTrigger) { playerBody = c; break; }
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

    // ---------------- States ----------------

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
        hitThisCharge = false;
        lastPos = rb.position;

        if (anim != null) anim.SetBool("IsCharging", true);
    }

    private void Charge()
    {
        float step = chargeSpeed * Time.fixedDeltaTime;

        // If we barely moved last step, we hit a wall: stop early.
        if (chargeTimer > 0f && (rb.position - lastPos).magnitude < step * 0.2f)
        {
            EndCharge();
            return;
        }

        chargeTimer += Time.fixedDeltaTime;
        rb.MovePosition(rb.position + chargeDir * step);

        if (chargeTimer >= chargeDuration) EndCharge();
    }

    private void EndCharge()
    {
        state = State.Recover;
        stateTimer = recoverTime;
        if (anim != null) anim.SetBool("IsCharging", false);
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

    // ---------------- Helpers ----------------

    private bool PlayerInLine()
    {
        // Compare body centers, not pivots (the rammer's pivot is at its feet).
        Vector2 toPlayer = Center(playerBody, player) - Center(body, transform);
        return Mathf.Abs(toPlayer.y) <= yTolerance && Mathf.Abs(toPlayer.x) <= detectRange;
    }

    /// <summary>Middle of a collider, or the transform's position if there's no collider.</summary>
    private static Vector2 Center(Collider2D col, Transform fallback)
    {
        return col != null ? (Vector2)col.bounds.center : (Vector2)fallback.position;
    }

    private void Face(float xDir)
    {
        if (Mathf.Abs(xDir) > 0.01f) facingLeft = xDir < 0f;
        if (sr != null) sr.flipX = facingLeft;
    }

    private void SetMoving(bool moving)
    {
        if (anim != null) anim.SetBool("IsMoving", moving);
    }

    // ---------------- Ram damage ----------------

    private void OnCollisionEnter2D(Collision2D col) => TryRam(col.collider);
    private void OnCollisionStay2D(Collision2D col) => TryRam(col.collider);
    private void OnTriggerEnter2D(Collider2D other) => TryRam(other);

    private void TryRam(Collider2D other)
    {
        if (state != State.Charge || hitThisCharge) return;
        if (other.transform.root == transform.root) return;
        if (!other.transform.root.CompareTag("Player") && !other.CompareTag("Player")) return;   // only rams the player

        IDamageable target = other.GetComponentInParent<IDamageable>();
        if (target == null) return;

        hitThisCharge = true;   // one hit per charge
        target.TakeDamage(damage);
        EndCharge();            // stop on impact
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
        Gizmos.DrawWireCube(Center(c, transform), new Vector3(detectRange * 2f, yTolerance * 2f, 0f));

        // How far a full charge travels to each side (speed x duration).
        float reach = chargeSpeed * chargeDuration;
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position + Vector3.left * reach,
                        transform.position + Vector3.right * reach);
    }
}
