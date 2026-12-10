using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

/// <summary>
/// Connects the Master / Music / SFX sliders to exposed AudioMixer volumes and
/// remembers them between sessions (PlayerPrefs).
/// Put this on an always-active object (GameAudio) so volumes apply at startup
/// even while the pause menu is hidden.
///
/// Slider 0..1 is converted to decibels. At 1 the group plays at its normal mix level
/// (the "Full Volume dB" value, matching what the mixer snapshots used).
/// </summary>
public class AudioVolumeSettings : MonoBehaviour
{
    [Header("Mixer")]
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private string masterParam = "MasterVolume";
    [SerializeField] private string musicParam = "MusicVolume";
    [SerializeField] private string sfxParam = "SFXVolume";

    [Header("Sliders")]
    [SerializeField] private Slider masterSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;

    [Header("Full Volume dB (slider at max)")]
    [SerializeField] private float masterFullDb = -3f;
    [SerializeField] private float musicFullDb = 0f;
    [SerializeField] private float sfxFullDb = 0f;

    [Header("Pause")]
    [Tooltip("The whole mix (Master) drops by this much while the pause menu is open.")]
    [SerializeField] private float pauseMasterDuckDb = -10f;
    [Tooltip("Seconds to dip / come back when pausing and resuming.")]
    [SerializeField, Min(0f)] private float pauseDuckTime = 0.2f;

    [Header("Game Over")]
    [Tooltip("Extra SFX drop during Game Over (the GameOver snapshot used to do this).")]
    [SerializeField] private float gameOverSfxDuckDb = -10f;

    private const float MinDb = -80f;
    private const string MasterKey = "vol_master";
    private const string MusicKey = "vol_music";
    private const string SfxKey = "vol_sfx";

    private float master = 1f, music = 1f, sfx = 1f;
    private float sfxDuckDb, sfxDuckFrom, sfxDuckTo, sfxDuckTime = -1f, sfxDuckDuration;
    private float pauseDuckDb;

    private void Awake()
    {
        master = PlayerPrefs.GetFloat(MasterKey, 1f);
        music = PlayerPrefs.GetFloat(MusicKey, 1f);
        sfx = PlayerPrefs.GetFloat(SfxKey, 1f);
    }

    private void OnEnable()
    {
        Hook(masterSlider, master, SetMaster);
        Hook(musicSlider, music, SetMusic);
        Hook(sfxSlider, sfx, SetSfx);
    }

    private void OnDisable()
    {
        if (masterSlider != null) masterSlider.onValueChanged.RemoveListener(SetMaster);
        if (musicSlider != null) musicSlider.onValueChanged.RemoveListener(SetMusic);
        if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(SetSfx);
        PlayerPrefs.Save();
    }

    // Mixer values are applied in Start: AudioMixer.SetFloat is ignored in Awake.
    // They are applied again a frame later and shortly after, because a scene's own audio setup
    // (e.g. a mixer snapshot transition in a cutscene) can run in the same frame and the very first
    // SetFloat after a scene load is not always picked up. Re-applying is harmless: it writes the saved values.
    private void Start() => StartCoroutine(ApplyAtSceneStart());

    private System.Collections.IEnumerator ApplyAtSceneStart()
    {
        ApplyAll();
        yield return null;
        ApplyAll();
        yield return new WaitForSecondsRealtime(0.25f);
        ApplyAll();
    }

    /// <summary>Re-sends the saved Master / Music / SFX volumes to the mixer (e.g. after a snapshot transition).</summary>
    public void ReapplyAll() => ApplyAll();

    private void Hook(Slider slider, float value, UnityEngine.Events.UnityAction<float> handler)
    {
        if (slider == null) return;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(handler);
    }

    public void SetMaster(float v) { master = v; PlayerPrefs.SetFloat(MasterKey, v); Apply(masterParam, master, masterFullDb + pauseDuckDb); }
    public void SetMusic(float v)  { music = v;  PlayerPrefs.SetFloat(MusicKey, v);  Apply(musicParam, music, musicFullDb); }
    public void SetSfx(float v)    { sfx = v;    PlayerPrefs.SetFloat(SfxKey, v);    Apply(sfxParam, sfx, sfxFullDb + sfxDuckDb); }

    /// <summary>Called by GameAudioDirector when the music state changes.</summary>
    public void SetGameOverDuck(bool on, float fadeTime)
    {
        sfxDuckFrom = sfxDuckDb;
        sfxDuckTo = on ? gameOverSfxDuckDb : 0f;
        sfxDuckDuration = Mathf.Max(0f, fadeTime);
        sfxDuckTime = 0f;
        if (sfxDuckDuration <= 0f) FinishDuck();
    }

    private void Update()
    {
        UpdatePauseDuck();
        if (sfxDuckTime < 0f) return;
        sfxDuckTime += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(sfxDuckTime / sfxDuckDuration);
        sfxDuckDb = Mathf.Lerp(sfxDuckFrom, sfxDuckTo, t);
        Apply(sfxParam, sfx, sfxFullDb + sfxDuckDb);
        if (t >= 1f) FinishDuck();
    }

    // Dims the whole mix while the pause menu is open (unscaled time: the game is frozen).
    private void UpdatePauseDuck()
    {
        float target = PauseController.IsPaused ? pauseMasterDuckDb : 0f;
        if (Mathf.Approximately(pauseDuckDb, target)) return;

        float speed = pauseDuckTime > 0f ? Mathf.Abs(pauseMasterDuckDb) / pauseDuckTime : float.MaxValue;
        pauseDuckDb = Mathf.MoveTowards(pauseDuckDb, target, speed * Time.unscaledDeltaTime);
        Apply(masterParam, master, masterFullDb + pauseDuckDb);
    }

    private void FinishDuck()
    {
        sfxDuckDb = sfxDuckTo;
        sfxDuckTime = -1f;
        Apply(sfxParam, sfx, sfxFullDb + sfxDuckDb);
    }

    private void ApplyAll()
    {
        Apply(masterParam, master, masterFullDb + pauseDuckDb);
        Apply(musicParam, music, musicFullDb);
        Apply(sfxParam, sfx, sfxFullDb + sfxDuckDb);
    }

    private void Apply(string param, float linear, float fullDb)
    {
        if (mixer == null || string.IsNullOrEmpty(param)) return;
        float db = linear <= 0.0001f ? MinDb : Mathf.Max(MinDb, Mathf.Log10(linear) * 20f + fullDb);
        mixer.SetFloat(param, db);
    }
}