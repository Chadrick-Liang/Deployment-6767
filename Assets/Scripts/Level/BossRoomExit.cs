using System.Collections;
using UnityEngine;

/// <summary>
/// Handles the transition after a regular boss is defeated.
///
/// This lives beside LevelGeneration, EnemySpawner and DungeonManager, so it can react to a boss
/// in the runtime-generated boss room without adding another object to that room. The RAM drop
/// announces the spawned pickups; once they have all reached the player, the appropriate cutscene loads.
/// The Director is excluded because it uses FinalBossEncounter instead of this component.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(LevelGeneration))]
public sealed class BossRoomExit : MonoBehaviour
{
    [Header("Destinations")]
    [SerializeField] private string endingCutsceneSceneName = "EndingCutscene";
    [SerializeField] private string confrontationCutsceneSceneName = "ConfrontationCutscene";

    [Header("Final boss unlock")]
    [Tooltip("Every memory in the game. When enough are collected, the next scene is the confrontation cutscene.")]
    [SerializeField] private MemoryDatabase memoryDatabase;
    [Tooltip("Memories needed to unlock the final boss. 0 = all of them.")]
    [SerializeField, Min(0)] private int memoriesRequired = 0;
    [SerializeField] private string finalBossSceneName = "FinalBoss";

    [Header("Timing")]
    [Tooltip("Small pause after the final RAM reaches the player before loading the next scene.")]
    [SerializeField] private float delayAfterRAMCollected = 0.25f;
    [Tooltip("Safety net in case a pickup cannot reach the player.")]
    [SerializeField] private float maxWaitForRAM = 15f;

    private LevelGeneration generator;
    private bool transitionStarted;

    private void Awake()
    {
        generator = GetComponent<LevelGeneration>();
    }

    private void OnEnable()
    {
        BossRamDrop.RAMDropped += HandleRAMDropped;
        LevelGeneration.Generated += HandleGenerated;
    }

    private void OnDisable()
    {
        BossRamDrop.RAMDropped -= HandleRAMDropped;
        LevelGeneration.Generated -= HandleGenerated;
    }

    private void HandleGenerated(LevelGeneration gen)
    {
        if (gen != generator) return;
        StopAllCoroutines();
        transitionStarted = false;
    }

    private void HandleRAMDropped(BossController boss, RAMSpawn[] drops)
    {
        if (transitionStarted || boss == null || boss.IsFinalBoss) return;

        transitionStarted = true;
        StartCoroutine(TransitionAfterRAM(drops));
    }

    private IEnumerator TransitionAfterRAM(RAMSpawn[] drops)
    {
        float waited = 0f;
        while (!AllRAMCollected(drops) && waited < maxWaitForRAM)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        yield return new WaitForSeconds(delayAfterRAMCollected);

        string destination = FinalBossUnlocked()
            ? confrontationCutsceneSceneName
            : endingCutsceneSceneName;

        if (Application.CanStreamedLevelBeLoaded(destination))
        {
            SceneTransition.Load(destination);
        }
        else
        {
            Debug.LogWarning($"[BossExit] Boss clear destination '{destination}' is not in Build Settings.", this);
        }
    }

    private static bool AllRAMCollected(RAMSpawn[] drops)
    {
        if (drops == null || drops.Length == 0) return true;

        foreach (RAMSpawn drop in drops)
            if (drop != null) return false;

        return true;
    }

    private bool FinalBossUnlocked()
    {
        if (memoryDatabase == null || memoryDatabase.Count == 0 || string.IsNullOrEmpty(finalBossSceneName))
            return false;

        int needed = memoriesRequired > 0 ? Mathf.Min(memoriesRequired, memoryDatabase.Count) : memoryDatabase.Count;
        int have = MemoryCollection.CountCollected(memoryDatabase);
        Debug.Log($"[BossExit] Memories {have}/{memoryDatabase.Count} (final boss needs {needed}).", this);
        return have >= needed;
    }
}
