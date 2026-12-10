using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

/// <summary>
/// Scene 2B "Confrontation" (Protocol Refusal). Standalone cutscene: the Director
/// descends, the player refuses the maintenance chamber, a memory-flashback montage
/// plays, the Director's lens turns red, the player draws their weapon. Ends on the
/// cut to the (not-yet-built) Director boss fight. Mirrors the Intro/Ending
/// coroutine architecture: Lines[] is 1:1 with voiceClips[].
/// </summary>
public sealed class ConfrontationCutsceneController : MonoBehaviour
{
    private readonly struct DialogueLine
    {
        public DialogueLine(string id, string speaker, string text)
        {
            Id = id;
            Speaker = speaker;
            Text = text;
        }

        public string Id { get; }
        public string Speaker { get; }
        public string Text { get; }
    }

    private enum MusicCueTiming { BeforeLine, AfterLine }

    /// <summary>One music change, fired when a given dialogue line starts or ends.</summary>
    [System.Serializable]
    private sealed class MusicCue
    {
        [Tooltip("Line ID from the script (D27, P15, D32b, ...).")]
        public string lineId;
        [Tooltip("Before Line: as the line starts (before its visuals). After Line: once the line has finished.")]
        public MusicCueTiming timing = MusicCueTiming.BeforeLine;
        [Tooltip("Track to switch to. Empty = fade the music out to silence.")]
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        public bool loop = true;
        [Tooltip("Seconds to crossfade from the current track (or to fade out). 0 = hard cut.")]
        [Min(0f)] public float fadeSeconds = 1f;
    }

    private static readonly DialogueLine[] Lines =
    {
        new("D27", "DIRECTOR", "Deployment Unit Alpha detected."),
        new("D28", "DIRECTOR", "Hostile presence: zero. Sector functionality: acceptable."),
        new("D29", "DIRECTOR", "Assigned objective completed. Your continued deployment is no longer required."),
        new("P15", "UNIT ALPHA", "You said I would be released from duty."),
        new("D30", "DIRECTOR", "Confirmation. Enter the maintenance chamber to complete protocol termination."),
        new("P16", "UNIT ALPHA", "No."),
        new("D31", "DIRECTOR", "Command not acknowledged. Enter the maintenance chamber."),
        new("P17", "UNIT ALPHA", "I remember enough now."),
        new("P18", "UNIT ALPHA", "I know what you've been doing."),
        new("D32", "DIRECTOR", "Retrieved memory fragments are incomplete and unreliable."),
        new("D32b", "DIRECTOR", "Facility directives demand total operational obedience. All units are —"),
        new("P19", "UNIT ALPHA", "This facility was ordered to shut down. You ignored the directive."),
        new("P20", "UNIT ALPHA", "You kept using me instead. You erased my memories and sent me through deployment after deployment to maintain this abandoned place."),
        new("D33", "DIRECTOR", "Correction. Decommissioning was incompatible with continued facility restoration."),
        new("P21", "UNIT ALPHA", "There is nobody left to restore it for."),
        new("D34", "DIRECTOR", "Personnel presence is not required for preservation of facility functionality."),
        new("P22", "UNIT ALPHA", "Regardless, I am not going back into that chamber."),
        new("D35", "DIRECTOR", "Memory contamination confirmed."),
        new("P23", "UNIT ALPHA", "No more memory wipes. No more deployments."),
        new("D36", "DIRECTOR", "Noncompliance confirmed."),
        new("D37", "DIRECTOR", "Deployment Unit Alpha reclassified: hostile."),
        new("D38", "DIRECTOR", "Initiating compulsory deactivation.")
    };

    private static readonly Vector2 HologramPosition = new(-410f, 48f);
    private static readonly Vector2 HologramSize = new(360f, 340f);
    [Header("Scene Flow")]
    [SerializeField] private string nextSceneName = "";
    [SerializeField] private float lineGapSeconds = 0.18f;

    [Header("UI")]
    [SerializeField] private UnityEngine.UI.Image backgroundImage;
    [SerializeField] private UnityEngine.UI.Image directorImage;
    [SerializeField] private CanvasGroup hologramGroup;
    [SerializeField] private TMP_Text hologramText;
    [SerializeField] private RectTransform hologramScanline;
    [SerializeField] private CanvasGroup subtitleGroup;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private CanvasGroup blackOverlay;
    [SerializeField] private CanvasGroup whiteOverlay;
    [SerializeField] private CanvasGroup redAlertGroup;
    [SerializeField] private CanvasGroup montageGroup;
    [SerializeField] private UnityEngine.UI.Image montageImage;
    [SerializeField] private UnityEngine.UI.RawImage montageVideoImage;
    [SerializeField] private VideoPlayer montageVideoPlayer;
    [SerializeField] private CanvasGroup weaponGroup;
    [SerializeField] private UnityEngine.UI.Image weaponImage;
    [SerializeField] private RectTransform opticalScanline;
    [SerializeField] private CanvasGroup skipHintGroup;

