using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pause menu sounds, all played from one AudioSource routed to the mixer's SFX/UI group.
/// - Open / close: listens to the OnPauseChanged event.
/// - Clicks: hooks every Button (and Toggle) under the pause panel, including inactive tabs,
///   so new buttons get the sound automatically.
/// Lives on the always-active PauseController object, so sounds aren't cut off
/// when the pause panel is hidden.
/// AudioSources ignore Time.timeScale, so these play while the game is paused.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class PauseMenuAudio : MonoBehaviour
{
    [SerializeField] private BoolEvent pauseChanged;
    [Tooltip("Root of the pause menu. All Buttons / Toggles under it get the click sound.")]
    [SerializeField] private Transform pauseMenuRoot;

    [Header("Clips")]
    [SerializeField] private AudioClip panelOpenSound;
    [Tooltip("Optional. Leave empty for no sound when the menu closes.")]
    [SerializeField] private AudioClip panelCloseSound;
    [SerializeField] private AudioClip buttonClickSound;

    [Header("Volume")]
    [SerializeField, Range(0f, 1f)] private float openVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float clickVolume = 1f;

    private AudioSource source;

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f; // 2D UI sound
        source.ignoreListenerPause = true; // menu sounds keep playing while gameplay audio is paused

        if (pauseMenuRoot == null) return;

        foreach (var button in pauseMenuRoot.GetComponentsInChildren<Button>(true))
            button.onClick.AddListener(PlayClick);

        foreach (var toggle in pauseMenuRoot.GetComponentsInChildren<Toggle>(true))
            toggle.onValueChanged.AddListener(_ => PlayClick());
    }

    private void OnEnable()
    {
        if (pauseChanged != null) pauseChanged.Register(OnPauseChanged);
    }

    private void OnDisable()
    {
        if (pauseChanged != null) pauseChanged.Unregister(OnPauseChanged);
    }

    private void OnPauseChanged(bool paused)
    {
        Play(paused ? panelOpenSound : panelCloseSound, openVolume);
    }

    public void PlayClick() => Play(buttonClickSound, clickVolume);

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null && source != null)
            source.PlayOneShot(clip, volume);
    }
}
