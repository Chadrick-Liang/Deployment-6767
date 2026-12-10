using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Feeds the "Custom/Sprite Lit (Mob Ambient)" shader (Materials/MobLit) used by small mobs.
/// Mobs sit on the Default sorting layer to Y-sort with props and the player, so they miss the Enemies
/// layer's brighter Global Light. Each frame this sets _MobAmbientBoost = Enemies light - Default light,
/// so mobs look as if they were on the Enemies layer.
/// Starts itself; nothing to add to a scene.
/// </summary>
public sealed class MobAmbientLight : MonoBehaviour
{
    static readonly int BoostId = Shader.PropertyToID("_MobAmbientBoost");
    const float RescanInterval = 1f;   // global lights can spawn later (rooms, bosses), so re-find them every second

    readonly List<Light2D> globals = new List<Light2D>();
    float nextScan;
    int defaultLayer, enemiesLayer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        var go = new GameObject("[MobAmbientLight]") { hideFlags = HideFlags.HideAndDontSave };
        DontDestroyOnLoad(go);
        go.AddComponent<MobAmbientLight>();
    }

    void Awake()
    {
        defaultLayer = SortingLayer.NameToID("Default");
        enemiesLayer = SortingLayer.NameToID("Enemies");
        SceneManager.sceneLoaded += OnSceneLoaded;
        Rescan();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Shader.SetGlobalVector(BoostId, Vector4.zero);
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Rescan();

    void Rescan()
    {
        globals.Clear();
        foreach (Light2D l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
            if (l.lightType == Light2D.LightType.Global) globals.Add(l);
        nextScan = Time.unscaledTime + RescanInterval;
    }

    void LateUpdate()
    {
        if (Time.unscaledTime >= nextScan) Rescan();

        Color enemies = Ambient(enemiesLayer, out bool hasEnemies);
        Color floor = Ambient(defaultLayer, out _);
        // No Enemies global light in this scene: no boost needed.
        if (!hasEnemies) { Shader.SetGlobalVector(BoostId, Vector4.zero); return; }

        // URP uses the raw colour * intensity (no gamma conversion), so pass the raw difference.
        Shader.SetGlobalVector(BoostId, new Vector4(enemies.r - floor.r, enemies.g - floor.g, enemies.b - floor.b, 0f));
    }

    // Matches URP's rule: the first enabled global light (blend style 0) on that layer.
    Color Ambient(int layerId, out bool found)
    {
        found = false;
        foreach (Light2D l in globals)
        {
            if (l == null || !l.isActiveAndEnabled || l.blendStyleIndex != 0) continue;
            foreach (int id in l.targetSortingLayers)
            {
                if (id != layerId) continue;
                found = true;
                return l.color * l.intensity;
            }
        }
        return Color.black;
    }
}
