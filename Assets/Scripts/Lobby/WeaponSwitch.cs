using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponSwitch : MonoBehaviour
{
    [Tooltip("'[E] to ...' prompt shown while the player is in range (like the Chest's 'Instructions'). " +
             "If left empty, a child named 'Instructions' is used.")]
    public GameObject promptText;
    public GameObject player;   

    private WeaponShoot weapon;
    private bool playerInRange;

    void Start()
    {
        if (promptText == null)
        {
            Transform t = transform.Find("Instructions");
            if (t != null) promptText = t.gameObject;
            else Debug.LogWarning($"[{GetType().Name}] No prompt assigned on '{name}'.", this);
        }
        if (promptText != null) promptText.SetActive(false);
        weapon = player.GetComponentInChildren<WeaponShoot>();

        if (weapon == null)
            Debug.LogError("WeaponShoot not found on player or its children!");
    }

    void Update()
    {
        if (playerInRange && !PauseController.BlockGameplayInput &&
            Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            weapon.SwitchWeapon();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        playerInRange = true;
        Debug.Log("Player in range");
        RefreshPrompt();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;

        playerInRange = false;
        Debug.Log("Player out of range");
        RefreshPrompt();
    }

    private void RefreshPrompt()
    {
        if (promptText != null) promptText.SetActive(playerInRange);
    }
}