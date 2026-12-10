using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Adds to CurrentRun.Stats.runTime while a run is being played. Created automatically (no scene setup).
///
/// Counts: real seconds in the gameplay scenes (MainMap, FinalBoss), including skill picks and hit-stop.
/// Skips: the pause menu (timeScale 0), the lobby, cutscenes, and everything after the run is finished
/// (player death or the Director's death; see CurrentRun.FinishRun).
/// </summary>
public class RunTimer : MonoBehaviour
{
    private static readonly string[] TimedScenes = { "MainMap", "FinalBoss" };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Create()
    {
        GameObject go = new GameObject("[RunTimer]");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        go.AddComponent<RunTimer>();
    }

    void Update()
    {
        if (!CurrentRun.Active || Time.timeScale <= 0f) return;   // no run, or paused

        RunStats stats = CurrentRun.Stats;
        if (stats.finished || !IsTimedScene(SceneManager.GetActiveScene().name)) return;

        // Unscaled so hit-stop and the skill-pick slowdown don't shrink the clock.
        stats.runTime += Time.unscaledDeltaTime;
    }

    private static bool IsTimedScene(string sceneName)
    {
        foreach (string s in TimedScenes)
            if (s == sceneName) return true;
        return false;
    }
}
