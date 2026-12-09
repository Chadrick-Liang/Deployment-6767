using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Esc pauses / resumes the game.
/// Pause: Time.timeScale = 0 (enemies, physics and timers stop), shows the pause panel and
/// raises the OnPauseChanged event (true) so other objects (e.g. the minimap) can react.
/// Resume (Esc again or the Resume button): restores time, hides the panel, raises (false).
///
/// Gameplay scripts that read the keyboard / mouse directly check
/// <see cref="BlockGameplayInput"/> so the player can't dash, aim or fire while paused,
/// or fire from the click that pressed Resume.
/// </summary>
public class PauseController : MonoBehaviour
{
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private BoolEvent pauseChanged;
    [SerializeField] private Toggle godModeToggle;
    [SerializeField] private GameObject skillPanel;
    private BossRoomExit bossRoomExit;

    /// <summary>True while the pause menu is open.</summary>
    public static bool IsPaused { get; private set; }

    /// <summary>True while paused or reading the lore panel, and after resuming until the mouse buttons are released.</summary>
    public static bool BlockGameplayInput => IsPaused || waitForMouseRelease || LorePanelUI.IsOpen || LobbyUpgrades.UpgradeTreePanel.IsOpen;

    private static bool waitForMouseRelease;
    private float previousTimeScale = 1f;

    private void Awake()
    {
        IsPaused = false;
        waitForMouseRelease = false;
        if (pausePanel != null) pausePanel.SetActive(false);

        if (godModeToggle != null)
    {
        // Match the toggle to the current state (God Mode persists between scenes)
        godModeToggle.SetIsOnWithoutNotify(PlayerHealth.GodMode);
        skillPanel.SetActive(PlayerHealth.GodMode);
        godModeToggle.onValueChanged.AddListener(value => PlayerHealth.GodMode = value);
        godModeToggle.onValueChanged.AddListener(value => skillPanel.SetActive(value));
        if (GameObject.Find("Level Generator"))
        {
            bossRoomExit = GameObject.Find("Level Generator").GetComponent<BossRoomExit>();
            godModeToggle.onValueChanged.AddListener(value => bossRoomExit.finalBoss = value);
        }
        
    }
    }

    private void Update()
    {
        if (waitForMouseRelease &&
            (Mouse.current == null ||
             (!Mouse.current.leftButton.isPressed && !Mouse.current.rightButton.isPressed)))
        {
            waitForMouseRelease = false;
        }

        // While the lore panel or the lobby upgrade panel is open, Esc closes that instead.
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame &&
            !LorePanelUI.ConsumesEscape && !LobbyUpgrades.UpgradeTreePanel.ConsumesEscape)
        {
            if (IsPaused) Resume();
            else Pause();
        }
    }

    // Other systems (room transition, skill slowdown) also write timeScale; keep it frozen while paused.
    private void LateUpdate()
    {
        if (IsPaused && Time.timeScale != 0f)
            Time.timeScale = 0f;
    }

    public void Pause()
    {
        if (IsPaused) return;

        // Something else already froze the game (Game Over, skill selection, room transition).
        if (Time.timeScale <= 0.01f) return;

        previousTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        IsPaused = true;

        // Freeze gameplay sounds where they are (boss attacks, footsteps...) so they continue from the same
        // spot on resume instead of running on while paused and seeming cut off. Music and menu sounds
        // set ignoreListenerPause, so they keep playing (dimmed by AudioVolumeSettings).
        AudioListener.pause = true;

        if (pausePanel != null) pausePanel.SetActive(true);
        if (pauseChanged != null) pauseChanged.Raise(true);
    }

    public void Resume()
    {
        if (!IsPaused) return;

        IsPaused = false;
        Time.timeScale = previousTimeScale;
        waitForMouseRelease = true;
        AudioListener.pause = false;

        if (pausePanel != null) pausePanel.SetActive(false);
        if (pauseChanged != null) pauseChanged.Raise(false);
    }

    public void BacktoLobby()
    {
        CurrentRun.StartNew();   // leaving mid-run ends it: skills, level and memories reset (weapon kept)
        SceneTransition.Load("Lobby");
    }

    /// <summary>Quits the game (stops Play mode in the editor). Hooked to the pause menu's Exit Game button.</summary>
    public void QuitGame()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void OnDestroy()
    {
        // Don't leave the game frozen if the scene unloads while paused.
        if (IsPaused) Time.timeScale = previousTimeScale;
        if (IsPaused) AudioListener.pause = false;
        IsPaused = false;
        waitForMouseRelease = false;
    }
}