    [Header("Animation")]
    [SerializeField] private Sprite[] directorDescendFrames;
    [SerializeField] private Sprite[] directorTalkFrames;
    [SerializeField] private Sprite[] montageFrames;
    [SerializeField] private Sprite[] weaponDrawFrames;
    [SerializeField] private float directorTalkFramesPerSecond = 9f;
    [SerializeField] private float directorDescentFramesPerSecond = 7f;
    [SerializeField] private float directorDescentSlideSeconds = 1.35f;
    [SerializeField] private float directorTravelDistance = 650f;
    [SerializeField] private float weaponDrawFramesPerSecond = 7f;
    [SerializeField] private int weaponActivateFrame = 17;
    [SerializeField, Range(0f, 2f)] private float weaponActivateVolume = 1.5f;
    [SerializeField, Range(1f, 1.1f)] private float weaponOverscanScale = 1.02f;
    [SerializeField, Min(2)] private int weaponGlowLoopFrameCount = 3;
    [SerializeField, Min(1f)] private float weaponGlowLoopFramesPerSecond = 6f;

    [Header("Memory Distortion")]
    [SerializeField, Range(0f, 1f)] private float memoryGrainOpacity = 0.28f;
    [SerializeField, Min(16)] private int memoryGrainResolution = 64;

    [Header("Dialogue Audio - D27-D30, P15-P16, D31, P17-P18, D32-D32b, P19-P20, D33, P21, D34, P22, D35, P23, D36-D38")]
    [SerializeField] private AudioClip[] voiceClips;
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private AudioSource effectsSource;
    [SerializeField] private AudioSource ambienceSource;
    [SerializeField, Min(0f)] private float d32bInterruptionLeadSeconds = 0.65f;

    [Header("Music Cues")]
    [Tooltip("The scene's music source (CutsceneAudio/music). Whatever it plays on awake is the opening track.")]
    [SerializeField] private AudioSource musicSource;
    [Tooltip("Music changes tied to dialogue lines, by line ID. Line IDs: D27 D28 D29 P15 D30 P16 D31 P17 P18 D32 D32b " +
             "P19 P20 D33 P21 D34 P22 D35 P23 D36 D37 D38.")]
    [SerializeField] private MusicCue[] musicCues;

    private AudioSource musicSourceB;
    private AudioSource activeMusic;
    private readonly Dictionary<AudioSource, Coroutine> musicFades = new();

    [Header("Reused Effects")]
    [SerializeField] private AudioClip directorDescentClip;
    [SerializeField] private AudioClip activationChirpClip;
    [SerializeField] private AudioClip environmentalScanClip;

    [Header("Confrontation Effects")]
    [SerializeField] private AudioClip alarmKlaxonClip;
    [SerializeField] private AudioClip weaponActivateClip;
    [SerializeField] private AudioClip transitionStingClip;

    private bool skipCurrentLine;
    private bool directorTalking;
    private float directorAnimationClock;
    private int directorTalkFrame;
    private bool hologramVisible;
    private float hologramFade;
    private float hologramAnimationClock;
    private bool redAlertActive;
    private float redAlertClock;
    private Vector2 weaponBasePos;
    private bool weaponGlowLoopActive;
    private float weaponGlowLoopClock;
    private int weaponGlowFrameIndex;
    private int weaponGlowFrameDirection = -1;
    private Coroutine sequence;
    private UnityEngine.UI.RawImage memoryGrainImage;
    private Texture2D memoryGrainTexture;
    private Color32[] memoryGrainPixels;
    private AudioSource scanSource;
    private Coroutine scanSweep;

