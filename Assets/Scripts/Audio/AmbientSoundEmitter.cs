using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Plays a random clip every few seconds: steam vents, drips, distant creaks, flickering lights...
/// Drop one on any object (a room prefab, a vent, the scene's GameAudio object).
/// </summary>
public class AmbientSoundEmitter : MonoBehaviour
{
    [Tooltip("One is picked at random each time.")]
    [SerializeField] private AudioClip[] clips;
    [Tooltip("Mixer group (Ambient).")]
    [SerializeField] private AudioMixerGroup output;
    [Tooltip("Random wait between sounds, in seconds (min, max).")]
    [SerializeField] private Vector2 interval = new Vector2(6f, 15f);
    [SerializeField, Range(0f, 0.5f)] private float pitchVariation = 0.15f;
    [Tooltip("Only play while exploring (silent during mob and boss fights and on Game Over).")]
    [SerializeField] private bool onlyWhileExploring = false;

    private float nextTime;
    private GameAudioDirector director;

    private void OnEnable()
    {
        nextTime = Time.time + Random.Range(interval.x, interval.y);
        if (onlyWhileExploring && director == null) director = FindFirstObjectByType<GameAudioDirector>();
    }

    private void Update()
    {
        if (Time.time < nextTime) return;

        nextTime = Time.time + Random.Range(interval.x, interval.y);
        if (onlyWhileExploring && director != null && director.State != GameAudioDirector.MusicState.Explore) return;

        SfxPlayer.PlayRandom(clips, transform.position, output, pitchVariation);
    }
}
