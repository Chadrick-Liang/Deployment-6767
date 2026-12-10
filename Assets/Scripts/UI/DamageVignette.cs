using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

/// <summary>
/// Red border around the screen edges:
///   - flashes when the player takes damage, then fades out
///   - pulses like a heartbeat while health is low (Low Health Percent of max HP or less), faster when critical,
///     playing Pulse Sound on every beat so the sound and the flash stay in sync.
/// Put it on a full-screen UI Image (raycast off) that uses the DamageVignette sprite.
/// The pulse follows game time, so it holds still while the game is paused (skill screen).
/// </summary>
[RequireComponent(typeof(Image))]
public class DamageVignette : MonoBehaviour
{
    [Tooltip("Found automatically if empty.")]
    [SerializeField] private PlayerHealth playerHealth;

    [Header("Hurt Flash")]
    [SerializeField, Range(0f, 1f)] private float hurtFlashAlpha = 0.85f;
    [Tooltip("Seconds for the hurt flash to fade away.")]
    [SerializeField, Min(0.01f)] private float hurtFadeTime = 0.5f;

    [Header("Low Health Pulse")]
    [Tooltip("The border pulses while health is at or below this fraction of max HP (0.2 = 20%).")]
    [SerializeField, Range(0.01f, 1f)] private float lowHealthPercent = 0.2f;
    [Tooltip("Below this fraction of max HP the pulse uses the faster Critical rate.")]
    [SerializeField, Range(0.01f, 1f)] private float criticalHealthPercent = 0.1f;
    [SerializeField, Range(0f, 1f)] private float pulseMinAlpha = 0.12f;
    [SerializeField, Range(0f, 1f)] private float pulseMaxAlpha = 0.6f;
    [Tooltip("Beats per second at the threshold.")]
    [SerializeField, Min(0.1f)] private float pulseRate = 1.1f;
    [Tooltip("Beats per second at or below Critical Health Percent.")]
    [SerializeField, Min(0.1f)] private float pulseRateCritical = 1.6f;

    [Header("Low Health Sound")]
    [Tooltip("Plays on every pulse (heartbeat, alarm beep...), in sync with the flash.")]
    [SerializeField] private AudioClip pulseSound;
    [Tooltip("Mixer group for the pulse sound (Player).")]
    [SerializeField] private AudioMixerGroup audioOutput;
    [Tooltip("Play only the first beep / beat of the clip on each pulse. Keeps clips that contain several beats " +
             "(radar, heartbeat loops) in step with the flash. Untick to play the whole clip every pulse.")]
    [SerializeField] private bool firstBeatOnly = true;

    private float beatStart;      // where the first beat begins in the clip (s)
    private float beatLength;     // how long that beat lasts (s); 0 = whole clip
    private AudioClip analysedClip;

    private Image image;
    private float hurtAlpha;
    private float phase;
    private bool wasLow;

    private void Awake()
    {
        image = GetComponent<Image>();
        image.raycastTarget = false;
        SetAlpha(0f);
    }

