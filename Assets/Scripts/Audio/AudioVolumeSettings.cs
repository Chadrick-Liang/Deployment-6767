using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

/// <summary>
/// Links the Master / Music / SFX sliders to exposed mixer volumes and saves them in PlayerPrefs.
/// Put it on an always-active object (GameAudio) so volumes apply at startup while the pause menu is hidden.
/// Sliders go 0..1 and are converted to dB; 1 = the "Full Volume dB" value.
/// Also dims Master while paused and SFX during Game Over.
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

    // Applied in Start because AudioMixer.SetFloat is ignored in Awake. Applied again a frame later and
    // after 0.25s, because the first SetFloat after a scene load (or a snapshot change that frame) can be lost.
    private void Start() => StartCoroutine(ApplyAtSceneStart());

    private System.Collections.IEnumerator ApplyAtSceneStart()
    {
        ApplyAll();
        yield return null;
        ApplyAll();
        yield return new WaitForSecondsRealtime(0.25f);
        ApplyAll();
    }

    /// <summary>Re-sends the saved volumes to the mixer (e.g. after a snapshot change).</summary>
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

    /// <summary>Fades the Game Over SFX drop in or out. Called by GameAudioDirector on each snapshot change.</summary>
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

    // Dims the whole mix while paused. Uses unscaled time because the game is frozen.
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