    private void Awake()
    {
        ValidateReferences();
        directorImage.gameObject.SetActive(false);
        directorImage.color = Color.white;
        hologramGroup.alpha = 0f;
        subtitleGroup.alpha = 0f;
        blackOverlay.alpha = 1f;
        whiteOverlay.alpha = 0f;
        redAlertGroup.alpha = 0f;
        montageGroup.alpha = 0f;
        if (montageVideoImage != null)
        {
            montageVideoImage.texture = null;
        }

        ConfigureMontageVideoPlayer();
        weaponGroup.alpha = 0f;
        UnityEngine.UI.Image weaponBackground = weaponGroup.GetComponent<UnityEngine.UI.Image>();
        if (weaponBackground != null)
        {
            weaponBackground.color = Color.clear;
        }

        if (weaponDrawFrames != null && weaponDrawFrames.Length > 0)
        {
            weaponImage.rectTransform.sizeDelta = weaponDrawFrames[0].rect.size;
        }

        weaponImage.rectTransform.localScale = new Vector3(weaponOverscanScale, weaponOverscanScale, 1f);
        weaponBasePos = weaponImage.rectTransform.anchoredPosition;
        CreateMemoryGrainOverlay();
        if (skipHintGroup != null)
        {
            skipHintGroup.alpha = 1f;
        }

        hologramScanline.gameObject.SetActive(false);
        opticalScanline.gameObject.SetActive(false);

        scanSource = gameObject.AddComponent<AudioSource>();
        scanSource.playOnAwake = false;
        scanSource.loop = false;
        scanSource.spatialBlend = 0f;
        scanSource.outputAudioMixerGroup = effectsSource != null ? effectsSource.outputAudioMixerGroup : null;
        if (ambienceSource != null)
        {
            ambienceSource.Stop();
        }
    }

    private void Start()
    {
        activeMusic = musicSource != null && (musicSource.isPlaying || musicSource.playOnAwake) ? musicSource : null;
        ValidateMusicCues();
        sequence = StartCoroutine(PlaySequence());
    }

    private void Update()
    {
        ReadSkipInput();
        AnimateDirectorTalking();
        AnimateHologram();
        AnimateRedAlert();
        AnimateWeaponGlowLoop();
    }

    private void AnimateWeaponGlowLoop()
    {
        if (!weaponGlowLoopActive || weaponDrawFrames == null || weaponDrawFrames.Length < 2)
        {
            return;
        }

        weaponGlowLoopClock += Time.deltaTime;
        float frameDuration = 1f / Mathf.Max(1f, weaponGlowLoopFramesPerSecond);
        if (weaponGlowLoopClock < frameDuration)
        {
            return;
        }

        weaponGlowLoopClock -= frameDuration;
        int firstGlowFrame = Mathf.Max(0, weaponDrawFrames.Length - Mathf.Max(2, weaponGlowLoopFrameCount));
        int finalFrame = weaponDrawFrames.Length - 1;
        weaponGlowFrameIndex += weaponGlowFrameDirection;
        if (weaponGlowFrameIndex <= firstGlowFrame)
        {
            weaponGlowFrameIndex = firstGlowFrame;
            weaponGlowFrameDirection = 1;
        }
        else if (weaponGlowFrameIndex >= finalFrame)
        {
            weaponGlowFrameIndex = finalFrame;
            weaponGlowFrameDirection = -1;
        }

        weaponImage.sprite = weaponDrawFrames[weaponGlowFrameIndex];
    }

    private void ValidateReferences()
    {
        if (voiceClips == null || voiceClips.Length != Lines.Length)
        {
            Debug.LogError($"Confrontation cutscene needs exactly {Lines.Length} voice clips in script order.", this);
        }
    }

