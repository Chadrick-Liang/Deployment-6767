using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Final boss, phase 1: the Director "pings" a pod to wake it up. His eye charges (glow + light), then a
/// jittering red data beam snaps from the eye to the pod, the pod's light flashes, and the beam fades.
/// FinalBossEncounter runs Ping() for each pod before it powers up. Put it on the Director.
/// </summary>
public class DirectorPodPing : MonoBehaviour
{
    [Header("Eye")]
    [Tooltip("Where the beam starts (the Director's LaserEye).")]
    [SerializeField] private Transform eye;
    [Tooltip("Offset from the eye while the Director is retracted (world units).")]
    [SerializeField] private Vector2 eyeOffset = Vector2.zero;
    [Tooltip("Optional point light on the eye (Default + Enemies sorting layers). Flares while charging.")]
    [SerializeField] private Light2D eyeLight;
    [SerializeField, Min(0f)] private float eyeLightIntensity = 3f;

    [Header("Beam")]
    [SerializeField] private Color beamColor = new Color(1f, 0.18f, 0.25f, 0.9f);
    [SerializeField] private Color coreColor = new Color(1f, 0.85f, 0.9f, 1f);
    [SerializeField, Min(0.01f)] private float beamWidth = 0.16f;
    [Tooltip("How far the beam's middle points jitter sideways.")]
    [SerializeField, Min(0f)] private float beamJitter = 0.18f;
    [SerializeField, Range(2, 16)] private int beamSegments = 9;

    [Header("Timing")]
    [SerializeField, Min(0f)] private float chargeTime = 0.45f;
    [SerializeField, Min(0.05f)] private float beamTime = 0.35f;

    [Header("Feel")]
    [SerializeField, Range(0f, 1f)] private float hitShake = 0.12f;
    [SerializeField] private AudioClip chargeSound;
    [SerializeField] private AudioClip beamSound;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

    private const string Layer = "Enemies";
    private const int Order = 30;

    private LineRenderer outer, core;
    private SpriteRenderer eyeGlow, hitGlow;

    private Vector3 EyePos => (eye != null ? eye.position : transform.position) + (Vector3)eyeOffset;

    private void Awake()
    {
        SetEyeLight(0f);
    }

    // Only enabled while lit (a 2D light switched on at intensity 0 doesn't always pick up later changes).
    private void SetEyeLight(float intensity) => SetEyeLight(intensity, EyePos);

    private void SetEyeLight(float intensity, Vector3 position)
    {
        if (eyeLight == null) return;
        eyeLight.transform.position = position;
        eyeLight.enabled = intensity > 0.001f;
        eyeLight.intensity = intensity;
    }

    /// <summary>
    /// Sets the eye glow from 0 (off) to 1 (fully charged). Used by the intro and by DirectorBoss in phase 3.
    /// 'offset' is from the LaserEye: (0,0) while the Director hangs down, Eye Offset once he has retracted.
    /// </summary>
    public void SetEyeLevel(float level, Vector2 offset, bool withLight = true)
    {
        Build();
        Vector3 pos = (eye != null ? eye.position : transform.position) + (Vector3)offset;
        level = Mathf.Clamp01(level);
        eyeGlow.enabled = level > 0.001f;
        eyeGlow.transform.position = pos;
        eyeGlow.transform.localScale = Vector3.one * Mathf.Lerp(0.25f, 1.1f, level);
        eyeGlow.color = new Color(beamColor.r, beamColor.g, beamColor.b, level);
        SetEyeLight(withLight ? eyeLightIntensity * level : 0f, pos);
    }

    /// <summary>The Eye Offset used once the Director has retracted.</summary>
    public Vector2 RetractedEyeOffset => eyeOffset;

