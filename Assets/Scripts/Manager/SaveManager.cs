using System;
using System.IO;
using UnityEngine;

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance { get; private set; }

    public SaveData Data { get; private set; }

    /// <summary>
    /// Returns the SaveManager, creating one if there is none (e.g. when starting a later scene in the editor).
    /// Normally the Lobby's one carries over with DontDestroyOnLoad.
    /// </summary>
    public static SaveManager GetOrCreate()
    {
        if (Instance != null)
            return Instance;

        // While quitting, the SaveManager may already be destroyed as other objects shut down.
        // Don't make a new one then (Unity warns about objects not cleaned up); the destroyed
        // one's data is still readable, so return that.
        if (quitting)
            return ReferenceEquals(Instance, null) ? null : Instance;

        new GameObject("SaveManager").AddComponent<SaveManager>(); // Awake sets Instance and loads the save
        return Instance;
    }

    private static bool quitting;

    // Statics survive play sessions when domain reload is off. Also starts watching for quitting.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        quitting = false;
        Application.quitting -= OnQuitting;
        Application.quitting += OnQuitting;
    }

    private static void OnQuitting() => quitting = true;

    /// <summary>Where the save file lives (also used to edit it while the game isn't running).</summary>
    public static string SaveFilePath =>
        Path.Combine(Application.persistentDataPath, "playerdata.json");

    private string SavePath => SaveFilePath;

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
            if (Data.upgrades == null) Data.upgrades = new System.Collections.Generic.List<SavedUpgrade>();
            if (Data.unlockedColorVariants == null) Data.unlockedColorVariants = new System.Collections.Generic.List<string>();
            if (string.IsNullOrEmpty(Data.selectedColorVariant)) Data.selectedColorVariant = "default";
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

    /// <summary>Replaces the saved lobby upgrades and writes the save file.</summary>
    public void SetUpgrades(System.Collections.Generic.List<SavedUpgrade> upgrades)
    {
        if (Data == null)
            Data = new SaveData();

        Data.upgrades = upgrades ?? new System.Collections.Generic.List<SavedUpgrade>();
        SaveGame();
    }

    /// <summary>Clears every lobby upgrade (everything goes back to tier 1) and writes the save file.</summary>
    public void ResetUpgrades()
    {
        SetUpgrades(new System.Collections.Generic.List<SavedUpgrade>());
    }

    /// <summary>
    /// Same reset, but done directly on the save file while the game isn't running (the Inspector button
    /// in edit mode). The rest of the save is kept. Returns false if there is no save file.
    /// </summary>
    public static bool ResetUpgradesInSaveFile()
    {
        if (!File.Exists(SaveFilePath)) return false;

        try
        {
            SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SaveFilePath)) ?? new SaveData();
            data.upgrades = new System.Collections.Generic.List<SavedUpgrade>();
            File.WriteAllText(SaveFilePath, JsonUtility.ToJson(data, true));
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[SaveManager] Failed to reset upgrades in save file: {e.Message}");
            return false;
        }
    }

    /// <summary>
    /// Extra stat levels from lobby upgrades. Tier 1 is the starting level, so each upgrade adds (tier - 1).
    /// Weapon-specific upgrades only count for the given weapon.
    /// </summary>
    public int GetUpgradeLevels(PlayerStatType stat, UpgradeWeapon weapon)
    {
        if (Data == null || Data.upgrades == null) return 0;

        int levels = 0;
        foreach (SavedUpgrade u in Data.upgrades)
        {
            if (u == null || u.stat != stat || u.tier <= 1) continue;
            if (u.weapon == UpgradeWeapon.Any || u.weapon == weapon) levels += u.tier - 1;
        }
        return levels;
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