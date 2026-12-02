using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Turns the boss room into "alarm" mode when the fight starts: every light in the room fades to the alarm
/// colour (optionally strobing first), the map's base light dims a little, and an alarm sound plays.
/// An intro can call PowerDown() first to switch the room's lights off one by one (and darken the whole map);
/// Begin() then brings them back in the alarm colour. When the boss dies everything fades back to normal.
/// Put it on the boss (the boss must be a child of its room). Without an intro the fight start calls Begin().
/// </summary>
public class BossArenaAlarm : MonoBehaviour
{
    [Header("Lights")]
    [SerializeField] private Color alarmColor = new Color(1f, 0.45f, 0.1f, 1f);
    [SerializeField, Min(0.01f)] private float fadeTime = 0.6f;
    [Tooltip("How long the lights pulse before settling on a steady alarm colour. 0 = no pulsing.")]
    [SerializeField, Min(0f)] private float strobeTime = 3f;
    [Tooltip("Pulses per second.")]
    [SerializeField] private float strobeRate = 2f;
    [Range(0f, 1f)] [SerializeField] private float strobeDepth = 0.75f;
    [Tooltip("Multiplier for the map's floor light while the fight lasts (lower = darker room, stronger alarm colour).")]
    [Range(0f, 1f)] [SerializeField] private float ambientMultiplier = 0.7f;
    [Tooltip("Also tint the glow sprites driven by LightFlicker (lamp halos).")]
    [SerializeField] private bool tintGlowSprites = true;
    [SerializeField, Min(0.01f)] private float restoreTime = 2f;

    [Header("Power down (used by intros)")]
    [Tooltip("Global lights are multiplied by this once every room light is off (0 = pitch black).")]
    [Range(0f, 1f)] [SerializeField] private float blackoutAmbient = 0.12f;

    [Header("Audio")]
    [Tooltip("Alarm sound, played once when the alarm colour comes on. Cut off (with a short fade) when the strobe/fade ends.")]
    [SerializeField] private AudioClip alarmSound;

    private struct LightState { public Light2D light; public Color color; }
    private struct GlowState { public SpriteRenderer sr; public Color color; }
    private struct GlobalState { public Light2D light; public float intensity; public bool floor; }

    private readonly List<LightState> lights = new List<LightState>();
    private readonly List<GlowState> glows = new List<GlowState>();
    private readonly List<GlobalState> globals = new List<GlobalState>();
    private BossController boss;
    private AudioSource siren;
    private bool collected, active, fromDark;
    private int offCount;          // the first offCount lights are switched off (power down)
    private float weight;          // 0 = normal colours, 1 = full alarm colour
    private float strobe = 1f;
    private float blackout = 1f;   // multiplier on global lights (1 = normal)
    private float blackoutAtBegin = 1f;

    public float BlackoutAmbient => blackoutAmbient;

    private void Awake()
    {
        boss = GetComponent<BossController>();
        BossController.BossDied += OnBossDied;
    }

    private void OnDestroy()
    {
        BossController.BossDied -= OnBossDied;
    }

    /// <summary>Switches the room lights off one by one (interval seconds apart) and darkens the map's global lights.</summary>
    public IEnumerator PowerDown(float interval)
    {
        Collect();
        int n = lights.Count;
        if (n == 0)
        {
            for (float t = 0f; t < 0.5f; t += Time.deltaTime) { blackout = Mathf.Lerp(1f, blackoutAmbient, t / 0.5f); Apply(); yield return null; }
        }
        for (int i = 0; i < n; i++)
        {
            offCount = i + 1;
            blackout = Mathf.Lerp(1f, blackoutAmbient, (i + 1f) / n);
            Apply();
            yield return new WaitForSeconds(interval);
        }
        blackout = blackoutAmbient;
        Apply();
    }

    /// <summary>Switches every room light off and darkens the global lights immediately (no fade).</summary>
    public void BlackoutNow()
    {
        Collect();
        offCount = lights.Count;
        blackout = blackoutAmbient;
        Apply();
    }

    /// <summary>Starts the alarm (safe to call more than once). After PowerDown the lights come back straight in the alarm colour.</summary>
    public void Begin()
    {
        if (active) return;
        active = true;
        Collect();
        fromDark = offCount > 0 || blackout < 1f;
        blackoutAtBegin = blackout;
        offCount = 0;
        StartCoroutine(Run());
    }

