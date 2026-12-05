using UnityEngine;

/// <summary>
/// Put this on the clone's Body (next to the Animator). The player's clips fire animation events
/// (MeleeHit, MeleeFinished, PlayFootstepAudio); without a receiver Unity logs an error every time.
/// The clone times its attacks in code and has no footstep sound, so all of them are intentionally ignored here.
/// </summary>
public class PlayerCloneAnimationRelay : MonoBehaviour
{
    public void MeleeHit() { }
    public void MeleeFinished() { }

    public void PlayFootstepAudio() { }
}
