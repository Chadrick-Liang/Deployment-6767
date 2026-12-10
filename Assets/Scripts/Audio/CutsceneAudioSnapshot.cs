using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Switches the mixer to the Cutscene snapshot when a cutscene scene starts.
/// Put it on an object in each cutscene scene (it sits next to AudioVolumeSettings).
/// Levels for cutscenes are set on the "Cutscene" snapshot in the Audio Mixer window.
/// The gameplay scenes' GameAudioDirector switches back to Explore when they load.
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

        // Make sure the player's saved volumes win over whatever the snapshot sets.
        var volume = FindFirstObjectByType<AudioVolumeSettings>();
        if (volume != null) volume.ReapplyAll();
    }
}