using UnityEngine;

/// <summary>
/// Added by SfxPlayer.PlayFor / Cut: fades a one-shot out and destroys it after a set time.
/// </summary>
public class SfxCutoff : MonoBehaviour
{
    private AudioSource source;
    private float endTime, fadeTime;

    public void Init(AudioSource src, float duration, float fade)
    {
        source = src;
        fadeTime = Mathf.Max(0.01f, Mathf.Min(fade, duration));
        endTime = Time.time + duration;
    }

    private void Update()
    {
        float left = endTime - Time.time;
        if (source != null && left < fadeTime) source.volume = Mathf.Clamp01(left / fadeTime);
        if (left <= 0f) Destroy(gameObject);
    }
}
