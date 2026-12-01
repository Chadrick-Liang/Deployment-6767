using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Turns the boss room into "alarm" mode when the fight starts: every light in the room fades to the alarm
/// colour and strobes for a few seconds, the map's base light dims a little, and an alarm loop plays.
/// When the boss dies everything fades back to normal. Put it on the boss (the boss must be a child of its room).
/// Started by the boss intro, or by itself when the fight starts if the boss has no intro.
/// </summary>
public class BossArenaAlarm : MonoBehaviour
{
    [Header("Lights")]
    [SerializeField] private Color alarmColor = new Color(1f, 0.45f, 0.1f, 1f);
    [SerializeField, Min(0.01f)] private float fadeTime = 0.6f;
    [Tooltip("How long the lights pulse before settling on a steady alarm colour.")]
    [SerializeField, Min(0f)] private float strobeTime = 3f;
    [Tooltip("Pulses per second.")]
    [SerializeField] private float strobeRate = 2f;
    [Range(0f, 1f)] [SerializeField] private float strobeDepth = 0.75f;
    [Tooltip("Multiplier for the map's global light while the fight lasts (lower = darker room, stronger orange).")]
    [Range(0f, 1f)] [SerializeField] private float ambientMultiplier = 0.7f;
    [Tooltip("Also tint the glow sprites driven by LightFlicker (lamp halos).")]
    [SerializeField] private bool tintGlowSprites = true;
    [SerializeField, Min(0.01f)] private float restoreTime = 2f;

    [Header("Audio")]
    [Tooltip("Alarm siren, played once when the lights turn orange. Cut off (with a short fade) when the strobe ends.")]
    [SerializeField] private AudioClip alarmSound;

    private struct LightState { public Light2D light; public Color color; }
    private struct GlowState { public SpriteRenderer sr; public Color color; }

    private readonly List<LightState> lights = new List<LightState>();
    private readonly List<GlowState> glows = new List<GlowState>();
    private Light2D globalLight;
    private float globalBase;
    private BossController boss;
    private AudioSource siren;
    private bool active;
    private float weight;    // 0 = normal, 1 = full alarm colour
    private float strobe = 1f;

    private void Awake()
    {
        boss = GetComponent<BossController>();
        BossController.BossDied += OnBossDied;
    }

    private void OnDestroy()
    {
        BossController.BossDied -= OnBossDied;
    }

    /// <summary>Starts the alarm (safe to call more than once).</summary>
    public void Begin()
    {
        if (active) return;
        active = true;
        Collect();
        StartCoroutine(Run());
    }

    private void Collect()
    {
        lights.Clear();
        glows.Clear();
        Transform room = transform.parent != null ? transform.parent : transform;

        foreach (Light2D l in room.GetComponentsInChildren<Light2D>(true))
        {
            if (l.lightType == Light2D.LightType.Global) continue;
            if (l.transform.IsChildOf(transform)) continue;                       // the boss' own lights
            if (l.GetComponentInParent<DoorStateLight>() != null) continue;       // door lights keep showing lock state
            if (l.GetComponentInParent<BossExitPortal>() != null) continue;
            lights.Add(new LightState { light = l, color = l.color });
        }

        if (tintGlowSprites)
            foreach (LightFlicker f in room.GetComponentsInChildren<LightFlicker>(true))
                if (f.glows != null)
                    foreach (SpriteRenderer sr in f.glows)
                        if (sr != null) glows.Add(new GlowState { sr = sr, color = sr.color });

        // The map-wide light that lights the floor (Default layer).
        foreach (Light2D l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
        {
            if (l.lightType != Light2D.LightType.Global) continue;
            foreach (int id in l.targetSortingLayers)
                if (id == SortingLayer.NameToID("Default")) { globalLight = l; break; }
            if (globalLight != null) break;
        }
        if (globalLight != null) globalBase = globalLight.intensity;
    }

    private IEnumerator Run()
    {
        if (boss != null) siren = boss.PlaySfxFor(alarmSound, Mathf.Max(strobeTime, fadeTime));

        float t = 0f;
        while (t < Mathf.Max(fadeTime, strobeTime))
        {
            t += Time.deltaTime;
            weight = Mathf.Clamp01(t / fadeTime);
            strobe = t < strobeTime
                ? 1f - strobeDepth * (0.5f + 0.5f * Mathf.Sin(t * strobeRate * Mathf.PI * 2f - Mathf.PI * 0.5f))
                : 1f;
            Apply();
            yield return null;
        }

        strobe = 1f;
        weight = 1f;
        Apply();
    }

    private void OnBossDied(BossController b)
    {
        if (b != boss || !active) return;
        StopAllCoroutines();
        if (siren != null) Destroy(siren.gameObject);
        // The boss object is destroyed shortly after dying, so the fade-back runs on a separate helper.
        var helper = new GameObject("BossArenaAlarm Restore").AddComponent<AlarmRestorer>();
        helper.Begin(this);
    }

    /// <summary>Called by the restorer each frame with a weight going from the current value to 0.</summary>
    internal void SetWeight(float w)
    {
        weight = w;
        strobe = 1f;
        Apply();
    }

    internal float CurrentWeight => weight;
    internal float RestoreTime => restoreTime;

    private void Apply()
    {
        foreach (LightState s in lights)
        {
            if (s.light == null) continue;
            Color c = Color.Lerp(s.color, alarmColor, weight) * strobe;
            c.a = s.color.a;
            s.light.color = c;
        }

        foreach (GlowState g in glows)
        {
            if (g.sr == null) continue;
            Color c = Color.Lerp(g.color, alarmColor, weight);
            c.a = g.sr.color.a;   // LightFlicker owns the alpha
            g.sr.color = c;
        }

        if (globalLight != null)
            globalLight.intensity = globalBase * Mathf.Lerp(1f, ambientMultiplier, weight);
    }

    /// <summary>Outlives the boss to fade the room back to normal.</summary>
    private class AlarmRestorer : MonoBehaviour
    {
        public void Begin(BossArenaAlarm alarm) => StartCoroutine(Run(alarm));

        private IEnumerator Run(BossArenaAlarm alarm)
        {
            // Copy what we need now; the boss may be destroyed mid-fade.
            var lights = new List<LightState>(alarm.lights);
            var glows = new List<GlowState>(alarm.glows);
            Light2D global = alarm.globalLight;
            float globalBase = alarm.globalBase, ambient = alarm.ambientMultiplier;
            Color alarmColor = alarm.alarmColor;
            float from = alarm.CurrentWeight, time = alarm.RestoreTime;

            for (float t = 0f; t <= time; t += Time.deltaTime)
            {
                float w = Mathf.Lerp(from, 0f, t / time);
                foreach (LightState s in lights)
                    if (s.light != null) { Color c = Color.Lerp(s.color, alarmColor, w); c.a = s.color.a; s.light.color = c; }
                foreach (GlowState g in glows)
                    if (g.sr != null) { Color c = Color.Lerp(g.color, alarmColor, w); c.a = g.sr.color.a; g.sr.color = c; }
                if (global != null) global.intensity = globalBase * Mathf.Lerp(1f, ambient, w);
                yield return null;
            }

            foreach (LightState s in lights) if (s.light != null) s.light.color = s.color;
            foreach (GlowState g in glows) if (g.sr != null) { Color c = g.color; c.a = g.sr.color.a; g.sr.color = c; }
            if (global != null) global.intensity = globalBase;
            Destroy(gameObject);
        }
    }
}
