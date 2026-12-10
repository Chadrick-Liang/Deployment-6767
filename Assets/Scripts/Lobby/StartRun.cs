using UnityEngine;
using System.Collections;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// Lobby pad that starts a run: press E in range to play the teleport-out animation and load MainMap.
/// Also resets the run when the lobby loads. It runs before every other script so the lobby
/// Player's Awake already sees a fresh run (no skills, level 1).
/// </summary>
[DefaultExecutionOrder(-1000)]
public class StartRun : MonoBehaviour
{
    [Tooltip("'[E] to ...' prompt shown while the player is in range (like the Chest's 'Instructions'). " +
             "If left empty, a child named 'Instructions' is used.")]
    public GameObject promptText;
    public GameObject player;
    public Animator animator;
    private GameObject gameObjectWeapon;

    private bool playerInRange;

    void Awake()
    {
        // Must run before the Player's Awake, which reads CurrentRun.PlayerProgress.
        CurrentRun.StartNew();   // fresh progress, same weapon (the loop count is kept)
    }

    void Start()
    {
        if (promptText == null)
        {
            Transform t = transform.Find("Instructions");
            if (t != null) promptText = t.gameObject;
            else Debug.LogWarning($"[{GetType().Name}] No prompt assigned on '{name}'.", this);
        }
        if (promptText != null) promptText.SetActive(false);
        Transform weapon = player.transform.Find("Weapon");
        if (weapon != null)
        {
            gameObjectWeapon = weapon.gameObject;
        }
    }

    void Update()
    {
        if (playerInRange && !PauseController.BlockGameplayInput &&
            Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            Debug.Log("E was pressed");
            PlayAndWait("TeleportOut");
        }
    }

    public void PlayAndWait(string triggerName)
    {
        StartCoroutine(WaitForAnimation(triggerName));
    }

    private IEnumerator WaitForAnimation(string triggerName)
    {
        gameObjectWeapon.SetActive(false);
        animator.SetTrigger(triggerName);
        Debug.Log("animation should've started");

        // Wait one frame for the Animator to enter the new state, then for the animation.
        yield return null;

        yield return new WaitForSeconds(1.1f);

        Debug.Log("Animation finished!");
        CurrentRun.StartNew();   // fresh progress, same weapon (the loop count is kept)
        SceneTransition.Load("MainMap");
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        playerInRange = true;
        RefreshPrompt();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        playerInRange = false;
        RefreshPrompt();
    }

    private void RefreshPrompt()
    {
        if (promptText != null) promptText.SetActive(playerInRange);
    }
}
