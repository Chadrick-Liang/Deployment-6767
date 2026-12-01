using UnityEngine;

/// <summary>
/// Added by SfxPlayer.PlayFor: fades a one-shot out and removes it once its effect is over,
/// so a long clip never outlasts the thing it belongs to.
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
