using System.Collections;
using UnityEngine;

/// <summary>
/// What happens when the final boss (the Director) is defeated:
///   1. the player's collected memories are cleared (saved), so they have to find them all again next time;
///   2. a random player colour variant is unlocked (saved) and queued for the ReleaseCutscene's "Skin Unlocked" popup;
///   3. after a short delay (so the death plays out) the run ends and the Release cutscene loads.
///      The cutscene then shows the popup and returns to the Lobby (ReleaseCutsceneController).
///
/// Setup: on any object in the FinalBoss scene (it's on FinalBossEncounter's scene object). Finds the FinalBossEncounter
/// itself; nothing needs wiring. (Replaced the temporary VictoryScreenUI; same script file id, so the scene kept it.)
/// </summary>
public class FinalBossVictory : MonoBehaviour
{
    [Tooltip("Found automatically if empty.")]
    [SerializeField] private FinalBossEncounter encounter;
    [Tooltip("Real seconds after the last boss dies before the cutscene loads (lets the death play out).")]
    [SerializeField, Min(0f)] private float showDelay = 2.5f;
    [SerializeField] private string releaseCutsceneSceneName = "ReleaseCutscene";

    [Header("Rewards")]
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

    /// <summary>Applies the rewards (once) and moves on to the Release cutscene.</summary>
    public void OnVictory()
    {
        if (done) return;
        done = true;

        // Rewards are saved as soon as the fight is won, so quitting during the cutscene still keeps them.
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

        StartCoroutine(LoadCutscene());
    }

    private IEnumerator LoadCutscene()
    {
        yield return new WaitForSecondsRealtime(showDelay);
        CurrentRun.End();   // the run is over; the next one starts fresh from the lobby
        SceneTransition.Load(releaseCutsceneSceneName);
    }
}
