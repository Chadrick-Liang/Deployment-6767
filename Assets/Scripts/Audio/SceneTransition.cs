using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Smooth audio between scenes: the whole mix fades out before a scene is loaded and fades back in
/// after it has loaded, instead of cutting hard.
///
/// Load scenes with SceneTransition.Load(...) instead of SceneManager.LoadScene(...) to get the fade-out.
/// The fade-in happens for every scene load (even ones that still call SceneManager directly),
/// so there is never a hard start.
///
/// Uses AudioListener.volume (a global multiplier on top of the AudioMixer), so it never touches the
/// player's volume settings, and unscaled time, so it also works from the pause menu / game over (timeScale 0).
/// Needs no setup: a hidden object is created automatically when the game starts.
/// </summary>
public sealed class SceneTransition : MonoBehaviour
{
    /// <summary>Seconds for the audio to fade out before the scene changes.</summary>
    public static float FadeOutTime = 0.3f;
    /// <summary>Seconds for the audio to fade in after the new scene has loaded.</summary>
    public static float FadeInTime = 0.6f;

    /// <summary>True from the moment a Load starts until the new scene has loaded.</summary>
    public static bool IsLoading { get; private set; }

    private static SceneTransition instance;
    private Coroutine fade;

    // With "Enter Play Mode Options" (no domain reload), statics survive between play sessions:
    // clear them so the previous session's destroyed object is never used.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        instance = null;
        IsLoading = false;
        AudioListener.pause = false;   // in case play mode was stopped while paused
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        if (instance != null) return;
        var go = new GameObject("[SceneTransition]");
        go.hideFlags = HideFlags.HideInHierarchy;
        DontDestroyOnLoad(go);
        instance = go.AddComponent<SceneTransition>();
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        SceneManager.sceneLoaded += HandleSceneLoaded;

        // The very first scene also fades in.
        AudioListener.volume = 0f;
        instance.StartFade(1f, FadeInTime);
    }

    /// <summary>Fades the audio out, then loads the scene by name.</summary>
    public static void Load(string sceneName)
    {
        if (instance == null) { SceneManager.LoadScene(sceneName); return; }
        instance.Begin(() => SceneManager.LoadScene(sceneName));
    }

    /// <summary>Fades the audio out, then loads the scene by build index.</summary>
    public static void Load(int buildIndex)
    {
        if (instance == null) { SceneManager.LoadScene(buildIndex); return; }
        instance.Begin(() => SceneManager.LoadScene(buildIndex));
    }

    private void Begin(System.Action load)
    {
        if (IsLoading) return;   // a second request during the fade is ignored
        IsLoading = true;
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(FadeOutThenLoad(load));
    }

    private IEnumerator FadeOutThenLoad(System.Action load)
    {
        float start = AudioListener.volume;
        for (float t = 0f; t < FadeOutTime; t += Time.unscaledDeltaTime)
        {
            float k = t / FadeOutTime;
            AudioListener.volume = start * (1f - k * k);   // eases out, so a button click right before still reads
            yield return null;
        }
        AudioListener.volume = 0f;
        fade = null;
        Time.timeScale = 1f;   // the game stays frozen during the fade (pause / game over); timeScale survives scene loads
        load();
    }

    private static void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (instance != null) instance.OnSceneLoaded(scene, mode);
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        SceneManager.sceneLoaded -= HandleSceneLoaded;
        instance = null;
        IsLoading = false;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        IsLoading = false;
        AudioListener.pause = false;   // never carry a paused listener into the next scene
        if (fade != null) StopCoroutine(fade);
        AudioListener.volume = 0f;
        StartFade(1f, FadeInTime);
    }

    private void StartFade(float target, float time)
    {
        if (fade != null) StopCoroutine(fade);
        fade = StartCoroutine(Fade(target, time));
    }

    private IEnumerator Fade(float target, float time)
    {
        float start = AudioListener.volume;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            AudioListener.volume = Mathf.Lerp(start, target, t / time);
            yield return null;
        }
        AudioListener.volume = target;
        fade = null;
    }
}
