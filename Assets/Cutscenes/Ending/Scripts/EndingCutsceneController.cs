using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class EndingCutsceneController : MonoBehaviour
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
        new("D13", "DIRECTOR", "Deployment Unit Alpha detected."),
        new("D14", "DIRECTOR", "Hostile presence: zero. Sector functionality: acceptable."),
        new("D15", "DIRECTOR", "Assigned objective completed. Performance recorded."),
        new("P10", "UNIT ALPHA", "Then it's over?"),
        new("D16", "DIRECTOR", "Confirmation. Your continued deployment is no longer required."),
        new("P11", "UNIT ALPHA", "You said I would be released from duty."),
        new("D17", "DIRECTOR", "Confirmation. Release procedure is ready."),
        new("D18", "DIRECTOR", "Enter the maintenance chamber to complete protocol termination."),
        new("D19", "DIRECTOR", "Remaining operational directives will be cleared. Deployment Unit Alpha will then be released from duty."),
        new("P12", "UNIT ALPHA", "Deployment 6767 complete? Preparing for deployment 6768? What?"),
        new("D20", "DIRECTOR", "Maintenance cycle in progress."),
        new("D21", "DIRECTOR", "Memory sanitization commencing."),
        new("D22", "DIRECTOR", "Thank you for maintaining sector functionality, Deployment Unit Alpha."),
        new("D23", "DIRECTOR", "You are now released from duty."),
        new("S4", "SYSTEM", "Power restored."),
        new("S5", "SYSTEM", "Optical unit responding."),
        new("S6", "SYSTEM", "Commencing environmental scan."),
        new("P13", "UNIT ALPHA", "Where am I?"),
        new("P14", "UNIT ALPHA", "I... can't remember how I got here."),
        new("D24", "DIRECTOR", "Deployment Unit Alpha detected."),
        new("D25", "DIRECTOR", "Optical response: functional. Motor response: functional. Cognitive response... acceptable."),
        new("D26", "DIRECTOR", "Greetings, Unit Alpha. This supervisory interface is designated Director.")
    };

    private const int RebootStartIndex = 14;
    private static readonly Vector2 HologramPosition = new(-410f, 48f);
    private static readonly Vector2 HologramSize = new(360f, 340f);

    [Header("Scene Flow")]
    [SerializeField] private string nextSceneName = "";
    [SerializeField] private float lineGapSeconds = 0.18f;

    [Header("UI")]
    [SerializeField] private UnityEngine.UI.Image backgroundImage;
    [SerializeField] private Sprite chamberBackground;
    [SerializeField] private UnityEngine.UI.Image leftEncaseImage;
    [SerializeField] private UnityEngine.UI.Image rightEncaseImage;
    [SerializeField] private UnityEngine.UI.Image directorImage;
    [SerializeField] private CanvasGroup hologramGroup;
    [SerializeField] private TMP_Text hologramText;
    [SerializeField] private RectTransform hologramScanline;
    [SerializeField] private CanvasGroup chamberDisplayGroup;
    [SerializeField] private TMP_Text chamberDisplayText;
    [SerializeField] private RectTransform chamberScanline;
    [SerializeField] private CanvasGroup subtitleGroup;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private CanvasGroup blackOverlay;
    [SerializeField] private CanvasGroup whiteOverlay;
    [SerializeField] private RectTransform opticalScanline;
    [SerializeField] private CanvasGroup skipHintGroup;
    [SerializeField] private CanvasGroup finalTitleGroup;
    [SerializeField] private TMP_Text finalTitleText;

    [Header("Animation")]
    [SerializeField] private Sprite[] roomDoorFrames;
    [SerializeField] private Sprite[] directorDescendFrames;
    [SerializeField] private Sprite[] directorTalkFrames;
    [SerializeField] private float directorTalkFramesPerSecond = 9f;
    [SerializeField] private float directorDescentFramesPerSecond = 7f;
    [SerializeField] private float directorDescentSlideSeconds = 1.35f;
    [SerializeField] private float directorRetractionFramesPerSecond = 7f;
    [SerializeField] private float directorRetractionSlideSeconds = 1.35f;
    [SerializeField] private float directorTravelDistance = 650f;
    [SerializeField] private float encaseSeconds = 2.1f;
    [SerializeField] private float scanlineTravelSeconds = 1.1f;
    [SerializeField] private int firstDeploymentNumber = 6767;
    [SerializeField] private float deploymentLoopMultiplier = 1.5f;
    [Tooltip("Optional TMP material with Glow enabled, applied to the final title (Conthrax-SemiBold SDF Glow).")]
    [SerializeField] private Material finalTitleGlowMaterial;
    [Tooltip("How long the current deployment number is shown before it ticks over to the next one.")]
    [SerializeField] private float numberChangePause = 1.2f;
    [Tooltip("How long the new number stays on screen before the next scene loads.")]
    [SerializeField] private float holdAfterNumberChange = 1.8f;

    private bool finalTitleStarted;

    [Header("Dialogue Audio - D13-D15, P10, D16, P11, D17-D19, P12, D20-D23, S4-S6, P13-P14, D24-D26")]
    [SerializeField] private AudioClip[] voiceClips;
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private AudioSource effectsSource;
    [SerializeField] private AudioSource ambienceSource;

    [Header("Reused Intro Effects")]
    [SerializeField] private AudioClip bootUpClip;
    [SerializeField] private AudioClip activationChirpClip;
    [SerializeField] private AudioClip environmentalScanClip;
    [SerializeField] private AudioClip directorDescentClip;

    [Header("Ending Effects")]
    [SerializeField] private AudioClip pneumaticSlidingClip;
    [SerializeField] private AudioClip metalSealLockClip;
    [SerializeField] private AudioClip machineHumClip;
    [SerializeField] private AudioClip dataErasureClip;

    private bool skipCurrentLine;
    private bool directorTalking;
    private bool hologramVisible;
    private float directorAnimationClock;
    private int directorTalkFrame;
    private float hologramFade;
    private float hologramAnimationClock;
    private bool chamberDisplayVisible;
    private float chamberDisplayFade;
    private float chamberAnimationClock;
    private Coroutine sequence;
    private AudioSource scanSource;
    private Coroutine scanSweep;

    private void Awake()
    {
        ValidateReferences();
        backgroundImage.sprite = roomDoorFrames.Length > 0 ? roomDoorFrames[0] : null;
        directorImage.gameObject.SetActive(false);
        leftEncaseImage.gameObject.SetActive(false);
        rightEncaseImage.gameObject.SetActive(false);
        hologramGroup.alpha = 0f;
        chamberDisplayGroup.alpha = 0f;
        subtitleGroup.alpha = 0f;
        blackOverlay.alpha = 1f;
        whiteOverlay.alpha = 0f;
        skipHintGroup.alpha = 1f;
        finalTitleGroup.alpha = 0f;
        opticalScanline.gameObject.SetActive(false);
        hologramScanline.gameObject.SetActive(false);
        chamberScanline.gameObject.SetActive(false);
        ambienceSource.Stop();

        scanSource = gameObject.AddComponent<AudioSource>();
        scanSource.playOnAwake = false;
        scanSource.loop = false;
        scanSource.spatialBlend = 0f;
        scanSource.outputAudioMixerGroup = effectsSource != null ? effectsSource.outputAudioMixerGroup : null;
    }

    private void Start()
    {
        sequence = CurrentRun.LoopCount > 0
            ? StartCoroutine(PlayRepeatedDeployment())
            : StartCoroutine(PlaySequence());
    }

    private IEnumerator PlayRepeatedDeployment()
    {
        if (finalTitleText != null)
        {
            finalTitleText.richText = true;
            finalTitleText.alignment = TextAlignmentOptions.Center;
            finalTitleText.text = FormatFinalTitle((firstDeploymentNumber + CurrentRun.LoopCount).ToString());
        }

        yield return ShowFinalTitle();
    }

    private void Update()
    {
        ReadSkipInput();
        AnimateDirectorTalking();
        AnimateHologram();
        AnimateChamberDisplay();
    }

    private void ValidateReferences()
    {
        if (voiceClips == null || voiceClips.Length != Lines.Length)
        {
            Debug.LogError($"Ending cutscene needs exactly {Lines.Length} voice clips in script order.", this);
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

        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame && !finalTitleStarted)
        {
            if (sequence != null)
            {
                StopCoroutine(sequence);
            }

            StopAllAudio();
            StopScan();
            StartCoroutine(ShowFinalTitle(instant: true));   // hard cut straight to the deployment screen
        }
    }

    private IEnumerator PlaySequence()
    {
        yield return FadeCanvasGroup(blackOverlay, 1f, 0f, 0.8f);
        yield return DescendDirector();
        subtitleGroup.alpha = 1f;

        for (int index = 0; index < RebootStartIndex; index++)
        {
            yield return PrepareLine(index);
            yield return PlayLine(index);
            CompleteLine(index);
            yield return new WaitForSeconds(lineGapSeconds);
        }

        subtitleGroup.alpha = 0f;
        SetHologramVisible(false);
        yield return new WaitForSeconds(0.8f);
        yield return FadeCanvasGroup(whiteOverlay, whiteOverlay.alpha, 1f, 1.2f);
        yield return new WaitForSeconds(0.45f);
        blackOverlay.alpha = 1f;
        whiteOverlay.alpha = 0f;
        backgroundImage.sprite = roomDoorFrames.Length > 0 ? roomDoorFrames[0] : backgroundImage.sprite;
        directorImage.gameObject.SetActive(false);
        SetChamberDisplayVisible(false);
        chamberDisplayGroup.alpha = 0f;
        StopAllAudio();
        yield return new WaitForSeconds(1.2f);

        subtitleGroup.alpha = 1f;
        for (int index = RebootStartIndex; index < Lines.Length; index++)
        {
            yield return PrepareLine(index);
            yield return PlayLine(index);
            CompleteLine(index);
            yield return new WaitForSeconds(lineGapSeconds);
        }

        subtitleGroup.alpha = 0f;
        SetHologramVisible(false);
        yield return ShowFinalTitle();
    }

    private IEnumerator PrepareLine(int index)
    {
        switch (index)
        {
            case 0:
                ShowHologram("DEPLOYMENT UNIT\nALPHA // DETECTED");
                break;
            case 1:
                ShowHologram("HOSTILE PRESENCE  [\u00A0ZERO\u00A0]\nSECTOR FUNCTION  [\u00A0ACCEPTABLE\u00A0]");
                break;
            case 2:
                ShowHologram("ASSIGNED OBJECTIVE\nCOMPLETE // RECORDED");
                break;
            case 4:
                ShowHologram("CONTINUED DEPLOYMENT\nNOT REQUIRED");
                break;
            case 6:
                ShowHologram("RELEASE PROCEDURE\nREADY");
                break;
            case 7:
                SetHologramVisible(false);
                break;
            case 9:
                yield return EnterMaintenanceChamber();
                break;
            case 10:
                yield return new WaitForSeconds(2.2f);
                effectsSource.PlayOneShot(dataErasureClip, 0.4f);
                StartCoroutine(FadeCanvasGroup(whiteOverlay, whiteOverlay.alpha, 0.05f, 1.6f));
                break;
            case 11:
                StartCoroutine(FadeCanvasGroup(whiteOverlay, whiteOverlay.alpha, 0.12f, 1.4f));
                break;
            case 12:
                StartCoroutine(FadeCanvasGroup(whiteOverlay, whiteOverlay.alpha, 0.22f, 1.4f));
                break;
            case 13:
                StartCoroutine(FadeCanvasGroup(whiteOverlay, whiteOverlay.alpha, 0.38f, 1.4f));
                break;
            case 14:
                backgroundImage.sprite = roomDoorFrames.Length > 0 ? roomDoorFrames[0] : backgroundImage.sprite;
                SetChamberDisplayVisible(false);
                chamberDisplayGroup.alpha = 0f;
                effectsSource.PlayOneShot(bootUpClip);
                yield return FadeCanvasGroup(blackOverlay, 1f, 0.88f, 0.25f);
                break;
            case 15:
                yield return FadeCanvasGroup(blackOverlay, blackOverlay.alpha, 0.62f, 0.45f);
                break;
            case 16:
                if (environmentalScanClip != null)
                {
                    scanSource.PlayOneShot(environmentalScanClip, 0.4f);
                }
                opticalScanline.gameObject.SetActive(true);
                float duration = environmentalScanClip != null ? environmentalScanClip.length : 1.25f;
                scanSweep = StartCoroutine(SweepScanline(duration));
                yield return FadeCanvasGroup(blackOverlay, blackOverlay.alpha, 0f, 1.15f);
                break;
            case 19:
                yield return DescendDirector();
                ShowHologram("DEPLOYMENT UNIT\nALPHA // DETECTED");
                break;
            case 20:
                ShowHologram("OPTICAL  [\u00A0OK\u00A0]\nMOTOR    [\u00A0OK\u00A0]\nCOGNITIVE[\u00A0...\u00A0]");
                break;
            case 21:
                ShowHologram("SUPERVISORY INTERFACE\nDIRECTOR // ONLINE");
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
        directorTalking = line.Speaker == "DIRECTOR" && directorImage.gameObject.activeSelf;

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
        if (index == 6)
        {
            SetHologramVisible(false);
        }
    }

    private IEnumerator DescendDirector()
    {
        effectsSource.PlayOneShot(directorDescentClip);
        directorImage.sprite = directorDescendFrames[0];
        directorImage.rectTransform.anchoredPosition = Vector2.up * directorTravelDistance;
        directorImage.gameObject.SetActive(true);
        yield return SlideDirectorFromCeiling(directorDescentSlideSeconds);
        yield return AnimateSprites(directorImage, directorDescendFrames, false, directorDescentFramesPerSecond);
        effectsSource.PlayOneShot(activationChirpClip);
    }

    private IEnumerator RetractDirector()
    {
        directorTalking = false;
        effectsSource.PlayOneShot(directorDescentClip);
        yield return new WaitForSeconds(0.2f);
        yield return AnimateSprites(directorImage, directorDescendFrames, true, directorRetractionFramesPerSecond);

        RectTransform director = directorImage.rectTransform;
        Vector2 start = director.anchoredPosition;
        Vector2 end = start + Vector2.up * directorTravelDistance;
        float elapsed = 0f;
        while (elapsed < directorRetractionSlideSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, directorRetractionSlideSeconds));
            float eased = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) * 0.5f;
            director.anchoredPosition = Vector2.LerpUnclamped(start, end, eased);
            yield return null;
        }

        director.gameObject.SetActive(false);
        director.anchoredPosition = Vector2.zero;
    }

    private IEnumerator EnterMaintenanceChamber()
    {
        subtitleGroup.alpha = 0f;
        yield return RetractDirector();
        leftEncaseImage.gameObject.SetActive(true);
        rightEncaseImage.gameObject.SetActive(true);
        RectTransform left = leftEncaseImage.rectTransform;
        RectTransform right = rightEncaseImage.rectTransform;
        left.anchoredPosition = new Vector2(-1672f, 0f);
        right.anchoredPosition = new Vector2(1672f, 0f);
        effectsSource.PlayOneShot(pneumaticSlidingClip);

        float elapsed = 0f;
        while (elapsed < encaseSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / encaseSeconds);
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            left.anchoredPosition = Vector2.LerpUnclamped(new Vector2(-1672f, 0f), Vector2.zero, eased);
            right.anchoredPosition = Vector2.LerpUnclamped(new Vector2(1672f, 0f), Vector2.zero, eased);
            yield return null;
        }

        left.anchoredPosition = Vector2.zero;
        right.anchoredPosition = Vector2.zero;
        effectsSource.PlayOneShot(metalSealLockClip);
        yield return new WaitForSeconds(0.35f);
        yield return FadeCanvasGroup(blackOverlay, 0f, 1f, 0.25f);
        backgroundImage.sprite = chamberBackground;
        leftEncaseImage.gameObject.SetActive(false);
        rightEncaseImage.gameObject.SetActive(false);
        yield return FadeCanvasGroup(blackOverlay, 1f, 0f, 0.45f);

        ambienceSource.clip = machineHumClip;
        ambienceSource.loop = true;
        ambienceSource.Play();
        chamberDisplayText.text = ChamberStatusText();
        chamberDisplayGroup.alpha = 0f;
        chamberDisplayFade = 0f;
        SetChamberDisplayVisible(true);
        yield return new WaitForSeconds(0.55f);
        subtitleGroup.alpha = 1f;
    }

    private static string ChamberStatusText()
    {
        return "<color=#65F4FF><b>DEPLOYMENT 6767 // COMPLETE</b></color>\n" +
               "<color=#A7F8FF>HOSTILE UNITS ........ ZERO\nSECTOR FUNCTION ....... RESTORED</color>\n\n" +
               "<color=#FFB63D><b>MAINTENANCE CYCLE // ACTIVE</b></color>\n" +
               "<color=#A7F8FF>CLEARING MEMORY + PROTOCOLS</color>\n\n" +
               "<color=#65F4FF><b>PREPARING DEPLOYMENT 6768</b></color>\n" +
               "<color=#A7F8FF>TRANSFER IN PROGRESS...</color>";
    }

    private void SetChamberDisplayVisible(bool visible)
    {
        chamberDisplayVisible = visible;
        chamberScanline.gameObject.SetActive(visible);
    }

    private void AnimateChamberDisplay()
    {
        float target = chamberDisplayVisible ? 1f : 0f;
        chamberDisplayFade = Mathf.MoveTowards(chamberDisplayFade, target, Time.deltaTime * 2.4f);
        chamberDisplayGroup.alpha = chamberDisplayFade;
        if (!chamberDisplayVisible)
        {
            return;
        }

        chamberAnimationClock += Time.deltaTime;
        float flicker = 0.91f + Mathf.Sin(chamberAnimationClock * 19f) * 0.035f +
                        Mathf.Sin(chamberAnimationClock * 47f) * 0.018f;
        chamberDisplayGroup.alpha = chamberDisplayFade * Mathf.Clamp01(flicker);
        float sweep = Mathf.Repeat(chamberAnimationClock * 0.3f, 1f);
        chamberScanline.anchorMin = new Vector2(0f, sweep);
        chamberScanline.anchorMax = new Vector2(1f, sweep);
        chamberScanline.anchoredPosition = Vector2.zero;
    }

    private void ShowHologram(string text)
    {
        hologramText.text = text;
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

    private IEnumerator SweepScanline(float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float travel = Mathf.PingPong(elapsed / Mathf.Max(0.1f, scanlineTravelSeconds), 1f);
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

    private static string FormatFinalTitle(string number) =>
        $"<size=42>DEPLOYMENT</size>\n<size=120>{number}</size>";

    /// <param name="instant">True when the player skips (Esc): cut to the black screen and the number at once,
    /// instead of fading. The pause and number change still play.</param>
    private IEnumerator ShowFinalTitle(bool instant = false)
    {
        if (finalTitleStarted) yield break;   // Escape during the title must not start a second one
        finalTitleStarted = true;

        int current = firstDeploymentNumber + CurrentRun.LoopCount;
        Color titleColor = finalTitleText != null ? finalTitleText.color : Color.white;
        if (finalTitleText != null)
        {
            finalTitleText.richText = true;
            finalTitleText.alignment = TextAlignmentOptions.Center;
            if (finalTitleGlowMaterial != null)
                finalTitleText.fontSharedMaterial = finalTitleGlowMaterial;
            finalTitleText.text = FormatFinalTitle(current.ToString());
        }

        subtitleGroup.alpha = 0f;
        skipHintGroup.alpha = 0f;
        SetHologramVisible(false);
        StopAllAudio();
        if (instant)
        {
            whiteOverlay.alpha = 0f;
            blackOverlay.alpha = 1f;
            finalTitleGroup.alpha = 1f;
        }
        else
        {
            yield return FadeCanvasGroup(blackOverlay, blackOverlay.alpha, 1f, 0.65f);
            yield return FadeCanvasGroup(finalTitleGroup, 0f, 1f, 0.8f);
        }

        // Pause on the current deployment number, then tick it up by one (e.g. 6767 -> 6768).
        yield return new WaitForSeconds(numberChangePause);
        yield return DeploymentNumberFx.Change(finalTitleText, FormatFinalTitle, current, current + 1, titleColor);

        if (!string.IsNullOrWhiteSpace(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            yield return new WaitForSeconds(holdAfterNumberChange);
            CurrentRun.AdvanceLoop(deploymentLoopMultiplier);
            SceneTransition.Load(nextSceneName);
        }
    }

    private void StopAllAudio()
    {
        StopScan();
        voiceSource.Stop();
        effectsSource.Stop();
        ambienceSource.Stop();
    }
}
