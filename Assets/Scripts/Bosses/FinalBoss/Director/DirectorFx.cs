using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Effect helpers for the final boss's dark phase 3 room:
///   DirectorFx.MakeLight  - a 2D point light that lights the floor and the enemies.
///   DirectorFx.MakeUnlit  - draws a sprite at full brightness so attacks stay readable in the dark.
///   DirectorFx.MakeGlow   - a soft unlit glow behind a sprite.
///   DirectorFx.Ring       - an expanding, fading ring (eye flashes, the phase 2 -> 3 shockwave).
///   LightFlash            - a light that flares, fades out and removes itself (explosions).
/// </summary>
public static class DirectorFx
{
    private static int[] litLayers;

    /// <summary>Sorting layers a gameplay light shines on: the floor (Default) and the enemies.</summary>
    public static int[] LitLayers => litLayers ??= new[] { SortingLayer.NameToID("Default"), SortingLayer.NameToID("Enemies") };

    public static Light2D MakeLight(Transform parent, Vector3 position, Color color, float intensity, float radius)
    {
        var go = new GameObject("Light");
        go.SetActive(false);   // set everything up before the light registers itself
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.position = position;
        var l = go.AddComponent<Light2D>();
        l.lightType = Light2D.LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.pointLightOuterRadius = radius;
        l.pointLightInnerRadius = radius * 0.15f;
        l.falloffIntensity = 0.6f;
        l.targetSortingLayers = LitLayers;
        go.SetActive(true);
        return l;
    }

    public static void MakeUnlit(SpriteRenderer sr)
    {
        if (sr != null && Telegraph.UnlitMaterial != null) sr.sharedMaterial = Telegraph.UnlitMaterial;
    }

    /// <summary>A soft unlit glow sprite on 'parent' (world size 'size'), drawn just behind it.</summary>
    public static SpriteRenderer MakeGlow(SpriteRenderer parent, Color color, float size)
    {
        var go = new GameObject("Glow");
        go.transform.SetParent(parent.transform, false);
        Vector3 ls = parent.transform.lossyScale;
        go.transform.localScale = new Vector3(size / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), size / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = ProceduralSprites.SoftCircle;
        sr.color = color;
        MakeUnlit(sr);
        sr.sortingLayerID = parent.sortingLayerID;
        sr.sortingOrder = parent.sortingOrder - 1;
        return sr;
    }

    /// <summary>A ring that grows from 'fromSize' to 'toSize' (world diameter) and fades over 'time'.</summary>
    public static void Ring(Vector2 position, Color color, float fromSize, float toSize, float time,
                            string sortingLayer = "Enemies", int order = 45, bool thin = false)
    {
        var go = new GameObject("Ring");
        go.transform.position = position;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = thin ? ProceduralSprites.ThinRing : ProceduralSprites.Ring;
        sr.color = color;
        MakeUnlit(sr);
        sr.sortingLayerName = sortingLayer;
        sr.sortingOrder = order;
        go.AddComponent<RingFx>().Init(sr, fromSize, toSize, time);
    }

    private class RingFx : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float from, to, time, t, alpha;

        public void Init(SpriteRenderer r, float a, float b, float duration)
        {
            sr = r; from = a; to = b; time = Mathf.Max(0.02f, duration); alpha = r.color.a;
            Update();
        }

        private void Update()
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            float size = Mathf.Lerp(from, to, 1f - (1f - k) * (1f - k));   // ease out
            float s = size / Mathf.Max(0.0001f, sr.sprite.bounds.size.x);
            transform.localScale = new Vector3(s, s, 1f);
            Color c = sr.color; c.a = alpha * (1f - k); sr.color = c;
            if (k >= 1f) Destroy(gameObject);
        }
    }
}

/// <summary>A light that flares to its intensity and fades out over its lifetime, then removes itself.</summary>
public class LightFlash : MonoBehaviour
{
    private Light2D light2D;
    private float peak, life, age;

    public static void Spawn(Vector2 position, Color color, float intensity, float radius, float lifetime)
    {
        Light2D l = DirectorFx.MakeLight(null, position, color, intensity, radius);
        l.gameObject.name = "LightFlash";
        LightFlash f = l.gameObject.AddComponent<LightFlash>();
        f.light2D = l; f.peak = intensity; f.life = Mathf.Max(0.05f, lifetime);
    }

    private void Update()
    {
        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / life);
        light2D.intensity = peak * (1f - k) * (1f - k);
        if (k >= 1f) Destroy(gameObject);
    }
}
