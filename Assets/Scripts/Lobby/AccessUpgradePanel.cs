using System;
using UnityEngine;
using UnityEngine.InputSystem;


public class AccessUpgradePanel : MonoBehaviour
{
    public GameObject promptText;
    public GameObject player;
    public GameObject upgradePanel;
    private Boolean upgradePanelActive = false;

    private bool playerInRange;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        promptText.SetActive(false);
        upgradePanel.SetActive(false);
    }

    void Update()
    {
        if (!upgradePanelActive && playerInRange && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            upgradePanel.SetActive(true);
            upgradePanelActive = true;
        }
        else if (upgradePanelActive && playerInRange && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
        {
            upgradePanel.SetActive(false);
            upgradePanelActive = false;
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
    public void BuyUpgrade(int cost)
    {
        if (RAMManager.Instance == null)
        {
            Debug.LogError("[AccessUpgradePanel] No RAMManager found!");
            return;
        }

        if (RAMManager.Instance.TrySpendRAM(cost))
        {
            Debug.Log($"Upgrade bought for {cost} RAM");
            // apply the upgrade here
        }
        else
        {
            Debug.Log("Not enough RAM");
        }
    }
}
