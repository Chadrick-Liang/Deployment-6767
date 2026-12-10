using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Scene 3 "Release" (The Final Deployment). Standalone cutscene: the defeated
/// Director hangs and flickers out, the system reports it offline, the sealed gate
/// opens into white light, and the player steps through. Ends on a fade to white
/// into the credits. Mirrors the Intro/Ending coroutine architecture.
/// </summary>
public sealed class ReleaseCutsceneController : MonoBehaviour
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
        new("D39", "DIRECTOR", "Facility functionality... must be... maintained..."),
        new("S7", "SYSTEM", "Facility Director offline."),
        new("S8", "SYSTEM", "External access restored."),
        new("P24", "UNIT ALPHA", "There will be no more deployments. No more procedures. No more cycles."),
        new("P25", "UNIT ALPHA", "It's time to see what's out there.")
    };

    private static readonly Color DirectorLit = new(1f, 1f, 1f, 1f);

    [Header("Scene Flow")]
    [SerializeField] private string nextSceneName = "Lobby";
    [SerializeField] private float lineGapSeconds = 0.25f;

    [Header("Skin Unlock Popup (after the final title)")]
    [Tooltip("Player sprite shown in the unlocked colours, e.g. Player_Idle_0.")]
    [SerializeField] private Sprite skinPreviewSprite;
    [Tooltip("Custom/Sprite Hue Shift (UI): recolours the preview to the unlocked variant.")]
    [SerializeField] private Shader skinPreviewShader;

    [Header("UI")]
    [SerializeField] private UnityEngine.UI.Image backgroundImage;
    [SerializeField] private UnityEngine.UI.Image doorsImage;
    [SerializeField] private UnityEngine.UI.Image directorImage;
    [SerializeField] private CanvasGroup subtitleGroup;
    [SerializeField] private TMP_Text speakerText;
    [SerializeField] private TMP_Text subtitleText;
    [SerializeField] private CanvasGroup blackOverlay;
    [SerializeField] private CanvasGroup whiteOverlay;
    [SerializeField] private CanvasGroup skipHintGroup;
    [SerializeField] private CanvasGroup finalTitleGroup;
    [SerializeField] private TMP_Text finalTitleText;

    [Header("Animation")]
    [SerializeField] private Sprite[] doorOpenFrames;
    [SerializeField] private Sprite[] directorFallFrames;
    [SerializeField] private float doorFramesPerSecond = 7f;
    [SerializeField, Min(0.1f)] private float directorFallFramesPerSecond = 12f;
    [SerializeField, Min(0)] private int directorFallImpactFrame = 17;
    [SerializeField, Min(0f)] private float directorPowerDownImpactSeconds = 5.45f;

    [Header("Dialogue Audio - D39, S7, S8, P24, P25")]
    [SerializeField] private AudioClip[] voiceClips;
    [SerializeField] private AudioSource voiceSource;
    [SerializeField] private AudioSource effectsSource;

    [Header("Effects")]
    [SerializeField] private AudioClip directorPowerDownClip;
    [SerializeField] private AudioClip gateSlideClip;
    [SerializeField] private AudioClip transitionStingClip;

    private bool skipCurrentLine;
    private bool ending;
    private bool directorFlickering;
    private float directorFlickerClock;
    private Coroutine sequence;
    private Coroutine directorFallSequence;

    private void Awake()
    {
        ValidateReferences();
        if (directorFallFrames != null && directorFallFrames.Length > 0)
        {
            directorImage.sprite = directorFallFrames[0];
        }

        directorImage.color = DirectorLit;
        directorImage.rectTransform.localRotation = Quaternion.identity;
        directorImage.rectTransform.sizeDelta = new Vector2(492f, 1000f);
        directorImage.gameObject.SetActive(true);
        doorsImage.gameObject.SetActive(false);
        subtitleGroup.alpha = 0f;
        blackOverlay.alpha = 1f;
        whiteOverlay.alpha = 0f;
        if (skipHintGroup != null)
        {
            skipHintGroup.alpha = 1f;
        }

        finalTitleGroup.alpha = 0f;
    }

    private void Start()
    {
        sequence = StartCoroutine(PlaySequence());
    }

    private void Update()
    {
        ReadSkipInput();
        AnimateDirectorFlicker();
    }

    private void ValidateReferences()
    {
        if (voiceClips == null || voiceClips.Length != Lines.Length)
        {
            Debug.LogError($"Release cutscene needs exactly {Lines.Length} voice clips in script order.", this);
        }
    }

    private void ReadSkipInput()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;

        if ((keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame)) ||
            (mouse != null && mouse.leftButton.wasPressedThisFrame))
        {
            skipCurrentLine = true;
        }

        // Once the ending has started (Esc or the sequence reaching it), Esc must not restart it.
        if (!ending && keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
        {
            if (sequence != null)
            {
                StopCoroutine(sequence);
            }

            if (directorFallSequence != null)
            {
                StopCoroutine(directorFallSequence);
                directorFallSequence = null;
            }

            StopAllAudio();
            StartCoroutine(StepIntoLight());
        }
    }

    private IEnumerator PlaySequence()
    {
        directorFlickering = true;
        yield return FadeCanvasGroup(blackOverlay, 1f, 0f, 1.1f);
        yield return new WaitForSeconds(0.4f);
        subtitleGroup.alpha = 1f;

        for (int index = 0; index < Lines.Length; index++)
        {
            yield return PrepareLine(index);
            yield return PlayLine(index);
            yield return new WaitForSeconds(lineGapSeconds);
        }

        // The sealed gate opens only after the player finishes his final line.
        yield return OpenGate();
        yield return StepIntoLight();
    }

    private IEnumerator PrepareLine(int index)
    {
        switch (index)
        {
            case 0:
                // Run the shutdown recording underneath D39. The fall coroutine
                // waits until its natural-speed impact frame will meet the bang.
                directorFallSequence = StartCoroutine(PlayDirectorFall());
                break;
            case 1:
                // Do not begin S7 until the shutdown effect and fall have finished.
                if (directorFallSequence != null)
                {
                    yield return directorFallSequence;
                    directorFallSequence = null;
                }
                else
                {
                    yield return PlayDirectorFall();
                }

                break;
            case 3:
                // A dedicated defeated animation is not available yet. Remove the
                // powered-down Director without implying a normal retraction.
                directorFlickering = false;
                directorImage.gameObject.SetActive(false);
                break;
        }
    }

    private IEnumerator PlayDirectorFall()
    {
        double powerDownStartedAt = AudioSettings.dspTime;
        bool powerDownPlaying = directorPowerDownClip != null;
        if (powerDownPlaying)
        {
            effectsSource.PlayOneShot(directorPowerDownClip, 0.4f);
        }

        if (directorFallFrames == null || directorFallFrames.Length == 0)
        {
            directorImage.gameObject.SetActive(false);
            yield break;
        }

        float frameDelay = 1f / Mathf.Max(0.1f, directorFallFramesPerSecond);
        int impactFrame = Mathf.Clamp(directorFallImpactFrame, 0, directorFallFrames.Length - 1);
        float animationTimeToImpact = impactFrame * frameDelay;
        float fallPreRoll = powerDownPlaying
            ? Mathf.Max(0f, directorPowerDownImpactSeconds - animationTimeToImpact)
            : 0f;
        if (fallPreRoll > 0f)
        {
            yield return new WaitForSeconds(fallPreRoll);
        }

        directorFlickering = false;
        directorImage.gameObject.SetActive(true);
        directorImage.color = Color.white;
        directorImage.rectTransform.localRotation = Quaternion.identity;
        directorImage.sprite = directorFallFrames[0];

        for (int i = 0; i < directorFallFrames.Length; i++)
        {
            directorImage.sprite = directorFallFrames[i];
            yield return new WaitForSeconds(frameDelay);
        }

        float audioTail = powerDownPlaying
            ? directorPowerDownClip.length - (float)(AudioSettings.dspTime - powerDownStartedAt)
            : 0f;
        if (audioTail > 0f)
        {
            yield return new WaitForSeconds(audioTail);
        }
    }

    private IEnumerator PlayLine(int index)
    {
        DialogueLine line = Lines[index];
        speakerText.text = line.Speaker;
        speakerText.color = SpeakerColor(line.Speaker);
        subtitleText.text = line.Text;
        skipCurrentLine = false;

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
    }

    private IEnumerator OpenGate()
    {
        doorsImage.gameObject.SetActive(true);
        if (doorOpenFrames != null && doorOpenFrames.Length > 0)
        {
            doorsImage.sprite = doorOpenFrames[0];
        }

        if (gateSlideClip != null)
        {
            effectsSource.PlayOneShot(gateSlideClip);
        }

        yield return AnimateSprites(doorsImage, doorOpenFrames, false, doorFramesPerSecond);
        if (doorOpenFrames != null && doorOpenFrames.Length > 0)
        {
            doorsImage.sprite = doorOpenFrames[^1];
        }

        // Light spilling from the doorway brightens the room.
        yield return FadeCanvasGroup(whiteOverlay, 0f, 0.25f, 1.2f);
    }

    private IEnumerator StepIntoLight()
    {
        ending = true;
        subtitleGroup.alpha = 0f;
        if (skipHintGroup != null)
        {
            skipHintGroup.alpha = 0f;
        }

        if (transitionStingClip != null)
        {
            effectsSource.PlayOneShot(transitionStingClip);
        }

        // The player steps through the gate and disappears into the white light.
        yield return FadeCanvasGroup(whiteOverlay, whiteOverlay.alpha, 1f, 2f);
        yield return new WaitForSeconds(0.8f);
        StopAllAudio();

        if (finalTitleText != null)
        {
            finalTitleText.text = "DEPLOYMENT 6767\nCOMPLETE";
        }

        yield return FadeCanvasGroup(finalTitleGroup, 0f, 1f, 1.1f);
        yield return new WaitForSeconds(3f);

        // Escape Summary: the run's stats, before the skin reward. Needs the GameOverCanvas prefab in this scene.
        // Skipped when the cutscene is played on its own (no won run to show).
        RunStats lastRun = CurrentRun.LastRunStats;
        GameOverUI summary = FindFirstObjectByType<GameOverUI>(FindObjectsInactive.Include);
        if (summary != null && lastRun != null && lastRun.won)
        {
            yield return summary.ShowEscapeSummary(lastRun);
        }
        else if (summary == null)
        {
            Debug.LogWarning("[ReleaseCutscene] No GameOverUI in the scene, so the Escape Summary is skipped.", this);
        }

        // Skin reward from beating the final boss (FinalBossVictory queued it). None if every skin was already owned
        // or the cutscene was played on its own.
        PlayerColorVariants.Variant unlocked = PlayerColorVariants.PendingUnlockPopup;
        PlayerColorVariants.PendingUnlockPopup = null;
        if (unlocked != null)
        {
            TMP_FontAsset font = finalTitleText != null ? finalTitleText.font : null;
            yield return SkinUnlockPopup.Show(unlocked, skinPreviewSprite, skinPreviewShader, font, transform);
        }

        if (!string.IsNullOrWhiteSpace(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            SceneTransition.Load(nextSceneName);
        }
        else
        {
            EndPlaySession();
        }
    }

    private static void EndPlaySession()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void AnimateDirectorFlicker()
    {
        if (!directorFlickering)
        {
            return;
        }

        // Hangs still at a fixed angle; only the lens glow flickers weakly until shutdown.
        // Modulate RGB only (alpha stays 1) so the Director never looks translucent.
        directorFlickerClock += Time.deltaTime;
        float baseGlow = 0.7f + Mathf.Sin(directorFlickerClock * 1.8f) * 0.06f;
        float dropout = Mathf.Sin(directorFlickerClock * 15f) > 0.92f ? 0.55f : 1f;
        float k = Mathf.Clamp01(baseGlow * dropout);
        directorImage.color = new Color(DirectorLit.r * k, DirectorLit.g * k, DirectorLit.b * k, 1f);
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

    private void StopAllAudio()
    {
        if (voiceSource != null) voiceSource.Stop();
        if (effectsSource != null) effectsSource.Stop();
    }
}
