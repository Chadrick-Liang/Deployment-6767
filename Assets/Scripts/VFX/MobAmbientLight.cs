using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// Feeds the "Custom/Sprite Lit (Mob Ambient)" shader (Materials/MobLit) used by the small mobs.
///
/// Mobs sit on the Default sorting layer so they Y-sort with props and the player. The scenes give the
/// Enemies layer its own brighter Global Light, which Default-layer sprites don't receive. Every frame this
/// sets _MobAmbientBoost = (global light on Enemies) - (global light on Default), so mobs are lit exactly as if
/// they were still on the Enemies layer, including while boss fights dim the floor's global light.
///
/// Starts itself; nothing to put in a scene.
/// </summary>
public sealed class MobAmbientLight : MonoBehaviour
{
    static readonly int BoostId = Shader.PropertyToID("_MobAmbientBoost");
    const float RescanInterval = 1f;   // global lights can be spawned with rooms/bosses; re-find them now and then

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
        // No Enemies global light in this scene: nothing to make up for.
        if (!hasEnemies) { Shader.SetGlobalVector(BoostId, Vector4.zero); return; }

        // URP clears each layer's light texture to the raw light colour * intensity (no gamma conversion; checked
        // against the old Enemies-layer look), so pass the raw difference. SetGlobalVector doesn't convert it.
        Shader.SetGlobalVector(BoostId, new Vector4(enemies.r - floor.r, enemies.g - floor.g, enemies.b - floor.b, 0f));
    }

    // Same rule as URP's Light2DManager.GetGlobalColor: the first enabled global light (blend style 0) on that layer.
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