    private void Collect()
    {
        if (collected) return;
        collected = true;
        Transform room = transform.parent != null ? transform.parent : transform;

        foreach (Light2D l in room.GetComponentsInChildren<Light2D>(true))
        {
            if (l.lightType == Light2D.LightType.Global) continue;
            if (l.transform.IsChildOf(transform)) continue;                       // the boss' own lights
            if (l.GetComponentInParent<DoorStateLight>() != null) continue;       // door lights keep showing lock state
            if (l.GetComponentInParent<BossExitPortal>() != null) continue;
            lights.Add(new LightState { light = l, color = l.color });
        }
        // Power down sweeps across the room from left to right.
        lights.Sort((a, b) => a.light.transform.position.x.CompareTo(b.light.transform.position.x));

        if (tintGlowSprites)
            foreach (LightFlicker f in room.GetComponentsInChildren<LightFlicker>(true))
                if (f.glows != null)
                    foreach (SpriteRenderer sr in f.glows)
                        if (sr != null) glows.Add(new GlowState { sr = sr, color = sr.color });

        // Map-wide global lights. The one lighting the floor (Default layer) is also dimmed during the fight.
        int defaultId = SortingLayer.NameToID("Default");
        foreach (Light2D l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
        {
            if (l.lightType != Light2D.LightType.Global) continue;
            bool floor = false;
            foreach (int id in l.targetSortingLayers) if (id == defaultId) floor = true;
            globals.Add(new GlobalState { light = l, intensity = l.intensity, floor = floor });
        }
    }

    private IEnumerator Run()
    {
        if (boss != null) siren = boss.PlaySfxFor(alarmSound, Mathf.Max(strobeTime, fadeTime));

        float t = 0f;
        while (t < Mathf.Max(fadeTime, strobeTime))
        {
            t += Time.deltaTime;
            weight = Mathf.Clamp01(t / fadeTime);
            if (fromDark) blackout = Mathf.Lerp(blackoutAtBegin, 1f, weight);
            strobe = t < strobeTime
                ? 1f - strobeDepth * (0.5f + 0.5f * Mathf.Sin(t * strobeRate * Mathf.PI * 2f - Mathf.PI * 0.5f))
                : 1f;
            Apply();
            yield return null;
        }

        strobe = 1f;
        weight = 1f;
        blackout = 1f;
        fromDark = false;
        Apply();
    }

    private void OnBossDied(BossController b)
    {
        if (b != boss || !collected) return;
        StopAllCoroutines();
        if (siren != null) Destroy(siren.gameObject);
        // The boss object is destroyed shortly after dying, so the fade-back runs on a separate helper.
        var helper = new GameObject("BossArenaAlarm Restore").AddComponent<AlarmRestorer>();
        helper.Begin(this);
    }

    private void Apply()
    {
        for (int i = 0; i < lights.Count; i++)
        {
            LightState s = lights[i];
            if (s.light == null) continue;
            Color from = fromDark ? Color.black : s.color;
            Color c = i < offCount ? Color.black : Color.Lerp(from, alarmColor, weight) * strobe;
            c.a = s.color.a;
            s.light.color = c;
        }

        float glowLevel = blackout >= 1f ? 1f : Mathf.Clamp01(Mathf.InverseLerp(blackoutAmbient, 1f, blackout));
        foreach (GlowState g in glows)
        {
            if (g.sr == null) continue;
            Color c = Color.Lerp(g.color, alarmColor, weight) * glowLevel;
            c.a = g.sr.color.a;   // LightFlicker owns the alpha
            g.sr.color = c;
        }

        foreach (GlobalState gl in globals)
        {
            if (gl.light == null) continue;
            float fight = gl.floor ? Mathf.Lerp(1f, ambientMultiplier, weight) : 1f;
            gl.light.intensity = gl.intensity * fight * blackout;
        }
    }

    /// <summary>Outlives the boss to fade the room back to normal.</summary>
    private class AlarmRestorer : MonoBehaviour
    {
        public void Begin(BossArenaAlarm alarm) => StartCoroutine(Run(alarm));

        private IEnumerator Run(BossArenaAlarm alarm)
        {
            // Snapshot the current state; the boss may be destroyed mid-fade.
            var lights = new List<LightState>(alarm.lights);
            var glows = new List<GlowState>(alarm.glows);
            var globals = new List<GlobalState>(alarm.globals);
            var lightFrom = new List<Color>();
            foreach (LightState s in lights) lightFrom.Add(s.light != null ? s.light.color : s.color);
            var glowFrom = new List<Color>();
            foreach (GlowState g in glows) glowFrom.Add(g.sr != null ? g.sr.color : g.color);
            var globalFrom = new List<float>();
            foreach (GlobalState gl in globals) globalFrom.Add(gl.light != null ? gl.light.intensity : gl.intensity);
            float time = alarm.restoreTime;

            for (float t = 0f; t <= time; t += Time.deltaTime)
            {
                float k = t / time;
                for (int i = 0; i < lights.Count; i++)
                    if (lights[i].light != null) { Color c = Color.Lerp(lightFrom[i], lights[i].color, k); c.a = lights[i].color.a; lights[i].light.color = c; }
                for (int i = 0; i < glows.Count; i++)
                    if (glows[i].sr != null) { Color c = Color.Lerp(glowFrom[i], glows[i].color, k); c.a = glows[i].sr.color.a; glows[i].sr.color = c; }
                for (int i = 0; i < globals.Count; i++)
                    if (globals[i].light != null) globals[i].light.intensity = Mathf.Lerp(globalFrom[i], globals[i].intensity, k);
                yield return null;
            }

            foreach (LightState s in lights) if (s.light != null) s.light.color = s.color;
            foreach (GlowState g in glows) if (g.sr != null) { Color c = g.color; c.a = g.sr.color.a; g.sr.color = c; }
            foreach (GlobalState gl in globals) if (gl.light != null) gl.light.intensity = gl.intensity;
            Destroy(gameObject);
        }
    }
}
