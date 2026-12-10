using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Switches the mixer to the Cutscene snapshot when a cutscene scene starts.
/// Put one in each cutscene scene. GameAudioDirector switches back to Explore in gameplay scenes.
/// </summary>
public class CutsceneAudioSnapshot : MonoBehaviour
{
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private string snapshotName = "Cutscene";
    [Tooltip("Seconds to blend into the snapshot. 0 = instant on scene start.")]
    [SerializeField, Min(0f)] private float transitionTime = 0f;

    private void Start()
    {
        if (mixer == null || string.IsNullOrEmpty(snapshotName)) return;

        AudioMixerSnapshot snapshot = mixer.FindSnapshot(snapshotName);
        if (snapshot == null || snapshot.name != snapshotName)
        {
            Debug.LogWarning($"CutsceneAudioSnapshot: no snapshot named '{snapshotName}' in mixer '{mixer.name}'.", this);
            return;
        }
        snapshot.TransitionTo(transitionTime);

        // Re-apply the player's saved volumes so the snapshot doesn't override them.
        var volume = FindFirstObjectByType<AudioVolumeSettings>();
        if (volume != null) volume.ReapplyAll();
    }
}