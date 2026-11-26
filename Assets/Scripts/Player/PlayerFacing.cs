
using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(SpriteRenderer))]
public class PlayerFacing : MonoBehaviour
{
    private SpriteRenderer spriteRenderer;
    private Camera mainCamera;
    public AudioSource footstepAudio;
    [Tooltip("Footstep clips, one picked at random each step. Empty = plays the Audio Source's own clip.")]
    public AudioClip[] footstepClips;
    [Range(0f, 0.5f)] public float footstepPitchVariation = 0.1f;

    public bool IsFacingLeft =>
    spriteRenderer != null && spriteRenderer.flipX;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        mainCamera = Camera.main;
    }

    void Update()
    {
        if (PauseController.BlockGameplayInput)
            return;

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
        if (footstepAudio == null) return;

        AudioClip clip = SfxPlayer.Pick(footstepClips);
        if (clip == null)
        {
            if (footstepAudio.clip != null) footstepAudio.Play();
            return;
        }

        footstepAudio.pitch = 1f + Random.Range(-footstepPitchVariation, footstepPitchVariation);
        footstepAudio.PlayOneShot(clip);
    }
}
