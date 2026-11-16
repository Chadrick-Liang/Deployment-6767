
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody2D))]
public class PlayerMovement : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Dash Settings")]
    [SerializeField] private float dashSpeed = 15f;
    [SerializeField] private float dashDuration = 0.15f;
    [SerializeField] private float chainWindow = 0.6f;
    [SerializeField] private float dashCooldown = 1.5f;

    private Rigidbody2D rb;
    private PlayerSkillManager skillManager;
    private PlayerHealth playerHealth;

    private Vector2 movementInput;
    private Vector2 lastMoveDirection = Vector2.right;
    private Vector2 dashDirection;

    private bool isDashing;
    private bool chainActive;

    private int dashesUsed;
    private float dashEndTime;
    private float chainEndTime;
    private float nextDashReadyTime;


    /// <summary>The normalized movement input read during the current frame.</summary>
    public Vector2 MovementInput => movementInput;

    void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        skillManager = GetComponent<PlayerSkillManager>();
        playerHealth = GetComponent<PlayerHealth>();

        rb.freezeRotation = true;
        rb.gravityScale = 0f;
    }

    void Update()
    {
        ReadMovement();

        // Finish a dash when its duration expires
        if (isDashing && Time.time >= dashEndTime)
        {
            EndDash();
        }

        // End the chain if the player waits too long
        if (chainActive &&
            !isDashing &&
            Time.time > chainEndTime)
        {
            EndChain();
        }

        if (Keyboard.current != null &&
            Keyboard.current.spaceKey.wasPressedThisFrame)
        {
            TryDash();
        }

        // Handle disabling the skill during testing
        if (skillManager != null &&
            skillManager.DashCount == 0 &&
            (isDashing || chainActive))
        {
            CancelDash();
        }
    }

    private void ReadMovement()
    {
        movementInput = Vector2.zero;

        if (Keyboard.current == null)
            return;

        if (Keyboard.current.aKey.isPressed)
            movementInput.x -= 1f;

        if (Keyboard.current.dKey.isPressed)
            movementInput.x += 1f;

        if (Keyboard.current.wKey.isPressed)
            movementInput.y += 1f;

        if (Keyboard.current.sKey.isPressed)
            movementInput.y -= 1f;

        movementInput = movementInput.normalized;

        if (movementInput != Vector2.zero)
            lastMoveDirection = movementInput;
    }

    private void TryDash()
    {
        if (skillManager == null ||
            skillManager.DashCount <= 0 ||
            isDashing ||
            Time.time < nextDashReadyTime)
        {
            return;
        }

        if (playerHealth != null && playerHealth.IsDead)
            return;

        int maxDashes = skillManager.DashCount;

        if (!chainActive)
        {
            chainActive = true;
            dashesUsed = 0;
        }

        if (dashesUsed >= maxDashes)
            return;

        // Dash toward WASD input, or last moved direction
        dashDirection = movementInput != Vector2.zero
            ? movementInput
            : lastMoveDirection;

        isDashing = true;
        dashesUsed++;

        dashEndTime = Time.time + dashDuration;

        if (playerHealth != null)
            playerHealth.SetInvulnerable(true);

        Debug.Log(
            $"Dash {dashesUsed}/{maxDashes}"
        );
    }

    private void EndDash()
    {
        isDashing = false;

        if (playerHealth != null)
            playerHealth.SetInvulnerable(false);

        if (skillManager == null ||
            dashesUsed >= skillManager.DashCount)
        {
            EndChain();
        }
        else
        {
            chainEndTime = Time.time + chainWindow;
        }
    }

    private void EndChain()
    {
        chainActive = false;
        dashesUsed = 0;

        nextDashReadyTime = Time.time + dashCooldown;
    }

    private void CancelDash()
    {
        isDashing = false;
        chainActive = false;
        dashesUsed = 0;

        if (playerHealth != null)
            playerHealth.SetInvulnerable(false);
    }

    void FixedUpdate()
    {
        if (isDashing)
        {
            rb.linearVelocity = dashDirection * dashSpeed;
        }
        else
        {
            rb.linearVelocity = movementInput * moveSpeed;
        }
    }

    void OnDisable()
    {
        CancelDash();

        if (rb != null)
            rb.linearVelocity = Vector2.zero;
    }


    
}
