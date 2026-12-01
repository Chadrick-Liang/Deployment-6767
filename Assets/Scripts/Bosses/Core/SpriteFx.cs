using System.Collections;
using UnityEngine;

/// <summary>
/// Plays a sprite-sheet effect (e.g. the 6-frame SFX sheets) on a SpriteRenderer, without an Animator or prefab.
///   SpriteFx.Spawn(...)  - creates a new effect object in the world (impact, muzzle flash, beam, fire wall...).
///   SpriteFx.Attach(...) - animates an existing SpriteRenderer (e.g. a projectile's sprite).
/// Assign the frames in the Inspector by expanding the sliced sheet and dragging its sprites into the array, in order.
/// </summary>
public class SpriteFx : MonoBehaviour
{
    private Sprite[] frames;
    private float frameTime;
    private bool loop;
    private SpriteRenderer sr;
    private float timer;
    private int index;
    private Coroutine fade;

    public SpriteRenderer Renderer => sr;

    /// <summary>
    /// Spawns an effect. fps = frames per second. loop = repeat until Stop()/lifetime; otherwise plays once and removes itself.
    /// lifetime > 0 removes it after that many seconds (with a short fade). sortingOrder is on the given sorting layer.
    /// </summary>
    public static SpriteFx Spawn(Sprite[] frames, Vector2 position, float angleDeg, Vector2 scale, float fps = 12f,
                                 bool loop = false, float lifetime = 0f, string sortingLayer = "Default",
                                 int sortingOrder = 10, Transform parent = null, Color? color = null)
    {
        if (frames == null || frames.Length == 0) return null;

        var go = new GameObject("SpriteFx");
        if (parent != null) go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angleDeg));
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = sortingOrder;
        if (color.HasValue) sr.color = color.Value;

        SpriteFx fx = go.AddComponent<SpriteFx>();
        fx.Init(sr, frames, fps, loop, destroyWhenDone: true);
        if (lifetime > 0f) fx.StopAfter(lifetime);
        return fx;
    }

    /// <summary>Animates an existing SpriteRenderer with these frames (looping). Doesn't destroy anything.</summary>
    public static SpriteFx Attach(SpriteRenderer target, Sprite[] frames, float fps = 12f)
    {
        if (target == null || frames == null || frames.Length == 0) return null;
        SpriteFx fx = target.gameObject.AddComponent<SpriteFx>();
        fx.Init(target, frames, fps, true, destroyWhenDone: false);
        return fx;
    }

    private bool destroyWhenDone;

    private void Init(SpriteRenderer renderer, Sprite[] f, float fps, bool repeat, bool destroyWhenDone)
    {
        sr = renderer;
        frames = f;
        frameTime = 1f / Mathf.Max(1f, fps);
        loop = repeat;
        this.destroyWhenDone = destroyWhenDone;
        index = 0;
        timer = 0f;
        sr.sprite = frames[0];
    }

    private void Update()
    {
        if (frames == null || sr == null) return;

        timer += Time.deltaTime;
        while (timer >= frameTime)
        {
            timer -= frameTime;
            index++;
            if (index >= frames.Length)
            {
                if (loop) index = 0;
                else
                {
                    index = frames.Length - 1;
                    if (destroyWhenDone) Destroy(gameObject);
                    enabled = false;
                    return;
                }
            }
            sr.sprite = frames[index];
        }
    }

    /// <summary>Fades out over 'fadeTime' and removes the effect.</summary>
    public void Stop(float fadeTime = 0.15f)
    {
        if (this == null || fade != null) return;
        if (fadeTime <= 0f) { Destroy(gameObject); return; }
        fade = StartCoroutine(FadeOut(fadeTime));
    }

    public void StopAfter(float seconds, float fadeTime = 0.15f)
    {
        StartCoroutine(StopLater(seconds, fadeTime));
    }

    private IEnumerator StopLater(float seconds, float fadeTime)
    {
        yield return new WaitForSeconds(Mathf.Max(0f, seconds - fadeTime));
        Stop(fadeTime);
    }

    private IEnumerator FadeOut(float duration)
    {
        Color start = sr.color;
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            Color c = start;
            c.a = start.a * (1f - t / duration);
            sr.color = c;
            yield return null;
        }
        Destroy(gameObject);
    }
}
