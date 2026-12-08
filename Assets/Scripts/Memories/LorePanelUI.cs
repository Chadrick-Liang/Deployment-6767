using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// The lore pop-up (Canvas > LorePanel). Shows one memory's header / description / picture.
///
///   Chest --OnLoreRequested(memory)--> LorePanelUI  (shows the panel, freezes time)
///   Esc   --> LorePanelUI.Close()   --OnLoreClosed(memory)--> Chest (removes key + glow)
///
/// Put this on an object that stays active (e.g. the Canvas), not on the panel itself,
/// so it keeps listening while the panel is hidden.
/// While the panel is open, Esc closes it instead of opening the pause menu
/// (<see cref="PauseController"/> checks <see cref="ConsumesEscape"/>), and gameplay input is blocked.
/// </summary>
public class LorePanelUI : MonoBehaviour
{
    [Header("Event channels")]
    [Tooltip("Raised by a chest with the memory to show.")]
    [SerializeField] private MemoryEvent loreRequested;
    [Tooltip("Raised when the panel is closed, with the memory that was shown.")]
    [SerializeField] private MemoryEvent loreClosed;
    [Tooltip("Raised true when the panel opens and false when it closes (e.g. hide the minimap, like OnPauseChanged).")]
    [SerializeField] private BoolEvent loreChanged;

    [Header("UI")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text headerText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private Image picture;
    [Tooltip("Optional memory whose popup picture should be rotated to fit its artwork.")]
    [SerializeField] private MemoryData rotatedPictureMemory;
    [SerializeField] private float rotatedPictureAngle = 90f;

    [Tooltip("Stop the game (Time.timeScale = 0) while reading.")]
    [SerializeField] private bool freezeTime = true;

    /// <summary>True while the lore panel is showing.</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>True while open, and on the frame it was closed (so that same Esc press doesn't also pause).</summary>
    public static bool ConsumesEscape => IsOpen || closedFrame == Time.frameCount;

    private static int closedFrame = -1;
    private MemoryData current;
    private float previousTimeScale = 1f;

    private void Awake()
    {
        IsOpen = false;
        closedFrame = -1;
        if (panel != null) panel.SetActive(false);
    }

    private void OnEnable() { if (loreRequested != null) loreRequested.Register(Show); }
    private void OnDisable() { if (loreRequested != null) loreRequested.Unregister(Show); }

    public void Show(MemoryData memory)
    {
        if (memory == null || panel == null) return;
        current = memory;

        if (headerText != null) headerText.text = memory.header;
        if (descriptionText != null) descriptionText.text = memory.description;
        if (picture != null)
        {
            picture.sprite = memory.picture;
            picture.preserveAspect = true;
            picture.rectTransform.localRotation = memory == rotatedPictureMemory
                ? Quaternion.Euler(0f, 0f, rotatedPictureAngle)
                : Quaternion.identity;
            picture.enabled = memory.picture != null;
        }

        panel.SetActive(true);
        bool wasOpen = IsOpen;
        if (!wasOpen && freezeTime)
        {
            previousTimeScale = Time.timeScale;
            Time.timeScale = 0f;
        }
        IsOpen = true;
        if (!wasOpen && loreChanged != null) loreChanged.Raise(true);
    }

    private void Update()
    {
        if (IsOpen && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Close();
    }

    // Other systems also write timeScale; keep it frozen while reading.
    private void LateUpdate()
    {
        if (IsOpen && freezeTime && Time.timeScale != 0f) Time.timeScale = 0f;
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        closedFrame = Time.frameCount;

        if (panel != null) panel.SetActive(false);
        if (freezeTime) Time.timeScale = previousTimeScale;

        MemoryData shown = current;
        current = null;
        if (loreChanged != null) loreChanged.Raise(false);
        if (loreClosed != null) loreClosed.Raise(shown);
    }

    private void OnDestroy()
    {
        // Don't leave the game frozen if the scene unloads while reading.
        if (IsOpen && freezeTime) Time.timeScale = previousTimeScale;
        IsOpen = false;
    }
}