    private void OnEnable()
    {
        if (playerHealth == null) playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerHealth != null) playerHealth.OnDamaged.AddListener(Flash);
    }

    private void OnDisable()
    {
        if (playerHealth != null) playerHealth.OnDamaged.RemoveListener(Flash);
    }

    /// <summary>Full-strength red flash that fades out. Hooked to PlayerHealth.OnDamaged.</summary>
    public void Flash()
    {
        hurtAlpha = hurtFlashAlpha;
    }

    private void Update()
    {
        // Hurt flash fades in real time, so it still clears if the game pauses right after a hit.
        hurtAlpha = Mathf.MoveTowards(hurtAlpha, 0f, hurtFlashAlpha * Time.unscaledDeltaTime / hurtFadeTime);

        float pulse = 0f;
        bool low = playerHealth != null && !playerHealth.IsDead && playerHealth.Current > 0
                   && playerHealth.Current <= ThresholdHp(lowHealthPercent);

        if (low)
        {
            float rate = playerHealth.Current <= ThresholdHp(criticalHealthPercent) ? pulseRateCritical : pulseRate;
            float previous = phase;
            phase += Time.deltaTime * rate;

            // A beat at the start of every cycle (and right away when health first drops low).
            if (!wasLow || Mathf.Floor(phase) > Mathf.Floor(previous))
                PlayPulseSound();

            // Heartbeat shape: sharp rise at the beat, then decay.
            float beat = Mathf.Exp(-(phase % 1f) * 5f);
            pulse = Mathf.Lerp(pulseMinAlpha, pulseMaxAlpha, beat);
        }
        else
        {
            phase = 0f;
        }

        wasLow = low;
        SetAlpha(Mathf.Max(hurtAlpha, pulse));
    }

    // HP at or below which a fraction of max HP counts as reached (always at least 1 HP).
    private int ThresholdHp(float fraction)
    {
        return Mathf.Max(1, Mathf.FloorToInt(playerHealth.Max * fraction));
    }

    // ------------------------------------------------------------ pulse sound

    private void PlayPulseSound()
    {
        if (pulseSound == null) return;
        if (!firstBeatOnly) { SfxPlayer.Play(pulseSound, transform.position, audioOutput); return; }

        if (analysedClip != pulseSound) AnalyseFirstBeat();

        GameObject go = new GameObject("SFX " + pulseSound.name + " (beat)");
        go.transform.position = transform.position;
        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = pulseSound;
        src.spatialBlend = 0f;
        src.outputAudioMixerGroup = audioOutput;
        src.time = beatStart;                       // start right on the beat, so it lands with the flash
        src.Play();

        float length = beatLength > 0f ? beatLength : pulseSound.length - beatStart;
        if (beatLength > 0f) src.SetScheduledEndTime(AudioSettings.dspTime + length);
        Destroy(go, length + 0.2f);
    }

    // Finds the first beat in the clip: where it gets loud, and where it goes quiet again.
    // Falls back to the whole clip if the samples can't be read (e.g. a Streaming clip).
    private void AnalyseFirstBeat()
    {
        analysedClip = pulseSound;
        beatStart = 0f;
        beatLength = 0f;

        AudioClip c = pulseSound;
        if (c.loadType == AudioClipLoadType.Streaming) return;
        if (c.loadState != AudioDataLoadState.Loaded) c.LoadAudioData();

        float[] data = new float[c.samples * c.channels];
        if (!c.GetData(data, 0)) return;

        int window = Mathf.Max(1, c.frequency * c.channels / 100);   // 10 ms
        int windows = data.Length / window;
        float[] level = new float[windows];
        float peak = 0f;
        for (int w = 0; w < windows; w++)
        {
            double sum = 0;
            for (int i = w * window; i < (w + 1) * window; i++) sum += data[i] * data[i];
            level[w] = Mathf.Sqrt((float)(sum / window));
            peak = Mathf.Max(peak, level[w]);
        }
        if (peak <= 0f) return;

        float loud = peak * 0.1f;     // -20 dB below the peak counts as the beat
        float quiet = peak * 0.03f;   // -30 dB below the peak counts as silence

        int start = 0;
        while (start < windows && level[start] < loud) start++;
        if (start >= windows) return;

        // The beat ends at the first 80 ms stretch of silence after it.
        int end = start, silentRun = 0;
        for (int w = start; w < windows; w++)
        {
            if (level[w] < quiet) { if (++silentRun >= 8) { end = w - silentRun + 1; break; } }
            else silentRun = 0;
            end = w + 1;
        }

        beatStart = Mathf.Max(0f, start * 0.01f - 0.01f);
        beatLength = Mathf.Min(c.length - beatStart, (end - start) * 0.01f + 0.05f);
    }

    private void SetAlpha(float a)
    {
        Color c = image.color;
        c.a = a;
        image.color = c;
    }
}
