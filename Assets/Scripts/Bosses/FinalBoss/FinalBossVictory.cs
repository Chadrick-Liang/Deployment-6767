using UnityEngine;

/// <summary>
/// Rewards for defeating the final boss (the Director), applied the moment the fight is won:
///   1. the player's collected memories are cleared (saved), so they have to find them all again next time;
///   2. a random player colour variant is unlocked (saved) and queued for the ReleaseCutscene's "Skin Unlocked" popup;
///   3. the run is ended, so the next one starts fresh.
///
/// Loading the Release cutscene is done by FinalBossEncounter (its Next Scene Name = ReleaseCutscene); the cutscene then
/// shows the popup and returns to the Lobby (ReleaseCutsceneController). Everything here runs synchronously in the
/// fight-completed event, before that scene load starts.
///
/// Setup: on any object in the FinalBoss scene. Finds the FinalBossEncounter itself; nothing needs wiring.
/// </summary>
public class FinalBossVictory : MonoBehaviour
{
    [Tooltip("Found automatically if empty.")]
    [SerializeField] private FinalBossEncounter encounter;

    [Tooltip("Wipe the player's collected memories (and save) when the final boss is beaten.")]
    [SerializeField] private bool clearMemories = true;
    [Tooltip("Unlock a random player colour variant (and save). The Release cutscene shows it, and it's picked at the lobby Skin Change Pod.")]
    [SerializeField] private bool unlockColorVariant = true;

    private bool done;

    private void Start()
    {
        if (encounter == null) encounter = FindFirstObjectByType<FinalBossEncounter>();
        if (encounter != null) encounter.onFightCompleted.AddListener(OnVictory);
        else Debug.LogWarning("[FinalBossVictory] No FinalBossEncounter in the scene; call OnVictory() yourself.", this);
    }

    private void OnDestroy()
    {
        if (encounter != null) encounter.onFightCompleted.RemoveListener(OnVictory);
    }

    /// <summary>Applies the rewards (once). Saved immediately, so quitting during the cutscene still keeps them.</summary>
    public void OnVictory()
    {
        if (done) return;
        done = true;

        if (clearMemories)
        {
            MemoryCollection.ResetAll();
            Debug.Log("[FinalBossVictory] Final boss beaten: collected memories cleared.", this);
        }

        if (unlockColorVariant)
        {
            PlayerColorVariants.Variant unlocked = PlayerColorVariants.UnlockRandom();
            PlayerColorVariants.PendingUnlockPopup = unlocked;   // null when every variant is already owned: no popup
            Debug.Log($"[FinalBossVictory] Colour variant reward: {(unlocked != null ? unlocked.id : "none left")}.", this);
        }

        CurrentRun.ResetLoops();   // the only thing that sends the loop count back to 0
        CurrentRun.End();   // the run is over; the next one starts fresh from the lobby
    }
}
