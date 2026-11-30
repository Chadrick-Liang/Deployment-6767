using UnityEngine;
using System.Collections;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class StartRun : MonoBehaviour
{
    public GameObject promptText;
    public GameObject player;
    public Animator animator;
    private GameObject gameObjectWeapon;

    private bool playerInRange;

    void Start()
    {
        CurrentRun.StartNew();   // fresh progress and loop count, same weapon
        promptText.SetActive(false);
        Transform weapon = player.transform.Find("Weapon");
        if (weapon != null)
        {
            gameObjectWeapon = weapon.gameObject;
        }
    }

    void Update()
    {
        if (playerInRange && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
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

        // Wait one frame for the Animator to enter the new state
        yield return null;

        // Wait for the duration of the active animation state
        float duration = animator.GetCurrentAnimatorStateInfo(0).length;
        yield return new WaitForSeconds(1.1f);

        Debug.Log("Animation finished!");
        CurrentRun.StartNew();   // fresh progress and loop count, same weapon
        SceneManager.LoadScene("MainMap");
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
        promptText.SetActive(playerInRange);
    }
}
