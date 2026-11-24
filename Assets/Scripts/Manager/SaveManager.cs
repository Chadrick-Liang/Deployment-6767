using System;
using System.IO;
using UnityEngine;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    public SaveData Data { get; private set; }

    private string SavePath =>
        Path.Combine(Application.persistentDataPath, "playerdata.json");

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        LoadGame();
    }

    public void LoadGame()
    {
        if (!File.Exists(SavePath))
        {
            Data = new SaveData();
            SaveGame();
            return;
        }

        try
        {
            string json = File.ReadAllText(SavePath);
            Data = JsonUtility.FromJson<SaveData>(json);

            if (Data == null)
                Data = new SaveData();

            Data.ram = Mathf.Max(0, Data.ram);
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveManager] Failed to load save: {e.Message}");
            Data = new SaveData();
        }

        Debug.Log($"[SaveManager] Loaded {Data.ram} RAM.");
    }

    public void SetRAM(int amount)
    {
        if (Data == null)
            Data = new SaveData();

        Data.ram = Mathf.Max(0, amount);
        SaveGame();
    }

    public void SaveGame()
    {
        if (Data == null)
            Data = new SaveData();

        try
        {
            string json = JsonUtility.ToJson(Data, true);
            File.WriteAllText(SavePath, json);
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveManager] Failed to save: {e.Message}");
        }
    }
}