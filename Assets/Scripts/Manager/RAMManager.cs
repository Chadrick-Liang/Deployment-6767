using System;
using UnityEngine;

public class RAMManager : MonoBehaviour
{
    public static RAMManager Instance { get; private set; }

    public event Action<int> OnRAMChanged;

    public int CurrentRAM { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        if (SaveManager.Instance == null)
        {
            Debug.LogError("[RAMManager] SaveManager not found!");
            return;
        }

        CurrentRAM = SaveManager.Instance.Data.ram;

        OnRAMChanged?.Invoke(CurrentRAM);

        Debug.Log($"[RAMManager] Loaded {CurrentRAM} RAM.");
    }

    public void AddRAM(int amount)
    {
        if (amount <= 0)
            return;

        if (SaveManager.Instance == null)
        {
            Debug.LogError("[RAMManager] SaveManager not found!");
            return;
        }

        CurrentRAM += amount;

        SaveManager.Instance.SetRAM(CurrentRAM);

        OnRAMChanged?.Invoke(CurrentRAM);

        Debug.Log($"[RAMManager] Received {amount} RAM. Total: {CurrentRAM}");
    }

    public void ResetRam()
    {
        if (SaveManager.Instance == null)
        {
            Debug.LogError("[RAMManager] SaveManager not found!");
            return;
        }

        CurrentRAM = 0;
        SaveManager.Instance.SetRAM(CurrentRAM);
        OnRAMChanged?.Invoke(CurrentRAM);
        Debug.Log($"[RAMManager] Reset RAM. Total: {CurrentRAM}");
        
    }

    public bool TrySpendRAM(int amount)
    {
        if (amount <= 0 || CurrentRAM < amount)
            return false;

        if (SaveManager.Instance == null)
        {
            Debug.LogError("[RAMManager] SaveManager not found!");
            return false;
        }

        CurrentRAM -= amount;

        SaveManager.Instance.SetRAM(CurrentRAM);

        OnRAMChanged?.Invoke(CurrentRAM);

        Debug.Log($"[RAMManager] Spent {amount} RAM. Remaining: {CurrentRAM}");

        return true;
    }
}