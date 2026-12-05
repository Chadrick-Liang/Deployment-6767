using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Shared helpers for playing sounds through the mixer.
/// One-shots play from a short-lived object, so they are never cut off when the caller is destroyed.
/// Every call does nothing if the clip is empty, so unassigned sound slots are always safe.
/// Sources always play at volume 1: loudness is set only by the AudioMixer group.
/// </summary>
public static class SfxPlayer
{
    /// <summary>Plays a clip once at a position through the given mixer group.</summary>
    public static AudioSource Play(AudioClip clip, Vector3 position, AudioMixerGroup output,
                                   float pitchVariation = 0f, float pitch = 1f)
    {
        if (clip == null) return null;

        GameObject go = new GameObject("SFX " + clip.name);
        go.transform.position = position;

        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = 1f;
        src.spatialBlend = 0f; // 2D: same loudness anywhere on screen
        src.pitch = pitch + (pitchVariation > 0f ? Random.Range(-pitchVariation, pitchVariation) : 0f);
        src.outputAudioMixerGroup = output;
        src.Play();

        Object.Destroy(go, clip.length / Mathf.Max(0.05f, Mathf.Abs(src.pitch)) + 0.1f);
        return src;
    }

    /// <summary>
    /// Plays a clip once, but cuts it off (with a short fade) after maxDuration seconds,
    /// so the sound never lasts longer than the effect it belongs to. maxDuration &lt;= 0 = no limit.
    /// </summary>
    public static AudioSource PlayFor(AudioClip clip, Vector3 position, AudioMixerGroup output, float maxDuration,
                                      float pitchVariation = 0f, float fadeOut = 0.15f)
    {
        AudioSource src = Play(clip, position, output, pitchVariation);
        if (src == null || maxDuration <= 0f) return src;

        float length = clip.length / Mathf.Max(0.05f, Mathf.Abs(src.pitch));
        if (maxDuration < length)
            src.gameObject.AddComponent<SfxCutoff>().Init(src, maxDuration, fadeOut);
        return src;
    }

    /// <summary>Fades out and stops a one-shot early (e.g. when its effect ends at a time not known up front). Safe with null.</summary>
    public static void Cut(AudioSource src, float fadeOut = 0.15f)
    {
        if (src == null) return;
        SfxCutoff cut = src.GetComponent<SfxCutoff>();
        if (cut == null) cut = src.gameObject.AddComponent<SfxCutoff>();
        cut.Init(src, fadeOut, fadeOut);
    }

    /// <summary>Plays a random clip from the array (empty entries are skipped).</summary>
    public static AudioSource PlayRandom(AudioClip[] clips, Vector3 position, AudioMixerGroup output,
                                         float pitchVariation = 0f)
    {
        return Play(Pick(clips), position, output, pitchVariation);
    }

    /// <summary>Random non-empty clip from the array, or null.</summary>
    public static AudioClip Pick(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;

        int start = Random.Range(0, clips.Length);
        for (int i = 0; i < clips.Length; i++)
        {
            AudioClip c = clips[(start + i) % clips.Length];
            if (c != null) return c;
        }
        return null;
    }

    /// <summary>
    /// Starts a looping clip on a child of 'parent' (it follows the parent and dies with it).
    /// Keep the returned source and pass it to StopLoop. Returns null if the clip is empty.
    /// </summary>
    public static AudioSource StartLoop(AudioClip clip, Transform parent, AudioMixerGroup output)
    {
        if (clip == null || parent == null) return null;

        GameObject go = new GameObject("Loop " + clip.name);
        go.transform.SetParent(parent, false);

        AudioSource src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.volume = 1f;
        src.spatialBlend = 0f;
        src.outputAudioMixerGroup = output;
        src.Play();
        return src;
    }

    /// <summary>Stops and removes a loop started with StartLoop. Safe to call with null.</summary>
    public static void StopLoop(ref AudioSource loop)
    {
        if (loop != null) Object.Destroy(loop.gameObject);
        loop = null;
    }
}
