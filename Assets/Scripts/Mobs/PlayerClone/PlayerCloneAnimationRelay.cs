using UnityEngine;

/// <summary>
/// Put this on the clone's Body (next to the Animator). The player's clips fire animation events
/// (MeleeHit, MeleeFinished, PlayFootstepAudio); without a receiver Unity logs an error every time.
/// The clone times its attacks in code, so the melee events are intentionally ignored here.
/// </summary>
public class PlayerCloneAnimationRelay : MonoBehaviour
{
    [Tooltip("Optional footstep sound for the run animation.")]
    [SerializeField] private AudioClip footstepSound;

    private MobBase owner;

    private void Awake() => owner = GetComponentInParent<MobBase>();

    public void MeleeHit() { }
    public void MeleeFinished() { }

    public void PlayFootstepAudio()
    {
        if (owner != null && footstepSound != null) owner.PlaySfx(footstepSound);
    }
}
