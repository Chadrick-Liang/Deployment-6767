using UnityEngine;

public class RAMSpawn : MonoBehaviour
{
    [SerializeField] private float bounceForce = 2f;
    [SerializeField] private int maxBounces = 2;

    [Header("Magnet")]
    [SerializeField] private float magnetDelay = 2f;        // seconds on the floor before flying to the player
    [SerializeField] private float magnetStartSpeed = 3f;
    [SerializeField] private float magnetAcceleration = 20f;
    [SerializeField] private float magnetMaxSpeed = 15f;

    private Rigidbody2D rb;
    private float landingY;
    private int bounceCount;
    private bool hasLanded;

    private float landedTimer;
    private bool isMagnetized;
    private float magnetSpeed;
    private Transform player;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    public void Launch(Vector2 direction, float targetY)
    {
        landingY = targetY;
        bounceCount = 0;
        hasLanded = false;
        isMagnetized = false;
        landedTimer = 0f;

        rb.gravityScale = 1f;
        rb.linearVelocity = Vector2.zero;

        rb.AddForce(direction * 4f, ForceMode2D.Impulse);
    }

    private void FixedUpdate()
    {
        if (isMagnetized)
        {
            MoveTowardPlayer();
            return;
        }

        if (hasLanded)
        {
            landedTimer += Time.fixedDeltaTime;
            if (landedTimer >= magnetDelay)
                StartMagnet();
            return;
        }

        if (rb.position.y <= landingY && rb.linearVelocity.y < 0)
        {
            rb.position = new Vector2(rb.position.x, landingY);

            bounceCount++;

            if (bounceCount <= maxBounces)
            {
                rb.linearVelocity = new Vector2(
                    rb.linearVelocity.x * 0.7f,
                    bounceForce / bounceCount
                );
            }
            else
            {
                hasLanded = true;
                rb.gravityScale = 0f;
                rb.linearVelocity = Vector2.zero;
                Debug.Log($"[RAMSpawn] {name} landed, magnet in {magnetDelay}s");
            }
        }
    }

    private void StartMagnet()
    {
        GameObject p = GameObject.FindWithTag("Player");
        Debug.Log($"[RAMSpawn] {name} starting magnet, player found: {(p != null ? p.name : "NONE")}");
        if (p == null)
            return;   // no player yet; try again next frame

        player = p.transform;
        magnetSpeed = magnetStartSpeed;
        isMagnetized = true;
    }

    private void MoveTowardPlayer()
    {
        if (player == null)
        {
            isMagnetized = false;   // player gone (e.g. died); sit still and retry later
            landedTimer = 0f;
            rb.linearVelocity = Vector2.zero;
            return;
        }

        magnetSpeed = Mathf.Min(magnetSpeed + magnetAcceleration * Time.fixedDeltaTime, magnetMaxSpeed);

        Vector2 direction = ((Vector2)player.position - rb.position).normalized;
        rb.linearVelocity = direction * magnetSpeed;
    }
}