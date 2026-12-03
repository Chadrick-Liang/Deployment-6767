using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;

/// <summary>
/// Final boss entrance, played by FinalBossEncounter before phase 1:
///   1. The room is dark from the moment the scene starts (room lights off, global lights way down;
///      the player keeps its own light).
///   2. A pause in the dark, then the Director's eye sputters on and glows.
///   3. The wall lights come back one by one in the alarm colour, nearest to the Director first,
///      and the room's ambient light returns.
///   4. The Director retracts and his name appears.
///   5. The fight starts (shooting is blocked until then).
/// The room stays in the alarm colour for the rest of the fight (untick Keep Alarm to fade back instead).
/// Lights are switched off by colour, so LightFlicker can keep animating their intensity.
/// </summary>
public class FinalBossIntro : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DirectorBoss director;
    [Tooltip("Draws the Director's eye glow (on the Director).")]
    [SerializeField] private DirectorPodPing eye;
    [Tooltip("Parent of the room's wall lights (the room's 'Lights' object).")]
    [SerializeField] private Transform roomLights;

    [Header("Darkness")]
    [Tooltip("Global lights are multiplied by this while dark (0 = pitch black; the player's own light still shows).")]
    [Range(0f, 1f)] [SerializeField] private float blackoutAmbient = 0.08f;
    [Tooltip("Pause in the dark before the eye comes on.")]
    [SerializeField, Min(0f)] private float darkHold = 1.2f;

    [Header("Eye")]
    [SerializeField, Min(0.05f)] private float eyeIgniteTime = 0.9f;
    [Tooltip("Pause with only the eye glowing.")]
    [SerializeField, Min(0f)] private float eyeHold = 0.8f;

    [Header("Lights on")]
    [SerializeField] private Color alarmColor = new Color(1f, 0.18f, 0.22f, 1f);
    [Tooltip("Time between one wall light coming on and the next.")]
    [SerializeField, Min(0f)] private float lightInterval = 0.22f;
    [Tooltip("How long each light takes to stutter on.")]
    [SerializeField, Min(0.01f)] private float lightOnTime = 0.25f;
    [SerializeField, Range(0f, 1f)] private float lightOnShake = 0.06f;
    [Tooltip("Keep the wall lights in the alarm colour for the whole fight. Off = fade back to their own colours.")]
    [SerializeField] private bool keepAlarm = true;
    [SerializeField, Min(0.1f)] private float fadeBackTime = 2f;
    [Tooltip("Multiplier for the floor's global light during the fight (lower = darker room, stronger red).")]
    [Range(0f, 1f)] [SerializeField] private float fightAmbient = 0.85f;
    [Tooltip("The floor's global light is tinted toward this during the alarm (red light barely shows on the blue floor otherwise).")]
    [SerializeField] private Color ambientAlarmColor = new Color(0.9f, 0.35f, 0.42f, 1f);
    [Range(0f, 1f)] [SerializeField] private float ambientAlarmTint = 0.55f;

    [Header("Light fixtures")]
    [Tooltip("The room's WallLightTiles tilemap. Each fixture swaps to its alarm tile when its light comes on.")]
    [SerializeField] private Tilemap fixtureTiles;
    [Tooltip("Pairs of tiles: normal -> alarm (e.g. light_blue_h -> light_red_h).")]
    [SerializeField] private TileSwap[] fixtureSwaps = new TileSwap[0];

    [System.Serializable]
    public struct TileSwap { public TileBase normal; public TileBase alarm; }

    [Header("Phase 1 -> 2 transition")]
    [Tooltip("How long the transition lasts before the hands come down.")]
    [SerializeField, Min(0.5f)] private float transitionTime = 2.8f;
    [Tooltip("Times the Director's eye flashes during the transition.")]
    [SerializeField, Min(1)] private int eyeFlashes = 3;
    [Tooltip("Constant rumble during the transition, plus bigger hits.")]
    [SerializeField, Range(0f, 1f)] private float rumbleShake = 0.16f;
    [SerializeField, Range(0f, 1f)] private float hitShake = 0.45f;
    [SerializeField] private Color debrisColor = new Color(0.42f, 0.43f, 0.5f, 1f);
    [SerializeField] private Color dustColor = new Color(0.6f, 0.6f, 0.66f, 0.4f);
    [Tooltip("Debris pieces per second falling from the top wall (more toward the end).")]
    [SerializeField] private Vector2 debrisRate = new Vector2(12f, 45f);
    [Tooltip("Where the hands will break through (their objects). Extra debris lands here at the end.")]
    [SerializeField] private Transform[] breachPoints = new Transform[0];
    [SerializeField] private AudioClip rumbleSound;
    [SerializeField] private AudioClip breachSound;

    [Header("Name")]
    [SerializeField] private string bossName = "The Director";
    [SerializeField] private string bossSubtitle = "";
    [SerializeField, Min(0.1f)] private float nameHoldTime = 2.2f;
    [Tooltip("The fight starts this long after the Director starts retracting.")]
    [SerializeField, Min(0f)] private float fightStartDelay = 1.6f;

    [Header("Player")]
    [Tooltip("The player can move during the intro, but can't attack until the fight starts.")]
    [SerializeField] private bool blockAttacks = true;

    [Header("Audio")]
    [SerializeField] private AudioClip eyeOnSound;
    [Tooltip("Played as each wall light comes on.")]
    [SerializeField] private AudioClip lightOnSound;
    [SerializeField] private AudioClip alarmSound;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

    private class LightState { public Light2D light; public Color color; public float level; }
    private class GlobalState { public Light2D light; public float intensity; public Color color; public bool floor; }

    private readonly List<LightState> lights = new List<LightState>();
    private readonly List<GlobalState> globals = new List<GlobalState>();
    private float ambient = 1f;      // multiplier on global lights
    private float alarm;             // 0 = own colours, 1 = alarm colour
    private bool collected, dark, played;
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private Behaviour blockedWeapon;

    public bool Played => played;

    // ---------------------------------------------------------------- setup

    private void Start()
    {
        // Dark from the first frame, so the room never shows lit before the intro.
        if (isActiveAndEnabled && !played)
        {
            BlackoutNow();
            HideDirector();
            if (blockAttacks) BlockAttacks();
        }
    }

    private void OnDisable() => UnblockAttacks();

    /// <summary>Plays the whole entrance. Returns when the fight should start.</summary>
    public IEnumerator Play()
    {
        played = true;
        if (blockAttacks) BlockAttacks();
        BlackoutNow();
        HideDirector();

        // 1. Hold in the dark.
        yield return new WaitForSeconds(darkHold);

        // 2. The eye sputters on.
        if (eyeOnSound != null) SfxPlayer.Play(eyeOnSound, EyeWorldPos(), audioOutput, 0.03f);
        for (float t = 0f; t < eyeIgniteTime; t += Time.deltaTime)
        {
            float k = t / eyeIgniteTime;
            float level = k < 0.6f
                ? (Random.value < 0.45f ? Random.Range(0.25f, 0.7f) : 0f)   // sputtering
                : Mathf.Lerp(0.6f, 1f, (k - 0.6f) / 0.4f);                 // catches and holds
            SetEye(level, Vector2.zero);
            yield return null;
        }
        SetEye(1f, Vector2.zero);
        yield return new WaitForSeconds(eyeHold);

        // 3. Wall lights come on one by one in the alarm colour, nearest to the Director first.
        if (alarmSound != null) SfxPlayer.Play(alarmSound, transform.position, audioOutput, 0f);
        alarm = 1f;
        Vector3 from = EyeWorldPos();
        lights.Sort((a, b) => Dist(a, from).CompareTo(Dist(b, from)));
        for (int i = 0; i < lights.Count; i++)
        {
            StartCoroutine(SwitchOn(lights[i], i == 0));   // the first light lands on him and reveals him
            float k = (i + 1f) / lights.Count;
            StartCoroutine(FadeAmbient(Mathf.Lerp(blackoutAmbient, 1f, k), lightInterval));
            yield return new WaitForSeconds(lightInterval);
        }
        yield return new WaitForSeconds(lightOnTime);
        dark = false;

        // 4. The Director retracts, the eye fades, the name appears.
        if (director != null) director.Retract();
        StartCoroutine(FadeEye(0.5f));
        BossNameCard.Show(bossName, bossSubtitle ?? "", nameHoldTime, alarmColor);
        yield return new WaitForSeconds(fightStartDelay);

        // 5. Fight.
        UnblockAttacks();
        if (!keepAlarm) StartCoroutine(FadeAlarmBack());
    }

    // ---------------------------------------------------------------- phase transitions

    /// <summary>True if this component has a transition for that phase (FinalBossEncounter asks before waiting).</summary>
    public bool HasTransition(int toPhase) => toPhase == 2;

    /// <summary>
    /// Phase 1 -> 2: the Director's eye flashes red, the wall lights flicker, dust and debris rain down the top wall
    /// and the room rumbles, ending in a burst where the hands break through.
    /// </summary>
    public IEnumerator PhaseTransition(int toPhase)
    {
        if (toPhase != 2) yield break;
        Collect();
        if (rumbleSound != null) SfxPlayer.Play(rumbleSound, transform.position, audioOutput, 0f);

        Vector2 offset = eye != null ? eye.RetractedEyeOffset : Vector2.zero;
        float flashLen = transitionTime * 0.55f / Mathf.Max(1, eyeFlashes);
        float nextHit = transitionTime * 0.35f;
        float debrisDebt = 0f;
        float t = 0f;
        while (t < transitionTime)
        {
            t += Time.deltaTime;
            float k = t / transitionTime;

            // Eye: sharp red flashes, then holds bright to the end.
            float eyeLevel;
            if (t < flashLen * eyeFlashes)
            {
                float f = (t % flashLen) / flashLen;
                eyeLevel = f < 0.35f ? 1f : Mathf.Lerp(1f, 0.15f, (f - 0.35f) / 0.65f);
            }
            else eyeLevel = 0.85f + 0.15f * Random.value;
            SetEye(eyeLevel, offset);

            // Wall lights stutter (worse in the middle), the alarm keeps its colour.
            float chaos = Mathf.Sin(k * Mathf.PI);
            foreach (LightState s in lights)
                if (Random.value < 0.35f) s.level = Random.value < 0.4f + 0.4f * chaos ? Random.Range(0f, 0.35f) : 1f;

            // Rumble with a couple of bigger hits.
            CameraShaker.Shake(rumbleShake * (0.5f + chaos));
            if (t >= nextHit)
            {
                CameraShaker.Shake(hitShake);
                nextHit += transitionTime * 0.3f;
                DebrisBurst(null, 14);
            }

            // Dust and debris falling down the top wall.
            debrisDebt += Mathf.Lerp(debrisRate.x, debrisRate.y, k) * Time.deltaTime;
            while (debrisDebt >= 1f) { debrisDebt -= 1f; FallingDebris(null); }
            yield return null;
        }

        // Breach: big hit and a shower where each hand comes through.
        if (breachSound != null) SfxPlayer.Play(breachSound, transform.position, audioOutput, 0f);
        CameraShaker.Shake(Mathf.Max(hitShake, 0.6f));
        if (breachPoints != null && breachPoints.Length > 0)
            foreach (Transform b in breachPoints) DebrisBurst(b, 28);
        else DebrisBurst(null, 40);

        foreach (LightState s in lights) s.level = 1f;
        StartCoroutine(FadeEye(0.6f, offset));
    }

    private ParticleSystem debris, dust;
    private bool wallKnown;
    private float wallY, wallMinX, wallMaxX;

    // The line where the top wall meets the floor, from the room's Walls tilemap.
    private void FindTopWall()
    {
        if (wallKnown) return;
        wallKnown = true;
        Tilemap walls = fixtureTiles != null && fixtureTiles.transform.parent != null
            ? fixtureTiles.transform.parent.Find("Walls")?.GetComponent<Tilemap>() : null;
        if (walls != null)
        {
            walls.CompressBounds();
            BoundsInt c = walls.cellBounds;
            Vector3 lo = walls.CellToWorld(new Vector3Int(c.xMin + 1, c.yMax - 1, 0));
            Vector3 hi = walls.CellToWorld(new Vector3Int(c.xMax - 1, c.yMax - 1, 0));
            wallY = lo.y; wallMinX = lo.x; wallMaxX = hi.x;
        }
        else { wallY = 5f; wallMinX = -10f; wallMaxX = 10f; }
    }

    private void EnsureParticles()
    {
        if (debris != null) return;
        debris = ParticleFactory.Debris(transform, debrisColor, "Enemies", 40);
        var m = debris.main;
        m.gravityModifier = 1.6f;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
        dust = ParticleFactory.Steam(transform, dustColor, "Enemies", 39);
        var d = dust.main;
        d.gravityModifier = 0.25f;
        d.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.4f);
    }

    // One piece sliding down the top wall face (x random, or around a breach point).
    private void FallingDebris(Transform around)
    {
        FindTopWall();
        EnsureParticles();
        float x = around != null ? around.position.x + Random.Range(-1.2f, 1.2f) : Random.Range(wallMinX, wallMaxX);
        var p = new ParticleSystem.EmitParams
        {
            position = new Vector3(x, wallY + Random.Range(0.1f, 0.9f), 0f),
            velocity = new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(-0.5f, 0f), 0f),
            applyShapeToPosition = false
        };
        debris.Emit(p, 1);
        if (Random.value < 0.35f)
        {
            p.velocity = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(-0.6f, -0.2f), 0f);
            dust.Emit(p, 1);
        }
    }

    private void DebrisBurst(Transform around, int count)
    {
        for (int i = 0; i < count; i++) FallingDebris(around);
    }

    private IEnumerator FadeEye(float time, Vector2 offset)
    {
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            SetEye(1f - t / time, offset);
            yield return null;
        }
        SetEye(0f, offset);
    }

    // ---------------------------------------------------------------- lights

    /// <summary>Room lights off and global lights down, immediately.</summary>
    public void BlackoutNow()
    {
        Collect();
        dark = true;
        foreach (LightState s in lights) s.level = 0f;
        ambient = blackoutAmbient;
        Apply();
    }

    private IEnumerator SwitchOn(LightState s, bool revealDirector = false)
    {
        if (lightOnSound != null && s.light != null) SfxPlayer.Play(lightOnSound, s.light.transform.position, audioOutput, 0.08f);
        CameraShaker.Shake(lightOnShake);
        if (s.light != null) SwapFixture(s.light.transform.position, true);
        for (float t = 0f; t < lightOnTime; t += Time.deltaTime)
        {
            float k = t / lightOnTime;
            s.level = k < 0.7f ? (Random.value < 0.5f ? 1f : 0.1f) : 1f;   // stutters, then holds
            if (revealDirector) SetDirectorVisible(s.level > 0.5f);         // blinks in exactly with the light
            yield return null;
        }
        s.level = 1f;
        if (revealDirector) { SetDirectorVisible(true); hiddenRenderers.Clear(); }
    }

    private IEnumerator FadeAmbient(float to, float time)
    {
        float start = ambient;
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            ambient = Mathf.Lerp(start, to, t / time);
            yield return null;
        }
        ambient = to;
    }

    private IEnumerator FadeAlarmBack()
    {
        for (float t = 0f; t < fadeBackTime; t += Time.deltaTime)
        {
            alarm = 1f - t / fadeBackTime;
            yield return null;
        }
        alarm = 0f;
        foreach (LightState s in lights) if (s.light != null) SwapFixture(s.light.transform.position, false);
    }

    // Lights are driven every frame (LateUpdate, after LightFlicker) by colour only.
    private void LateUpdate()
    {
        if (collected) Apply();
    }

    private void Apply()
    {
        foreach (LightState s in lights)
        {
            if (s.light == null) continue;
            Color c = Color.Lerp(s.color, alarmColor, alarm) * s.level;
            c.a = s.color.a;
            s.light.color = c;
        }
        foreach (GlobalState g in globals)
        {
            if (g.light == null) continue;
            float fight = g.floor && !dark ? Mathf.Lerp(1f, fightAmbient, alarm) : 1f;
            g.light.intensity = g.intensity * ambient * fight;
            if (g.floor) g.light.color = Color.Lerp(g.color, ambientAlarmColor, alarm * ambientAlarmTint);
        }
    }

    private void Collect()
    {
        if (collected) return;
        collected = true;

        if (roomLights != null)
            foreach (Light2D l in roomLights.GetComponentsInChildren<Light2D>(true))
                if (l.lightType != Light2D.LightType.Global)
                    lights.Add(new LightState { light = l, color = l.color, level = 1f });

        int defaultId = SortingLayer.NameToID("Default");
        foreach (Light2D l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
        {
            if (l.lightType != Light2D.LightType.Global) continue;
            bool floor = false;
            foreach (int id in l.targetSortingLayers) if (id == defaultId) floor = true;
            globals.Add(new GlobalState { light = l, intensity = l.intensity, color = l.color, floor = floor });
        }
    }

    // The fixture tile sits within a cell or two of its light.
    private void SwapFixture(Vector3 lightPos, bool toAlarm)
    {
        if (fixtureTiles == null || fixtureSwaps == null) return;
        Vector3Int c = fixtureTiles.WorldToCell(lightPos);
        for (int dx = -2; dx <= 1; dx++)
        for (int dy = -2; dy <= 1; dy++)
        {
            var cell = new Vector3Int(c.x + dx, c.y + dy, c.z);
            TileBase t = fixtureTiles.GetTile(cell);
            if (t == null) continue;
            foreach (TileSwap sw in fixtureSwaps)
            {
                TileBase from = toAlarm ? sw.normal : sw.alarm;
                TileBase to = toAlarm ? sw.alarm : sw.normal;
                if (t == from && to != null) { fixtureTiles.SetTile(cell, to); return; }
            }
        }
    }

    // ---------------------------------------------------------------- director

    // Like Boss 1: the body is hidden in the dark, only the eye shows.
    private void HideDirector()
    {
        if (director == null || hiddenRenderers.Count > 0) return;
        foreach (Renderer r in director.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.enabled || r is LineRenderer || r is ParticleSystemRenderer) continue;
            r.enabled = false;
            hiddenRenderers.Add(r);
        }
    }

    private void SetDirectorVisible(bool on)
    {
        foreach (Renderer r in hiddenRenderers) if (r != null) r.enabled = on;
    }

    // ---------------------------------------------------------------- eye

    // While the Director is hidden only the eye sprite glows (like Boss 1's core); its light comes on with him.
    private void SetEye(float level, Vector2 offset)
    {
        if (eye != null) eye.SetEyeLevel(level, offset, hiddenRenderers.Count == 0);
    }

    private IEnumerator FadeEye(float time)
    {
        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            SetEye(1f - t / time, Vector2.zero);
            yield return null;
        }
        SetEye(0f, Vector2.zero);
    }

    private Vector3 EyeWorldPos()
    {
        if (eye != null) { var e = eye.transform.Find("LaserEye"); if (e != null) return e.position; }
        return director != null ? director.transform.position : transform.position;
    }

    private static float Dist(LightState s, Vector3 p) => s.light != null ? (s.light.transform.position - p).sqrMagnitude : float.MaxValue;

    // ---------------------------------------------------------------- player

    private void BlockAttacks()
    {
        if (blockedWeapon != null) return;
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;
        WeaponShoot w = player.transform.root.GetComponentInChildren<WeaponShoot>();
        if (w != null && w.enabled) { w.enabled = false; blockedWeapon = w; }
    }

    private void UnblockAttacks()
    {
        if (blockedWeapon != null) blockedWeapon.enabled = true;
        blockedWeapon = null;
    }
}
