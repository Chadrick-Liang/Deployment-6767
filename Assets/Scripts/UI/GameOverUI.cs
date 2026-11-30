using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Game Over screen controller. Does NOT build any UI — it only drives UI objects
/// that already exist in the scene hierarchy.
///
/// Setup (all in the Inspector):
///  - Place this on an always-active object (e.g. the Game Over Canvas).
///  - Assign <see cref="panelRoot"/> to the panel that should appear on death
///    (leave that panel GameObject INACTIVE in the scene so it stays hidden).
///  - Wire PlayerHealth.OnDied -> GameOverUI.ShowGameOver() in the player's Inspector.
///  - Wire the Restart Button.onClick -> GameOverUI.Restart().
/// </summary>
public class GameOverUI : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The panel GameObject to activate on death. Keep it inactive in the scene so it starts hidden.")]
    [SerializeField] private GameObject panelRoot;

    [Header("Behaviour")]
    [Tooltip("Delay (real seconds) before the screen appears, so the death animation can play.")]
    [SerializeField] private float showDelay = 1.9f;
    [Tooltip("Freeze the game (Time.timeScale = 0) while the Game Over screen is up.")]
    [SerializeField] private bool pauseOnDeath = true;

    private bool shown;
    private PlayerHealth playerHealth;

    // Subscribe in code so it still works when the player is a prefab instance
    // (a prefab asset can't keep an Inspector reference to this scene object).
    void Start()
    {
        playerHealth = FindFirstObjectByType<PlayerHealth>();
        if (playerHealth != null) playerHealth.OnDied.AddListener(ShowGameOver);
        else Debug.LogWarning("GameOverUI: no PlayerHealth found in the scene.");
    }

    void OnDestroy()
    {
        if (playerHealth != null) playerHealth.OnDied.RemoveListener(ShowGameOver);
    }

    /// <summary>
    /// Shows the Game Over screen. Hook PlayerHealth.OnDied to this method in the Inspector.
    /// </summary>
    public void ShowGameOver()
    {
        if (shown) return;
        shown = true;
        StartCoroutine(ShowRoutine());
    }

    private IEnumerator ShowRoutine()
    {
        // Realtime wait so the delay still elapses even if something paused the game.
        yield return new WaitForSecondsRealtime(showDelay);

        if (panelRoot != null)
            panelRoot.SetActive(true);

        if (pauseOnDeath)
            Time.timeScale = 0f;

        // Make sure the cursor can click the button.
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
    }

    /// <summary>
    /// Reloads the current scene to restart. Hook the Restart Button.onClick to this in the Inspector.
    /// </summary>
    public void Restart()
    {
        // timeScale persists across scene loads, so restore it before reloading.
        Time.timeScale = 1f;
        CurrentRun.StartNew();   // fresh progress and loop count, same weapon
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }
}
