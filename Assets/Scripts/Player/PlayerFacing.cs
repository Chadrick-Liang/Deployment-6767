
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(SpriteRenderer))]
public class PlayerFacing : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private Camera mainCamera;
    public AudioSource footstepAudio;

    public bool IsFacingLeft =>
    spriteRenderer != null && spriteRenderer.flipX;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        mainCamera = Camera.main;
    }

    void Update()
    {
        if (Mouse.current == null || mainCamera == null)
            return;

        // Get mouse position in screen coordinates
        Vector2 mouseScreenPosition =
            Mouse.current.position.ReadValue();

        // Convert mouse position to world coordinates
        Vector3 mouseWorldPosition =
            mainCamera.ScreenToWorldPoint(
                new Vector3(
                    mouseScreenPosition.x,
                    mouseScreenPosition.y,
                    transform.position.z -
                    mainCamera.transform.position.z
                )
            );

        // Flip sprite based on cursor position
        if (mouseWorldPosition.x < transform.position.x)
        {
            spriteRenderer.flipX = true;
        }
        else
        {
            spriteRenderer.flipX = false;
        }
    }

    void PlayFootstepAudio()
    {
        footstepAudio.Play();
    }
}
