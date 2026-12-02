using UnityEngine;

/// <summary>
/// Plays a list of sprite frames once at a position, then removes itself. Optional drift (e.g. rising smoke).
/// Used for pixel-art effects (explosions, smoke puffs) spawned from code.
/// </summary>
public class SpriteAnimFx : MonoBehaviour
{
    private Sprite[] frames;
    private float fps, timer;
    private Vector3 velocity;
    private SpriteRenderer sr;

    public static SpriteAnimFx Spawn(Sprite[] frames, Vector3 position, float scale, float fps, string sortingLayer, int order,
                                     Material material, Color tint, Vector2 velocity = default, int firstFrame = 0, int frameCount = -1)
    {
        if (frames == null || frames.Length == 0) return null;
        int start = Mathf.Clamp(firstFrame, 0, frames.Length - 1);
        int count = frameCount < 0 ? frames.Length - start : Mathf.Min(frameCount, frames.Length - start);
        var sub = new Sprite[count];
        System.Array.Copy(frames, start, sub, 0, count);

        var go = new GameObject("SpriteFx");
        go.transform.position = position;
        go.transform.localScale = Vector3.one * scale;
        var fx = go.AddComponent<SpriteAnimFx>();
        fx.frames = sub;
        fx.fps = Mathf.Max(1f, fps);
        fx.velocity = velocity;
        fx.sr = go.AddComponent<SpriteRenderer>();
        fx.sr.sprite = sub[0];
        fx.sr.color = tint;
        if (material != null) fx.sr.sharedMaterial = material;
        fx.sr.sortingLayerName = sortingLayer;
        fx.sr.sortingOrder = order;
        return fx;
    }

    public SpriteRenderer Renderer => sr;

    private void Update()
    {
        timer += Time.deltaTime;
        int i = (int)(timer * fps);
        if (i >= frames.Length) { Destroy(gameObject); return; }
        sr.sprite = frames[i];
        transform.position += velocity * Time.deltaTime;
    }
}
