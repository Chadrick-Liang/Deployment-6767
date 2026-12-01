using System.Collections;
using UnityEngine;

/// <summary>
/// Artillery targeting marker for area strikes (white, no glow):
///   - a crosshair sprite (e.g. target_round_b) in the centre that slowly turns and blinks faster near impact,
///   - a thin ring showing the exact blast area,
///   - a second thin ring closing in from outside as the impact nears.
/// When locked it stops following the player and turns faster. DropShell() sends a shell down onto the centre.
/// Unlit on the Telegraph sorting layer, so it stays readable in dark rooms.
/// </summary>
public class TargetReticle : MonoBehaviour
{
    private const string Layer = "Telegraph";

    private SpriteRenderer marker, area, closing;
    private Color color;
    private float radius, markerScale;
    private float spin;
    private GameObject shell;

    /// <param name="markerSize">World size of the centre crosshair.</param>
    public static TargetReticle Spawn(Vector2 position, float radius, Sprite markerSprite, Color color, float markerSize = 1.4f)
    {
        var go = new GameObject("TargetReticle");
        go.transform.position = position;
        var r = go.AddComponent<TargetReticle>();
        r.Build(radius, markerSprite, color, markerSize);
        return r;
    }

    private void Build(float rad, Sprite markerSprite, Color c, float markerSize)
    {
        color = c;
        radius = rad;
        area = NewSprite("Area", ProceduralSprites.ThinRing, 1);
        area.transform.localScale = Vector3.one * rad * 2f;
        closing = NewSprite("Closing", ProceduralSprites.ThinRing, 0);
        if (markerSprite != null)
        {
            marker = NewSprite("Crosshair", markerSprite, 2);
            markerScale = markerSize / Mathf.Max(0.01f, markerSprite.bounds.size.x);
        }
        SetProgress(0f, false);
    }

    /// <summary>t = 0..1 towards impact. locked = stopped following the player.</summary>
    public void SetProgress(float t, bool locked)
    {
        t = Mathf.Clamp01(t);
        float blinkRate = Mathf.Lerp(2f, 10f, t * t);
        float blink = 0.5f + 0.5f * Mathf.Sin(Time.time * blinkRate * Mathf.PI * 2f);
        float a = color.a;

        SetAlpha(area, a * (locked ? Mathf.Lerp(0.55f, 0.9f, blink) : 0.6f));
        closing.transform.localScale = Vector3.one * radius * 2f * Mathf.Lerp(1.6f, 1f, t);
        SetAlpha(closing, a * Mathf.Lerp(0.15f, 0.6f, t));

        if (marker != null)
        {
            spin += Time.deltaTime * (locked ? 120f : 35f);
            marker.transform.localRotation = Quaternion.Euler(0f, 0f, spin);
            marker.transform.localScale = Vector3.one * markerScale * (locked ? Mathf.Lerp(1f, 0.85f, t) : 1f);
            SetAlpha(marker, a * (locked ? Mathf.Lerp(0.6f, 1f, blink) : 0.9f));
        }
    }

    /// <summary>A shell falls from above and lands on the centre after fallTime.</summary>
    public void DropShell(float fallTime, float height = 7f)
    {
        shell = new GameObject("Shell");
        var sr = shell.AddComponent<SpriteRenderer>();
        sr.sprite = ProceduralSprites.SoftCircle;
        if (Telegraph.UnlitMaterial != null) sr.sharedMaterial = Telegraph.UnlitMaterial;
        sr.sortingLayerName = Layer;
        sr.sortingOrder = 10;
        sr.color = new Color(1f, 0.8f, 0.5f, 1f);
        shell.transform.localScale = new Vector3(0.3f, 1.4f, 1f);
        StartCoroutine(Fall(shell.transform, fallTime, height));
    }

    private IEnumerator Fall(Transform s, float time, float height)
    {
        Vector3 target = transform.position;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            float k = t / time;
            if (s == null) yield break;
            s.position = target + Vector3.up * height * (1f - k * k);   // accelerates down
            yield return null;
        }
    }

    private void OnDestroy()
    {
        if (shell != null) Destroy(shell);   // the shell "lands" when the reticle is removed at impact
    }

    private SpriteRenderer NewSprite(string name, Sprite s, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        if (Telegraph.UnlitMaterial != null) sr.sharedMaterial = Telegraph.UnlitMaterial;
        sr.sortingLayerName = Layer;
        sr.sortingOrder = order;
        sr.color = color;
        return sr;
    }

    private void SetAlpha(SpriteRenderer sr, float a)
    {
        Color c = color;
        c.a = a;
        sr.color = c;
    }
}
