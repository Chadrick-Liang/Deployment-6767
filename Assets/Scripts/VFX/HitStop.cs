using System.Collections;
using UnityEngine;

/// <summary>
/// Brief near-freeze of game time for heavy moments (e.g. a boss hand dying). Call HitStop.Play(seconds).
/// Only restores the time scale if nothing else (pause, skill picker) changed it meanwhile.
/// </summary>
public class HitStop : MonoBehaviour
{
    private static HitStop instance;
    private Coroutine running;

    public static void Play(float seconds, float scale = 0.05f)
    {
        if (seconds <= 0f || Time.timeScale <= 0f) return;
        if (instance == null) instance = new GameObject("HitStop").AddComponent<HitStop>();
        if (instance.running != null) return;   // one at a time
        instance.running = instance.StartCoroutine(instance.Run(seconds, scale));
    }

    private IEnumerator Run(float seconds, float scale)
    {
        float before = Time.timeScale;
        Time.timeScale = scale;
        yield return new WaitForSecondsRealtime(seconds);
        if (Mathf.Approximately(Time.timeScale, scale)) Time.timeScale = before;
        running = null;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }
}