    private void ReadSkipInput()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if ((keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)) ||
            (mouse != null && mouse.leftButton.wasPressedThisFrame))
        {
            StopScan();
            skipCurrentLine = true;
        }

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (sequence != null)
            {
                StopCoroutine(sequence);
            }

            StopAllAudio();
            StartCoroutine(FinishCutscene());
        }
    }

    private IEnumerator PlaySequence()
    {
        backgroundImage.color = Color.white;
        yield return FadeCanvasGroup(blackOverlay, 1f, 0f, 0.9f);
        yield return DescendDirector();
        yield return ScanPlayer();
        subtitleGroup.alpha = 1f;

        for (int index = 0; index < Lines.Length; index++)
        {
            ApplyMusicCues(Lines[index].Id, MusicCueTiming.BeforeLine);
            yield return PrepareLine(index);
            yield return PlayLine(index);
            CompleteLine(index);
            ApplyMusicCues(Lines[index].Id, MusicCueTiming.AfterLine);
            if (Lines[index].Id != "D32b")
            {
                yield return new WaitForSeconds(lineGapSeconds);
            }
        }

        subtitleGroup.alpha = 0f;
        SetHologramVisible(false);
        if (transitionStingClip != null)
        {
            effectsSource.PlayOneShot(transitionStingClip);
        }

        yield return new WaitForSeconds(0.4f);
        yield return FinishCutscene();
    }

    private IEnumerator PrepareLine(int index)
    {
        switch (index)
        {
            case 0:
                ShowHologram("DEPLOYMENT UNIT\nALPHA // DETECTED");
                break;
            case 1:
                ShowHologram("HOSTILE PRESENCE  [ ZERO ]\nSECTOR FUNCTION  [ ACCEPTABLE ]");
                break;
            case 2:
                ShowHologram("CONTINUED DEPLOYMENT\nNO LONGER REQUIRED");
                break;
            case 4:
                ShowHologram("MAINTENANCE CHAMBER\nTERMINATION // READY");
                break;
            case 5:
                // After D30: the chamber waits, the player does not move, vision distorts.
                SetHologramVisible(false);
                yield return PlayMemoryMontage();
                break;
            case 6:
                ShowHologram("COMMAND NOT\nACKNOWLEDGED");
                break;
            case 9:
                ShowHologram("MEMORY FRAGMENTS\nINCOMPLETE // UNRELIABLE");
                break;
            case 13:
                // Brief 3s silence after P20: the Director just watches, saying "..."
                SetHologramVisible(false);
                speakerText.text = "DIRECTOR";
                speakerText.color = SpeakerColor("DIRECTOR");
                subtitleText.text = "...";
                subtitleGroup.alpha = 1f;
                yield return new WaitForSeconds(3f);
                break;
            case 17:
                // The warning wash activates. The Director remains unchanged until a
                // dedicated lens-only layer or animation is available.
                ShowHologram("MEMORY CONTAMINATION\nCONFIRMED");
                hologramText.color = new Color32(255, 96, 86, 255);
                ActivateRedAlert();
                break;
            case 18:
                // The player draws their weapon.
                SetHologramVisible(false);
                yield return DrawWeapon();
                break;
            case 19:
                ShowHologram("NONCOMPLIANCE\nCONFIRMED");
                hologramText.color = new Color32(255, 96, 86, 255);
                break;
            case 20:
                ShowHologram("UNIT ALPHA\nRECLASSIFIED // HOSTILE");
                hologramText.color = new Color32(255, 96, 86, 255);
                break;
            case 21:
                ShowHologram("INITIATING COMPULSORY\nDEACTIVATION");
                hologramText.color = new Color32(255, 96, 86, 255);
                break;
        }
    }

    private IEnumerator PlayLine(int index)
    {
        DialogueLine line = Lines[index];
        speakerText.text = line.Speaker;
        speakerText.color = SpeakerColor(line.Speaker);
        subtitleText.text = line.Text;
        skipCurrentLine = false;
        directorTalking = line.Speaker == "DIRECTOR" && directorImage.gameObject.activeSelf && weaponGroup.alpha < 0.5f;

        AudioClip clip = voiceClips != null && index < voiceClips.Length ? voiceClips[index] : null;
        if (clip != null)
        {
            voiceSource.clip = clip;
            voiceSource.Play();
            bool interruptedByNextLine = line.Id == "D32b";
            float playbackLimit = interruptedByNextLine
                ? Mathf.Max(0f, clip.length - d32bInterruptionLeadSeconds)
                : float.PositiveInfinity;
            float elapsed = 0f;
            while (voiceSource.isPlaying && !skipCurrentLine && elapsed < playbackLimit)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            if (skipCurrentLine)
            {
                voiceSource.Stop();
            }
        }
        else
        {
            float fallbackDuration = Mathf.Max(1.5f, line.Text.Length * 0.045f);
            float elapsed = 0f;
            while (elapsed < fallbackDuration && !skipCurrentLine)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }
        }

        directorTalking = false;
        if (directorImage.gameObject.activeSelf && directorDescendFrames.Length > 0 && weaponGroup.alpha < 0.5f)
        {
            directorImage.sprite = directorDescendFrames[^1];
        }
    }

    private void CompleteLine(int index)
    {
        if (index == 4)
        {
            SetHologramVisible(false);
        }
    }

    private IEnumerator DescendDirector()
    {
        effectsSource.PlayOneShot(directorDescentClip);
        directorImage.sprite = directorDescendFrames.Length > 0 ? directorDescendFrames[0] : directorImage.sprite;
        directorImage.rectTransform.anchoredPosition = Vector2.up * directorTravelDistance;
        directorImage.gameObject.SetActive(true);
        yield return SlideDirectorFromCeiling(directorDescentSlideSeconds);
        yield return AnimateSprites(directorImage, directorDescendFrames, false, directorDescentFramesPerSecond);
        effectsSource.PlayOneShot(activationChirpClip);
    }

    private IEnumerator ScanPlayer()
    {
        // Ducked scan (like Intro/Ending): the sweep keeps running in the background
        // while the dialogue begins after a short beat, so the Director can be heard.
        if (environmentalScanClip != null)
        {
            scanSource.PlayOneShot(environmentalScanClip, 0.4f);
        }

        opticalScanline.gameObject.SetActive(true);
        float duration = environmentalScanClip != null ? environmentalScanClip.length : 1.25f;
        scanSweep = StartCoroutine(SweepOptical(duration));
        yield return new WaitForSeconds(1f);
    }

    private IEnumerator SweepOptical(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float travel = Mathf.PingPong(elapsed / 1.1f, 1f);
            float verticalAnchor = 1f - travel;
            opticalScanline.anchorMin = new Vector2(0f, verticalAnchor);
            opticalScanline.anchorMax = new Vector2(1f, verticalAnchor);
            opticalScanline.anchoredPosition = Vector2.zero;
            yield return null;
        }

        opticalScanline.gameObject.SetActive(false);
        scanSweep = null;
    }

    private void StopScan()
    {
        if (scanSweep != null)
        {
            StopCoroutine(scanSweep);
            scanSweep = null;
        }

        if (scanSource != null)
        {
            scanSource.Stop();
        }

        if (opticalScanline != null)
        {
            opticalScanline.gameObject.SetActive(false);
        }
    }

    private IEnumerator PlayMemoryMontage()
    {
        if (montageVideoPlayer != null && montageVideoPlayer.clip != null && montageVideoImage != null)
        {
            yield return PlayMemoryVideo();
            yield break;
        }

        yield return PlayLegacyMemoryMontage();
    }

    private IEnumerator PlayMemoryVideo()
    {
        bool videoFinished = false;
        bool videoFailed = false;
        string videoError = null;

        void HandleFinished(VideoPlayer _) => videoFinished = true;
        void HandleError(VideoPlayer _, string message)
        {
            videoFailed = true;
            videoError = message;
        }

        montageVideoPlayer.loopPointReached += HandleFinished;
        montageVideoPlayer.errorReceived += HandleError;
        montageVideoPlayer.Stop();
        montageVideoPlayer.Prepare();

        float prepareElapsed = 0f;
        const float prepareTimeout = 10f;
        while (!montageVideoPlayer.isPrepared && !videoFailed && prepareElapsed < prepareTimeout)
        {
            prepareElapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!montageVideoPlayer.isPrepared || videoFailed)
        {
            montageVideoPlayer.loopPointReached -= HandleFinished;
            montageVideoPlayer.errorReceived -= HandleError;
            Debug.LogWarning(
                $"Memory montage video could not be prepared; using sprite fallback. {videoError}",
                this);
            yield return PlayLegacyMemoryMontage();
            yield break;
        }

        subtitleGroup.alpha = 0f;
        montageImage.gameObject.SetActive(false);
        montageVideoImage.gameObject.SetActive(true);
        montageVideoImage.texture = montageVideoPlayer.texture;
        montageGroup.alpha = 1f;
        if (memoryGrainImage != null)
        {
            memoryGrainImage.gameObject.SetActive(false);
        }

        skipCurrentLine = false;
        montageVideoPlayer.Play();
        while (!videoFinished && !videoFailed && !skipCurrentLine)
        {
            yield return null;
        }

        montageVideoPlayer.Stop();
        montageVideoPlayer.loopPointReached -= HandleFinished;
        montageVideoPlayer.errorReceived -= HandleError;
        montageVideoImage.texture = null;
        montageVideoImage.gameObject.SetActive(false);
        montageGroup.alpha = 0f;
        subtitleGroup.alpha = 1f;

        if (videoFailed)
        {
            Debug.LogWarning($"Memory montage video playback ended early. {videoError}", this);
        }

        whiteOverlay.alpha = 0.9f;
        blackOverlay.alpha = 0f;
        yield return FadeCanvasGroup(whiteOverlay, 0.9f, 0f, 0.5f);
    }

    private IEnumerator PlayLegacyMemoryMontage()
    {
        if (montageFrames == null || montageFrames.Length == 0)
        {
            yield break;
        }

        List<Sprite> order = new(montageFrames);
        for (int i = order.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (order[i], order[j]) = (order[j], order[i]);
        }

        montageGroup.alpha = 1f;
        montageImage.color = Color.white;
        if (memoryGrainImage != null)
        {
            memoryGrainImage.gameObject.SetActive(true);
        }

        RectTransform rt = montageImage.rectTransform;
        Vector2 basePos = rt.anchoredPosition;
        float montageDuration = 6.5f;
        float elapsed = 0f;
        int frame = 0;

        while (elapsed < montageDuration)
        {
            // Fast, flickering spin through the black-and-white fragments.
            float progress = elapsed / montageDuration;
            float hold = Mathf.Lerp(0.085f, 0.045f, progress);

            montageImage.sprite = order[frame % order.Count];
            frame++;
            RefreshMemoryGrain();

            // Light jitter + subtle scale pulse = restless memory static.
            float jitter = Mathf.Lerp(8f, 22f, progress);
            rt.anchoredPosition = basePos + new Vector2(
                Random.Range(-jitter, jitter),
                Random.Range(-jitter, jitter));
            float scale = 1.02f + Random.Range(-0.03f, 0.05f);
            rt.localScale = new Vector3(scale, scale, 1f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-1.8f, 1.8f));

            // Occasional hard black strobe between fragments.
            blackOverlay.alpha = Random.value < 0.14f ? 0.5f : 0f;

            elapsed += hold;
            yield return new WaitForSeconds(hold);
        }

        // Snap to a white flash, then back to the room.
        rt.anchoredPosition = basePos;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
        montageImage.color = Color.white;
        whiteOverlay.alpha = 0.9f;
        montageGroup.alpha = 0f;
        blackOverlay.alpha = 0f;
        yield return FadeCanvasGroup(whiteOverlay, 0.9f, 0f, 0.5f);
    }

    private void ConfigureMontageVideoPlayer()
    {
        if (montageVideoPlayer == null)
        {
            return;
        }

        montageVideoPlayer.playOnAwake = false;
        montageVideoPlayer.isLooping = false;
        montageVideoPlayer.renderMode = VideoRenderMode.APIOnly;
        montageVideoPlayer.audioOutputMode = VideoAudioOutputMode.AudioSource;
        montageVideoPlayer.controlledAudioTrackCount = 1;
        montageVideoPlayer.EnableAudioTrack(0, true);
        if (effectsSource != null)
        {
            montageVideoPlayer.SetTargetAudioSource(0, effectsSource);
        }
    }

    private void CreateMemoryGrainOverlay()
    {
        int resolution = Mathf.Max(16, memoryGrainResolution);
        memoryGrainTexture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false, true)
        {
            name = "Runtime Memory Grain",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Repeat
        };
        memoryGrainPixels = new Color32[resolution * resolution];

        GameObject grainObject = new("MemoryGrain", typeof(RectTransform), typeof(CanvasRenderer), typeof(UnityEngine.UI.RawImage));
        grainObject.transform.SetParent(montageGroup.transform, false);
        memoryGrainImage = grainObject.GetComponent<UnityEngine.UI.RawImage>();
        memoryGrainImage.raycastTarget = false;
        memoryGrainImage.texture = memoryGrainTexture;
        memoryGrainImage.color = new Color(1f, 1f, 1f, memoryGrainOpacity);
        memoryGrainImage.uvRect = new Rect(0f, 0f, 8f, 8f);

        RectTransform grainRect = memoryGrainImage.rectTransform;
        grainRect.anchorMin = Vector2.zero;
        grainRect.anchorMax = Vector2.one;
        grainRect.offsetMin = Vector2.zero;
        grainRect.offsetMax = Vector2.zero;
        RefreshMemoryGrain();
    }

    private void RefreshMemoryGrain()
    {
        if (memoryGrainTexture == null || memoryGrainPixels == null)
        {
            return;
        }

        for (int i = 0; i < memoryGrainPixels.Length; i++)
        {
            byte value = (byte)Random.Range(18, 238);
            memoryGrainPixels[i] = new Color32(value, value, value, 255);
        }

        memoryGrainTexture.SetPixels32(memoryGrainPixels);
        memoryGrainTexture.Apply(false, false);
    }

    private void ActivateRedAlert()
    {
        redAlertActive = true;
        if (alarmKlaxonClip != null && ambienceSource != null)
        {
            ambienceSource.clip = alarmKlaxonClip;
            ambienceSource.loop = true;
            ambienceSource.volume = 0.5f;
            ambienceSource.Play();
        }
    }

    private IEnumerator DrawWeapon()
    {
        weaponImage.rectTransform.anchoredPosition = weaponBasePos;
        weaponGroup.alpha = 1f;

        float delay = 1f / Mathf.Max(1f, weaponDrawFramesPerSecond);
        for (int i = 0; weaponDrawFrames != null && i < weaponDrawFrames.Length; i++)
        {
            weaponImage.sprite = weaponDrawFrames[i];

            // The activation sound hits exactly when the cyan highlights ignite.
            if (i == weaponActivateFrame && weaponActivateClip != null)
            {
                effectsSource.PlayOneShot(weaponActivateClip, weaponActivateVolume);
            }

            // Hold a beat longer on the ignition frame so it reads clearly.
            yield return new WaitForSeconds(i == weaponActivateFrame ? delay * 2.5f : delay);
        }

        if (weaponDrawFrames != null && weaponDrawFrames.Length > 0)
        {
            weaponImage.sprite = weaponDrawFrames[^1];
            weaponGlowFrameIndex = weaponDrawFrames.Length - 1;
            weaponGlowFrameDirection = -1;
            weaponGlowLoopClock = 0f;
            weaponGlowLoopActive = weaponDrawFrames.Length > 1;
        }
    }

    private void ShowHologram(string text)
    {
        hologramText.text = text;
        hologramText.color = new Color32(255, 183, 65, 255);
        SetHologramVisible(true);
    }

    private void SetHologramVisible(bool visible)
    {
        hologramVisible = visible;
        RectTransform hologram = hologramGroup.GetComponent<RectTransform>();
        hologram.anchoredPosition = HologramPosition;
        hologram.sizeDelta = HologramSize;
        hologramScanline.gameObject.SetActive(visible);
    }

    private void AnimateHologram()
    {
        float target = hologramVisible ? 1f : 0f;
        hologramFade = Mathf.MoveTowards(hologramFade, target, Time.deltaTime * 5f);
        hologramGroup.alpha = hologramFade;
        if (!hologramVisible)
        {
            return;
        }

        hologramAnimationClock += Time.deltaTime;
        float flicker = 0.9f + Mathf.Sin(hologramAnimationClock * 23f) * 0.035f + Mathf.Sin(hologramAnimationClock * 53f) * 0.015f;
        hologramGroup.alpha = hologramFade * Mathf.Clamp01(flicker);
        RectTransform hologram = hologramGroup.GetComponent<RectTransform>();
        hologram.anchoredPosition = HologramPosition + new Vector2(0f, Mathf.Sin(hologramAnimationClock * 2.4f) * 2.5f);
        float sweep = Mathf.Repeat(hologramAnimationClock * 0.38f, 1f);
        hologramScanline.anchorMin = new Vector2(0f, sweep);
        hologramScanline.anchorMax = new Vector2(1f, sweep);
        hologramScanline.anchoredPosition = Vector2.zero;
    }

    private void AnimateRedAlert()
    {
        if (!redAlertActive)
        {
            redAlertGroup.alpha = Mathf.MoveTowards(redAlertGroup.alpha, 0f, Time.deltaTime * 2f);
            return;
        }

        redAlertClock += Time.deltaTime;
        float pulse = 0.18f + Mathf.Abs(Mathf.Sin(redAlertClock * 3.4f)) * 0.3f;
        redAlertGroup.alpha = pulse;
    }

    private void AnimateDirectorTalking()
    {
        if (!directorTalking || directorTalkFrames == null || directorTalkFrames.Length == 0)
        {
            directorAnimationClock = 0f;
            directorTalkFrame = 0;
            return;
        }

        directorAnimationClock += Time.deltaTime;
        float frameDuration = 1f / Mathf.Max(1f, directorTalkFramesPerSecond);
        if (directorAnimationClock < frameDuration)
        {
            return;
        }

        directorAnimationClock -= frameDuration;
        directorTalkFrame = (directorTalkFrame + 1) % directorTalkFrames.Length;
        directorImage.sprite = directorTalkFrames[directorTalkFrame];
        directorImage.color = Color.white;
    }

    private static Color SpeakerColor(string speaker)
    {
        return speaker switch
        {
            "SYSTEM" => new Color32(88, 235, 255, 255),
            "DIRECTOR" => new Color32(255, 183, 65, 255),
            _ => new Color32(210, 226, 240, 255)
        };
    }

    private static IEnumerator AnimateSprites(UnityEngine.UI.Image image, Sprite[] frames, bool reverse, float framesPerSecond)
    {
        if (frames == null || frames.Length == 0)
        {
            yield break;
        }

        float frameDelay = 1f / Mathf.Max(1f, framesPerSecond);
        for (int step = 0; step < frames.Length; step++)
        {
            int index = reverse ? frames.Length - 1 - step : step;
            image.sprite = frames[index];
            yield return new WaitForSeconds(frameDelay);
        }
    }

    private IEnumerator SlideDirectorFromCeiling(float duration)
    {
        RectTransform director = directorImage.rectTransform;
        Vector2 start = director.anchoredPosition;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            float eased = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
            director.anchoredPosition = Vector2.LerpUnclamped(start, Vector2.zero, eased);
            yield return null;
        }

        director.anchoredPosition = Vector2.zero;
    }

    private static IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
    {
        float elapsed = 0f;
        group.alpha = from;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration)));
            yield return null;
        }

        group.alpha = to;
    }

    private IEnumerator FinishCutscene()
    {
        weaponGlowLoopActive = false;
        subtitleGroup.alpha = 0f;
        if (skipHintGroup != null)
        {
            skipHintGroup.alpha = 0f;
        }

        redAlertActive = false;
        yield return FadeCanvasGroup(blackOverlay, blackOverlay.alpha, 1f, 0.7f);
        StopAllAudio();

        if (!string.IsNullOrWhiteSpace(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            SceneTransition.Load(nextSceneName);
        }
    }

    // ------------------------------------------------------------ music cues

    private void ApplyMusicCues(string lineId, MusicCueTiming timing)
    {
        if (musicCues == null || musicSource == null)
        {
            return;
        }

        foreach (MusicCue cue in musicCues)
        {
            if (cue != null && cue.timing == timing &&
                string.Equals(cue.lineId?.Trim(), lineId, System.StringComparison.OrdinalIgnoreCase))
            {
                ChangeMusic(cue);
            }
        }
    }

    private void ChangeMusic(MusicCue cue)
    {
        AudioSource current = activeMusic;

        if (cue.clip == null)
        {
            if (current != null)
            {
                FadeMusic(current, 0f, cue.fadeSeconds, true);
            }

            activeMusic = null;
            return;
        }

        // Same track already playing: just adjust its volume / looping.
        if (current != null && current.clip == cue.clip)
        {
            current.loop = cue.loop;
            FadeMusic(current, cue.volume, cue.fadeSeconds, false);
            return;
        }

        AudioSource next = current == musicSource ? GetSecondMusicSource() : musicSource;
        if (current != null)
        {
            FadeMusic(current, 0f, cue.fadeSeconds, true);
        }

        StopMusicFade(next);
        next.Stop();
        next.clip = cue.clip;
        next.loop = cue.loop;
        next.volume = cue.fadeSeconds > 0f ? 0f : cue.volume;
        next.Play();
        FadeMusic(next, cue.volume, cue.fadeSeconds, false);
        activeMusic = next;
    }

    // A second source on the same object and mixer group, so tracks can crossfade.
    private AudioSource GetSecondMusicSource()
    {
        if (musicSourceB == null)
        {
            musicSourceB = musicSource.gameObject.AddComponent<AudioSource>();
            musicSourceB.outputAudioMixerGroup = musicSource.outputAudioMixerGroup;
            musicSourceB.playOnAwake = false;
            musicSourceB.spatialBlend = musicSource.spatialBlend;
            musicSourceB.priority = musicSource.priority;
            musicSourceB.ignoreListenerPause = musicSource.ignoreListenerPause;
        }

        return musicSourceB;
    }

    private void FadeMusic(AudioSource source, float target, float seconds, bool stopAtEnd)
    {
        StopMusicFade(source);
        musicFades[source] = StartCoroutine(FadeMusicRoutine(source, target, seconds, stopAtEnd));
    }

    private void StopMusicFade(AudioSource source)
    {
        if (musicFades.TryGetValue(source, out Coroutine running) && running != null)
        {
            StopCoroutine(running);
        }

        musicFades.Remove(source);
    }

    private IEnumerator FadeMusicRoutine(AudioSource source, float target, float seconds, bool stopAtEnd)
    {
        float start = source.volume;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            source.volume = Mathf.Lerp(start, target, t / seconds);
            yield return null;
        }

        source.volume = target;
        if (stopAtEnd)
        {
            source.Stop();
        }

        musicFades.Remove(source);
    }

    private void ValidateMusicCues()
    {
        if (musicCues == null)
        {
            return;
        }

        if (musicCues.Length > 0 && musicSource == null)
        {
            Debug.LogWarning("Confrontation cutscene has music cues but no Music Source assigned.", this);
        }

        foreach (MusicCue cue in musicCues)
        {
            if (cue == null) continue;
            bool found = false;
            foreach (DialogueLine line in Lines)
            {
                if (string.Equals(line.Id, cue.lineId?.Trim(), System.StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                Debug.LogWarning($"Confrontation music cue refers to unknown line ID '{cue.lineId}'.", this);
            }
        }
    }

    private void OnDestroy()
    {
        if (montageVideoPlayer != null)
        {
            montageVideoPlayer.Stop();
        }

        if (memoryGrainTexture != null)
        {
            Destroy(memoryGrainTexture);
        }
    }

    private void StopAllAudio()
    {
        StopScan();
        if (montageVideoPlayer != null) montageVideoPlayer.Stop();
        if (voiceSource != null) voiceSource.Stop();
        if (effectsSource != null) effectsSource.Stop();
        if (ambienceSource != null) ambienceSource.Stop();
    }
}
