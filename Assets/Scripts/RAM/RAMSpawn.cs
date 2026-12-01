using UnityEngine;

public class RAMSpawn : MonoBehaviour
{
    [SerializeField] private float bounceForce = 2f;
    [SerializeField] private int maxBounces = 2;

    private Rigidbody2D rb;
    private float landingY;
    private int bounceCount;
    private bool hasLanded;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    public void Launch(Vector2 direction, float targetY)
    {
        landingY = targetY;
        bounceCount = 0;
        hasLanded = false;

        rb.gravityScale = 1f;
        rb.linearVelocity = Vector2.zero;

        rb.AddForce(direction * 4f, ForceMode2D.Impulse);
    }

    private void FixedUpdate()
    {
        if (hasLanded)
            return;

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
            }
        }
    }
}