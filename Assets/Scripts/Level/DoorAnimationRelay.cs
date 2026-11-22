using UnityEngine;

/// <summary>
/// Put on each half of a two-sided door (the child that has its own Animator).
/// Animation events only reach scripts on the Animator's own GameObject, so this forwards
/// the clips' PlayAudio event up to the parent <see cref="Door"/>.
/// </summary>
public class DoorAnimationRelay : MonoBehaviour
{
    Door door;

    void Awake() => door = GetComponentInParent<Door>();

    // Animation event (Door_Opening / Door_Closing).
    void PlayAudio()
    {
        if (door != null) door.PlayAudio();
    }
}