    /// <summary>Charges the eye, fires the beam at the pod and flashes it.</summary>
    public IEnumerator Ping(SpawnPod pod)
    {
        if (pod == null) yield break;
        Build();
        Vector3 target = pod.PingTarget;

        // 1. Charge: the eye swells and the light flares.
        if (chargeSound != null) SfxPlayer.PlayFor(chargeSound, EyePos, audioOutput, chargeTime, 0.05f);   // cut when the beam fires
        eyeGlow.enabled = true;
        float t = 0f;
        while (t < chargeTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / chargeTime);
            float flicker = 0.85f + 0.15f * Random.value;
            eyeGlow.transform.position = EyePos;
            eyeGlow.transform.localScale = Vector3.one * Mathf.Lerp(0.2f, 1.1f, k * k) * flicker;
            eyeGlow.color = new Color(beamColor.r, beamColor.g, beamColor.b, Mathf.Lerp(0.3f, 1f, k));
            SetEyeLight(eyeLightIntensity * k * flicker);
            yield return null;
        }

        // 2. Fire: jagged beam to the pod.
        if (beamSound != null) SfxPlayer.PlayFor(beamSound, EyePos, audioOutput, beamTime, 0.05f);
        CameraShaker.Shake(hitShake);
        pod.Ping();
        outer.enabled = core.enabled = hitGlow.enabled = true;
        t = 0f;
        while (t < beamTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / beamTime);
            float fade = 1f - k * k;

            Vector3 a = EyePos;
            DrawBeam(a, target, fade);
            eyeGlow.transform.position = a;
            eyeGlow.transform.localScale = Vector3.one * Mathf.Lerp(1.3f, 0.3f, k);
            hitGlow.transform.position = target;
            hitGlow.transform.localScale = Vector3.one * Mathf.Lerp(1.6f, 0.6f, k) * (0.85f + 0.3f * Random.value);
            hitGlow.color = new Color(coreColor.r, coreColor.g, coreColor.b, fade);
            SetEyeLight(eyeLightIntensity * fade);
            yield return null;
        }

        outer.enabled = core.enabled = hitGlow.enabled = eyeGlow.enabled = false;
        SetEyeLight(0f);
    }

    private void DrawBeam(Vector3 a, Vector3 b, float fade)
    {
        Vector3 dir = b - a;
        Vector3 side = new Vector3(-dir.y, dir.x, 0f).normalized;
        for (int i = 0; i < beamSegments; i++)
        {
            float f = i / (float)(beamSegments - 1);
            Vector3 p = Vector3.Lerp(a, b, f);
            if (i > 0 && i < beamSegments - 1) p += side * (Random.value - 0.5f) * 2f * beamJitter * Mathf.Sin(f * Mathf.PI);
            p.z = 0f;
            outer.SetPosition(i, p);
            core.SetPosition(i, p);
        }
        float w = beamWidth * Mathf.Lerp(0.3f, 1f, fade) * (0.8f + 0.4f * Random.value);
        outer.startWidth = outer.endWidth = w;
        core.startWidth = core.endWidth = w * 0.35f;
        Color oc = beamColor; oc.a *= fade;
        Color cc = coreColor; cc.a *= fade;
        outer.startColor = outer.endColor = oc;
        core.startColor = core.endColor = cc;
    }

    private void Build()
    {
        if (outer != null) return;
        outer = MakeLine("PingBeam", Order);
        core = MakeLine("PingBeamCore", Order + 1);
        eyeGlow = MakeGlow("PingEyeGlow");
        hitGlow = MakeGlow("PingHitGlow");
    }

    private LineRenderer MakeLine(string n, int order)
    {
        var go = new GameObject(n);
        go.transform.SetParent(transform, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.positionCount = beamSegments;
        lr.sharedMaterial = Telegraph.UnlitMaterial;
        lr.sortingLayerName = Layer;
        lr.sortingOrder = order;
        lr.numCapVertices = 2;
        lr.enabled = false;
        return lr;
    }

    private SpriteRenderer MakeGlow(string n)
    {
        var go = new GameObject(n);   // not parented: world-size glow whatever the Director's scale
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = ProceduralSprites.SoftCircle;
        sr.sharedMaterial = Telegraph.UnlitMaterial;
        sr.sortingLayerName = Layer;
        sr.sortingOrder = Order + 2;
        sr.enabled = false;
        return sr;
    }
}
