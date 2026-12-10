using UnityEngine;

/// <summary>
/// Goes on the clone's Body (next to the Animator). The player's clips fire animation events,
/// and Unity logs an error if nothing receives them. The clone doesn't need them, so they do nothing.
/// </summary>
public class PlayerCloneAnimationRelay : MonoBehaviour
{
    public void MeleeHit() { }
    public void MeleeFinished() { }

    public void PlayFootstepAudio() { }
}
