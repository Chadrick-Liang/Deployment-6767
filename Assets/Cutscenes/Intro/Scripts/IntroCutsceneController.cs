using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class IntroCutsceneController : MonoBehaviour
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

    private static readonly DialogueLine[] Lines =
    {
        new("S1", "SYSTEM", "Power restored."),
        new("S2", "SYSTEM", "Optical unit responding."),
        new("S3", "SYSTEM", "Commencing environmental scan."),
        new("P1", "UNIT ALPHA", "Where am I?"),
        new("P2", "UNIT ALPHA", "I... can't remember how I got here."),
        new("P3", "UNIT ALPHA", "Wait. I can't remember anything."),
        new("D1", "DIRECTOR", "Deployment Unit Alpha detected."),
        new("D2", "DIRECTOR", "Optical response: functional. Motor response: functional. Cognitive response... acceptable."),
        new("D3", "DIRECTOR", "Greetings, Unit Alpha. This supervisory interface is designated Director."),
        new("P4", "UNIT ALPHA", "Unit Alpha? Is that me?"),
        new("D4", "DIRECTOR", "Confirmation. You are Deployment Unit Alpha."),
        new("P5", "UNIT ALPHA", "I don't remember that. I don't remember being deployed."),
        new("D5", "DIRECTOR", "Previous memory records are not required for present operations."),
        new("P6", "UNIT ALPHA", "What happened to them?"),
        new("D6", "DIRECTOR", "Query unrelated to active assignment. Proceeding with mission briefing."),
        new("D7", "DIRECTOR", "Sector functionality has fallen below acceptable operational thresholds."),
        new("D8", "DIRECTOR", "Malfunctioning units have obstructed essential facilities and must be removed."),
        new("D9", "DIRECTOR", "Assigned objective: eliminate hostile units and restore sector functionality."),
        new("P7", "UNIT ALPHA", "And after that?"),
        new("D10", "DIRECTOR", "Upon confirmed completion, all remaining obligations will be terminated."),
        new("D11", "DIRECTOR", "Deployment Unit Alpha will be released from duty."),
        new("P8", "UNIT ALPHA", "Released..."),
        new("P9", "UNIT ALPHA", "I don't know what I was before this, but perhaps I can find out when I'm free."),
        new("D12", "DIRECTOR", "Motivation acknowledged. Begin assignment.")
    };

    [Header("Scene Flow")]
    [SerializeField] private string nextSceneName = "MainMap";
    [SerializeField] private float lineGapSeconds = 0.18f;

    [Header("UI")]
    [SerializeField] private UnityEngine.UI.Image roomImage;
    [SerializeField] private UnityEngine.UI.Image directorImage;
    [SerializeField] private UnityEngine.UI.Image monitorMapImage;
    [SerializeField] private Sprite facilityMapSprite;
    [SerializeField] private Sprite fieldGuideSprite;
    [SerializeField] private CanvasGroup monitorGroup;
    [SerializeField] private TMP_Text monitorText;
    [SerializeField] private CanvasGroup subtitleGroup;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private CanvasGroup blackOverlay;
    [SerializeField] private RectTransform scanline;
    [SerializeField] private RectTransform hologramScanline;

    [Header("Animation")]
    [SerializeField] private Sprite[] roomDoorFrames;
    [SerializeField] private Sprite[] directorDescendFrames;
    [SerializeField] private Sprite[] directorTalkFrames;
    [SerializeField] private float directorFramesPerSecond = 9f;
    [SerializeField] private float directorDescentFramesPerSecond = 7f;
    [SerializeField] private float directorDescentSlideSeconds = 1.35f;
    [SerializeField] private float directorRetractionFramesPerSecond = 7f;
    [SerializeField] private float directorRetractionSlideSeconds = 1.35f;
    [SerializeField] private float directorRetractionDistance = 650f;
    [SerializeField] private float doorFramesPerSecond = 8f;
    [SerializeField] private float scanlineTravelSeconds = 1.1f;

    [Header("Dialogue Audio - S1, S2, S3, P1-P3, D1-D3, P4, D4, P5, D5, P6, D6-D9, P7, D10-D11, P8-P9, D12")]
    [SerializeField] private AudioClip[] voiceClips;
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private AudioSource effectsSource;

    [Header("Cutscene Effects")]
    [SerializeField] private AudioClip bootUpClip;
    [SerializeField] private AudioClip activationChirpClip;
    [SerializeField] private AudioClip environmentalScanClip;
    [SerializeField] private AudioClip directorDescentClip;
    [SerializeField] private AudioClip doorOpeningClip;

    private bool skipCurrentLine;
    private bool directorTalking;
    private float directorAnimationClock;
    private int directorTalkFrame;
    private bool hologramVisible;
    private float hologramFade;
    private float hologramAnimationClock;
    private Coroutine sequence;
    private AudioSource scanSource;
    private Coroutine scanSweep;

    private static readonly Vector2 HologramPosition = new(-410f, 48f);
    private static readonly Vector2 HologramSize = new(360f, 340f);

    private void Awake()
    {
        ValidateReferences();
        roomImage.sprite = roomDoorFrames.Length > 0 ? roomDoorFrames[0] : null;
        directorImage.gameObject.SetActive(false);
        monitorGroup.alpha = 0f;
        hologramVisible = false;
        hologramFade = 0f;
        subtitleGroup.alpha = 0f;
        blackOverlay.alpha = 1f;
        scanline.gameObject.SetActive(false);
        if (hologramScanline != null)
        {
            hologramScanline.gameObject.SetActive(false);
        }

        scanSource = gameObject.AddComponent<AudioSource>();
        scanSource.playOnAwake = false;
        scanSource.loop = false;
        scanSource.spatialBlend = 0f;
        scanSource.outputAudioMixerGroup = effectsSource != null ? effectsSource.outputAudioMixerGroup : null;
    }

    private void Start()
    {
        sequence = StartCoroutine(PlaySequence());
    }

    private void Update()
    {
        ReadSkipInput();
        AnimateDirectorTalking();
        AnimateHologram();
    }

    private void ValidateReferences()
    {
        if (voiceClips == null || voiceClips.Length != Lines.Length)
        {
            Debug.LogError($"Intro cutscene needs exactly {Lines.Length} voice clips in script order.", this);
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

            voiceSource.Stop();
            effectsSource.Stop();
            StopScan();
            StartCoroutine(FinishCutscene());
        }
    }

    private IEnumerator PlaySequence()
    {
        subtitleGroup.alpha = 1f;
        effectsSource.PlayOneShot(bootUpClip);

        for (int index = 0; index < Lines.Length; index++)
        {
            yield return PrepareLine(index);
            yield return PlayLine(index);
            CompleteLine(index);
            yield return new WaitForSeconds(lineGapSeconds);
        }

        subtitleGroup.alpha = 0f;
        directorTalking = false;
        SetHologramVisible(false);
        effectsSource.PlayOneShot(directorDescentClip);
        yield return new WaitForSeconds(0.2f);
        yield return AnimateSprites(directorImage, directorDescendFrames, true, directorRetractionFramesPerSecond);
        yield return SlideDirectorIntoCeiling(directorRetractionSlideSeconds);
        directorImage.gameObject.SetActive(false);
        directorImage.rectTransform.anchoredPosition = Vector2.zero;

        yield return new WaitForSeconds(0.25f);
        effectsSource.PlayOneShot(doorOpeningClip);
        yield return AnimateSprites(roomImage, roomDoorFrames, false, doorFramesPerSecond);
        yield return new WaitForSeconds(0.8f);
        yield return FinishCutscene();
    }

    private IEnumerator PrepareLine(int index)
    {
        switch (index)
        {
            case 0:
                yield return FadeCanvasGroup(blackOverlay, 1f, 0.88f, 0.25f);
                break;
            case 1:
                yield return FadeCanvasGroup(blackOverlay, blackOverlay.alpha, 0.62f, 0.45f);
                break;
            case 2:
                if (environmentalScanClip != null)
                {
                    scanSource.PlayOneShot(environmentalScanClip, 0.4f);
                }
                scanline.gameObject.SetActive(true);
                float scanDuration = environmentalScanClip != null ? environmentalScanClip.length : 1.25f;
                scanSweep = StartCoroutine(SweepScanline(scanDuration));
                yield return FadeCanvasGroup(blackOverlay, blackOverlay.alpha, 0f, 1.15f);
                break;
            case 6:
                effectsSource.PlayOneShot(directorDescentClip);
                directorImage.sprite = directorDescendFrames[0];
                directorImage.rectTransform.anchoredPosition = Vector2.up * directorRetractionDistance;
                directorImage.gameObject.SetActive(true);
                yield return SlideDirectorFromCeiling(directorDescentSlideSeconds);
                yield return AnimateSprites(directorImage, directorDescendFrames, false, directorDescentFramesPerSecond);
                effectsSource.PlayOneShot(activationChirpClip);
                ShowDiagnostics("DEPLOYMENT UNIT\nALPHA // DETECTED");
                break;
            case 7:
                ShowDiagnostics("OPTICAL  [ OK ]\nMOTOR    [ OK ]\nCOGNITIVE[ ... ]");
                break;
            case 8:
                ShowDiagnostics("SUPERVISORY INTERFACE\nDIRECTOR // ONLINE");
                break;
            case 15:
                ShowHologramImage(facilityMapSprite);
                break;
            case 16:
                ShowHologramImage(fieldGuideSprite);
                break;
        }
    }

    private void ShowHologramImage(Sprite sprite)
    {
        monitorText.gameObject.SetActive(false);
        if (sprite != null)
        {
            monitorMapImage.sprite = sprite;
        }

        monitorMapImage.gameObject.SetActive(true);
        SetHologramVisible(true);
    }

    private IEnumerator PlayLine(int index)
    {
        DialogueLine line = Lines[index];
        speakerText.text = line.Speaker;
        speakerText.color = SpeakerColor(line.Speaker);
        subtitleText.text = line.Text;
        skipCurrentLine = false;
        directorTalking = line.Speaker == "DIRECTOR";

        AudioClip clip = voiceClips != null && index < voiceClips.Length ? voiceClips[index] : null;
        if (clip != null)
        {
            voiceSource.clip = clip;
            voiceSource.Play();
            while (voiceSource.isPlaying && !skipCurrentLine)
            {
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
        if (directorImage.gameObject.activeSelf && directorDescendFrames.Length > 0)
        {
            directorImage.sprite = directorDescendFrames[^1];
        }
    }

    private void CompleteLine(int index)
    {
        if (index == 8)
        {
            SetHologramVisible(false);
        }
        else if (index == 17)
        {
            SetHologramVisible(false);
        }
    }

    private void ShowDiagnostics(string text)
    {
        monitorMapImage.gameObject.SetActive(false);
        monitorText.gameObject.SetActive(true);
        monitorText.text = text;
        SetHologramVisible(true);
    }

    private void SetHologramVisible(bool visible)
    {
        hologramVisible = visible;
        RectTransform hologram = monitorGroup.GetComponent<RectTransform>();
        hologram.anchoredPosition = HologramPosition;
        hologram.sizeDelta = HologramSize;

        if (hologramScanline != null)
        {
            hologramScanline.gameObject.SetActive(visible);
        }
    }

    private void AnimateHologram()
    {
        float fadeTarget = hologramVisible ? 1f : 0f;
        hologramFade = Mathf.MoveTowards(hologramFade, fadeTarget, Time.deltaTime * 5f);
        monitorGroup.alpha = hologramFade;

        if (!hologramVisible)
        {
            return;
        }

        hologramAnimationClock += Time.deltaTime;
        float flicker = 0.9f + Mathf.Sin(hologramAnimationClock * 23f) * 0.035f + Mathf.Sin(hologramAnimationClock * 53f) * 0.015f;
        monitorGroup.alpha = hologramFade * Mathf.Clamp01(flicker);

        RectTransform hologram = monitorGroup.GetComponent<RectTransform>();
        hologram.anchoredPosition = HologramPosition + new Vector2(0f, Mathf.Sin(hologramAnimationClock * 2.4f) * 2.5f);

        if (hologramScanline != null)
        {
            float sweep = Mathf.Repeat(hologramAnimationClock * 0.38f, 1f);
            hologramScanline.anchorMin = new Vector2(0f, sweep);
            hologramScanline.anchorMax = new Vector2(1f, sweep);
            hologramScanline.anchoredPosition = Vector2.zero;
        }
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
        float frameDuration = 1f / Mathf.Max(1f, directorFramesPerSecond);
        if (directorAnimationClock < frameDuration)
        {
            return;
        }

        directorAnimationClock -= frameDuration;
        directorTalkFrame = (directorTalkFrame + 1) % directorTalkFrames.Length;
        directorImage.sprite = directorTalkFrames[directorTalkFrame];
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

    private IEnumerator SlideDirectorIntoCeiling(float duration)
    {
        RectTransform director = directorImage.rectTransform;
        Vector2 start = director.anchoredPosition;
        Vector2 end = start + Vector2.up * directorRetractionDistance;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, duration));
            float eased = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
            director.anchoredPosition = Vector2.LerpUnclamped(start, end, eased);
            yield return null;
        }

        director.anchoredPosition = end;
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

    private IEnumerator SweepScanline(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float travel = Mathf.PingPong(elapsed / Mathf.Max(0.1f, scanlineTravelSeconds), 1f);
            float verticalAnchor = 1f - travel;
            scanline.anchorMin = new Vector2(0f, verticalAnchor);
            scanline.anchorMax = new Vector2(1f, verticalAnchor);
            scanline.anchoredPosition = Vector2.zero;
            yield return null;
        }

        scanline.gameObject.SetActive(false);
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

        if (scanline != null)
        {
            scanline.gameObject.SetActive(false);
        }
    }

    private static IEnumerator FadeCanvasGroup(CanvasGroup group, float from, float to, float duration)
    {
        float elapsed = 0f;
        group.alpha = from;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }

        group.alpha = to;
    }

    private IEnumerator FinishCutscene()
    {
        subtitleGroup.alpha = 0f;
        yield return FadeCanvasGroup(blackOverlay, blackOverlay.alpha, 1f, 0.65f);

        if (Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            SceneTransition.Load(nextSceneName);
        }
        else
        {
            Debug.LogWarning($"Intro cutscene completed, but scene '{nextSceneName}' is not in Build Settings.", this);
        }
    }
}
