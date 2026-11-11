
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;

    private Rigidbody2D rb;
    private Vector2 movementInput;

    /// <summary>The normalized movement input read during the current frame.</summary>
    public Vector2 MovementInput => movementInput;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();

        // Prevent player from rotating during collisions
        rb.freezeRotation = true;

        // Disable gravity for top-down movement
        rb.gravityScale = 0f;
    }

    void Update()
    {
        movementInput = Vector2.zero;

        if (Keyboard.current == null)
            return;

        // Horizontal movement
        if (Keyboard.current.aKey.isPressed)
            movementInput.x -= 1f;

        if (Keyboard.current.dKey.isPressed)
            movementInput.x += 1f;

        // Vertical movement
        if (Keyboard.current.wKey.isPressed)
            movementInput.y += 1f;

        if (Keyboard.current.sKey.isPressed)
            movementInput.y -= 1f;

        // Prevent faster diagonal movement
        movementInput = movementInput.normalized;
    }

    void FixedUpdate()
    {
        rb.linearVelocity = movementInput * moveSpeed;
    }
}
