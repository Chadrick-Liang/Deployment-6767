using UnityEngine;
using UnityEngine.InputSystem;

public class WeaponSwitch : MonoBehaviour
{
    public GameObject promptText;
    public GameObject player;   

    private WeaponShoot weapon;
    private bool playerInRange;

    void Start()
    {
        promptText.SetActive(false);
        weapon = player.GetComponentInChildren<WeaponShoot>();

        if (weapon == null)
            Debug.LogError("WeaponShoot not found on player or its children!");
    }

    void Update()
    {
        if (playerInRange && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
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
        promptText.SetActive(playerInRange);
    }
}