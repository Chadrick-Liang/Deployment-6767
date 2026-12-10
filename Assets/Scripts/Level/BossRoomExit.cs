using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Loads the next scene after a regular boss dies. It sits on the LevelGeneration object so it
/// works with the generated boss room. Once all the boss's RAM has reached the player, it loads:
///
///   enough memories (or Final Boss ticked) -> ConfrontationCutscene (leads to the final boss)
///   first round                            -> EndingCutscene (it advances the loop, then loads MainMap)
///   later rounds                           -> a new MainMap (loop advanced here)
///
/// The player's level, XP, skills and stats are saved first so they carry over. They only reset
/// when a new run starts (CurrentRun.StartNew).
/// The final boss is ignored here; FinalBossEncounter handles it.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(LevelGeneration))]
public sealed class BossRoomExit : MonoBehaviour
{
    [Header("Destinations")]
    [SerializeField] private string endingCutsceneSceneName = "EndingCutscene";
    [SerializeField] private string confrontationCutsceneSceneName = "ConfrontationCutscene";
    [Tooltip("Loaded directly (no cutscene) after the boss on every round except the first.")]
    [SerializeField] private string mainMapSceneName = "MainMap";
    [Tooltip("Mob health multiplier applied per round when skipping the Ending cutscene. " +
             "Keep in step with the Ending cutscene's Deployment Loop Multiplier.")]
    [SerializeField] private float mobHealthMultiplierPerRound = 1.5f;

    [Header("Final boss unlock")]
    [Tooltip("Every memory in the game. When enough are collected, the next scene is the confrontation cutscene.")]
    [SerializeField] private MemoryDatabase memoryDatabase;
    [Tooltip("Memories needed to unlock the final boss. 0 = all of them (6/6).")]
    [SerializeField, Min(0)] private int memoriesRequired = 0;
    [SerializeField] private string finalBossSceneName = "FinalBoss";
    public Boolean finalBoss = false;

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

        // The boss kill often levels the player up: wait for the skill pick so it gets saved below.
        while (SkillSelectionUI.IsSelecting)
            yield return null;

        // Keep level, XP, skills and stats for the next round / the final boss.
        CurrentRun.CaptureFrom(FindPlayerRoot());

        bool finalBoss = FinalBossUnlocked();
        bool firstRound = CurrentRun.LoopCount == 0;

        string destination;
        if (finalBoss)
            destination = confrontationCutsceneSceneName;
        else if (firstRound)
            destination = endingCutsceneSceneName;   // EndingCutscene advances the loop, then loads MainMap
        else
            destination = mainMapSceneName;

        if (Application.CanStreamedLevelBeLoaded(destination))
        {
            if (!finalBoss && !firstRound)
            {
                CurrentRun.AdvanceLoop(mobHealthMultiplierPerRound);
                CurrentRun.QueueRoundBanner();   // "DEPLOYMENT n -> n+1" over the player's head
            }

            Debug.Log($"[BossExit] Round {CurrentRun.LoopCount} cleared -> {destination}.", this);
            SceneTransition.Load(destination);
        }
        else
        {
            Debug.LogWarning($"[BossExit] Boss clear destination '{destination}' is not in Build Settings.", this);
        }
    }

    private static Transform FindPlayerRoot()
    {
        PlayerSkillManager skills = FindFirstObjectByType<PlayerSkillManager>();
        if (skills != null) return skills.transform;

        GameObject tagged = GameObject.FindGameObjectWithTag("Player");
        return tagged != null ? tagged.transform : null;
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
        if (finalBoss)
        {
            return finalBoss;
        }

        if (memoryDatabase == null || memoryDatabase.Count == 0 || string.IsNullOrEmpty(finalBossSceneName))
            return false;

        int needed = memoriesRequired > 0 ? Mathf.Min(memoriesRequired, memoryDatabase.Count) : memoryDatabase.Count;
        int have = MemoryCollection.CountCollected(memoryDatabase);
        Debug.Log($"[BossExit] Memories {have}/{memoryDatabase.Count} (final boss needs {needed}).", this);
        return have >= needed;
    }
}
