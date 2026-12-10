using UnityEngine;

/// <summary>
/// Rewards for beating the final boss (the Director), applied the moment the fight is won:
///   1. the player's collected memories are cleared (saved), so they must be found again next time;
///   2. a random player colour variant is unlocked (saved) and queued for the Release cutscene's "Skin Unlocked" popup;
///   3. the loop count is reset and the run is ended, so the next one starts fresh.
///
/// FinalBossEncounter loads the Release cutscene (its Next Scene Name), which shows the popup and returns to the
/// Lobby. This runs in the fight-completed event, before that scene load starts.
///
/// Setup: put it on any object in the FinalBoss scene. It finds the FinalBossEncounter itself.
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
