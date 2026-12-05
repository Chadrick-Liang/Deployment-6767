using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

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
///
/// Phase 2 -> 3: the eye flashes red, faster and faster, while red "signal hijack" glitch bars streak across the
/// screen; it ends with a red shockwave from the eye and the room dims.
/// Phase 3 blackout: missiles that land near a wall light (DirectorMissileAttack aims some at them) break it -
/// it sparks, flickers and dies. Each light lost darkens the room further, until only the Director's eye, the player
/// and the attacks (which carry their own light) are left.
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
    [Tooltip("The breach is an instant hit: its sound is faded out after this many seconds.")]
    [SerializeField, Min(0.1f)] private float breachSoundTime = 1f;

    [Header("Phase 2 -> 3 transition")]
    [SerializeField, Min(0.5f)] private float phase3TransitionTime = 1.8f;
    [Tooltip("Times the eye flashes; they speed up toward the end.")]
    [SerializeField, Min(1)] private int phase3EyeFlashes = 4;
    [Tooltip("Colour of the glitch bars streaking across the screen (alpha = strength). Alpha 0 = no glitch.")]
    [SerializeField] private Color glitchColor = new Color(1f, 0.1f, 0.16f, 0.7f);
    [Tooltip("Glitch bars per second at the peak.")]
    [SerializeField, Min(0f)] private float glitchBarsPerSecond = 22f;
    [Tooltip("Strength of the scanline static at the end of the transition (0..1).")]
    [SerializeField, Range(0f, 1f)] private float glitchStatic = 0.2f;
    [Tooltip("Strength of the red wash on each eye flash (0..1).")]
    [SerializeField, Range(0f, 1f)] private float glitchTint = 0.12f;
    [Tooltip("Gentle rumble during the transition (kept low on purpose).")]
    [SerializeField, Range(0f, 1f)] private float phase3Rumble = 0.04f;
    [SerializeField] private Color shockwaveColor = new Color(1f, 0.15f, 0.2f, 0.8f);
    [Tooltip("World diameter the shockwave grows to.")]
    [SerializeField, Min(1f)] private float shockwaveSize = 30f;
    [SerializeField, Min(0.1f)] private float shockwaveTime = 1f;
    [SerializeField] private AudioClip overrideSound;
    [SerializeField] private AudioClip shockwaveSound;

    [Header("Phase 3 blackout")]
    [Tooltip("How dark the room is when phase 3 starts, before any light is broken (0 = as now, 1 = black).")]
    [Range(0f, 1f)] [SerializeField] private float phase3StartDarkness = 0.4f;
    [Tooltip("Darkness per second the room moves toward its target (smooth dimming).")]
    [SerializeField, Min(0.05f)] private float darkenSpeed = 0.35f;
    [Tooltip("A missile breaks a wall light if it lands within its blast radius plus this.")]
    [SerializeField, Min(0f)] private float lightHitPadding = 0.6f;
    [Tooltip("How long a hit light sparks and flickers before it dies.")]
    [SerializeField, Min(0.05f)] private float lightBreakTime = 0.7f;
    [SerializeField] private Color sparkHot = new Color(1f, 0.95f, 0.75f, 1f);
    [SerializeField] private Color sparkCool = new Color(1f, 0.55f, 0.15f, 1f);
    [SerializeField, Min(0)] private int breakSparks = 30;
    [SerializeField, Range(0f, 1f)] private float breakShake = 0.05f;
    [Tooltip("Tint of a dead light's fixture tile.")]
    [SerializeField] private Color deadFixtureTint = new Color(0.3f, 0.3f, 0.35f, 1f);
    [Tooltip("When the fight is won the room's ambient light comes back over this long (broken lights stay off).")]
    [SerializeField, Min(0.1f)] private float victoryLightTime = 2.5f;
    [SerializeField] private AudioClip lightSparkSound;
    [SerializeField] private AudioClip lightBreakSound;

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

    private class LightState { public Light2D light; public Color color; public float level; public bool broken, dead; }
    private class GlobalState { public Light2D light; public float intensity; public Color color; public bool floor, warnings; }

    private readonly List<LightState> lights = new List<LightState>();
    private readonly List<GlobalState> globals = new List<GlobalState>();
    private float ambient = 1f;      // multiplier on global lights
    private float alarm;             // 0 = own colours, 1 = alarm colour
    private float darkness;          // phase 3: 0 = normal, 1 = only lights that carry their own (eye, player, attacks)
    private bool blackout;           // phase 3 darkening is running
    private bool lightsRestored;     // fight won: ambient back
    private ParticleSystem lightSparks;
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
        PlayFor(eyeOnSound, EyeWorldPos(), eyeIgniteTime + eyeHold, 0.03f);   // until the lights start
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
        PlayFor(alarmSound, transform.position, lights.Count * lightInterval + lightOnTime, 0f);   // until every light is on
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
    public bool HasTransition(int toPhase) => toPhase == 2 || toPhase == 3;

    /// <summary>
    /// Phase 1 -> 2: the Director's eye flashes red, the wall lights flicker, dust and debris rain down the top wall
    /// and the room rumbles, ending in a burst where the hands break through.
    /// </summary>
    public IEnumerator PhaseTransition(int toPhase)
    {
        if (toPhase == 3) { yield return Phase3Transition(); yield break; }
        if (toPhase != 2) yield break;
        Collect();
        PlayFor(rumbleSound, transform.position, transitionTime, 0f);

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
        PlayFor(breachSound, transform.position, breachSoundTime, 0f, 0.4f);
        CameraShaker.Shake(Mathf.Max(hitShake, 0.6f));
        if (breachPoints != null && breachPoints.Length > 0)
            foreach (Transform b in breachPoints) DebrisBurst(b, 28);
        else DebrisBurst(null, 40);

        foreach (LightState s in lights) s.level = 1f;
        StartCoroutine(FadeEye(0.6f, offset));
    }

    // ---------------------------------------------------------------- phase 2 -> 3

    /// <summary>
    /// The Director takes over: his eye flashes red faster and faster while red glitch bars streak across the screen
    /// (his signal hijacking the room), then a red shockwave bursts from the eye and the room starts to go dark.
    /// The eye stays lit; the Director keeps it glowing from here (DirectorBoss).
    /// </summary>
    private IEnumerator Phase3Transition()
    {
        Collect();
        PlayFor(overrideSound, transform.position, phase3TransitionTime, 0f);
        Vector2 offset = eye != null ? eye.RetractedEyeOffset : Vector2.zero;
        GlitchOverlay glitch = glitchColor.a > 0.001f ? GlitchOverlay.Create(glitchColor) : null;

        // Flash times: the gaps shrink toward the end.
        int n = Mathf.Max(1, phase3EyeFlashes);
        var flashAt = new float[n];
        float window = phase3TransitionTime * 0.85f;
        for (int i = 0; i < n; i++) flashAt[i] = window * (1f - Mathf.Pow(1f - (i + 0.5f) / n, 0.6f));

        int next = 0;
        float lastFlash = -10f, glitchDebt = 0f, t = 0f;
        while (t < phase3TransitionTime)
        {
            t += Time.deltaTime;
            float k = t / phase3TransitionTime;

            if (next < n && t >= flashAt[next])
            {
                next++;
                lastFlash = t;
                DirectorFx.Ring(EyePos(offset), shockwaveColor, 0.6f, 2.6f, 0.35f);
                if (glitch != null)
                {
                    glitch.Burst(3 + next);
                    if (next % 2 == 0) glitch.Tear();   // a tear band on every other flash
                    glitch.Tint(glitchTint * Mathf.Lerp(0.5f, 1f, k));
                }
            }
            float since = t - lastFlash;
            float eyeLevel = since < 0.08f ? 1f : Mathf.Lerp(1f, 0.3f + 0.3f * k, Mathf.Clamp01((since - 0.08f) / 0.25f));
            SetEye(eyeLevel, offset);

            if (glitch != null)
            {
                glitch.SetStatic(Mathf.Lerp(0.1f, glitchStatic, k));
                glitchDebt += glitchBarsPerSecond * Mathf.Lerp(0.3f, 1f, k) * Time.deltaTime;
                while (glitchDebt >= 1f) { glitchDebt -= 1f; glitch.Bar(); }
            }
            if (phase3Rumble > 0f) CameraShaker.Shake(phase3Rumble * k);
            yield return null;
        }

        // The shockwave: the Director's signal floods the room and the darkness begins.
        if (shockwaveSound != null) SfxPlayer.Play(shockwaveSound, EyePos(offset), audioOutput, 0f);   // plays in full (not cut with the rings)
        DirectorFx.Ring(EyePos(offset), shockwaveColor, 1f, shockwaveSize, shockwaveTime, "Enemies", 45, thin: true);
        DirectorFx.Ring(EyePos(offset), new Color(shockwaveColor.r, shockwaveColor.g, shockwaveColor.b, shockwaveColor.a * 0.5f),
                        0.5f, shockwaveSize * 0.8f, shockwaveTime * 1.2f);
        if (glitch != null) { glitch.Burst(8); glitch.Tear(); glitch.Tint(glitchTint); glitch.FadeAndDestroy(0.3f); }
        SetEye(1f, offset);
        BeginBlackout();
    }

    private Vector2 EyePos(Vector2 offset) => (Vector2)EyeWorldPos() + offset;

    // One-shot through Audio Output, faded out after maxDuration (the length of what it belongs to).
    private void PlayFor(AudioClip clip, Vector3 pos, float maxDuration, float pitchVariation, float fadeOut = 0.15f)
    {
        if (clip != null) SfxPlayer.PlayFor(clip, pos, audioOutput, Mathf.Max(0.05f, maxDuration), pitchVariation, fadeOut);
    }

    // ---------------------------------------------------------------- phase 3 blackout

    /// <summary>Starts the phase 3 darkening (the room dims to Phase 3 Start Darkness, then more per broken light).</summary>
    public void BeginBlackout()
    {
        Collect();
        blackout = true;
    }

    /// <summary>The fight is won: the room's ambient light comes back (broken wall lights stay dead).</summary>
    public void EndBlackout()
    {
        blackout = false;
        lightsRestored = true;
    }

    /// <summary>Wall lights not yet hit.</summary>
    public int WallLightsLeft
    {
        get
        {
            int n = 0;
            foreach (LightState s in lights) if (!s.broken && s.light != null) n++;
            return n;
        }
    }

    /// <summary>
    /// A spot to aim a missile at to break a wall light: the unbroken light nearest 'near' (not one in 'taken'),
    /// pulled 'inset' into the room so the blast lands on the floor at the foot of the wall. False if none are left.
    /// </summary>
    public bool TryGetLightTarget(Vector2 near, ICollection<Light2D> taken, float inset, out Light2D light, out Vector2 aim)
    {
        light = null; aim = near;
        float best = float.MaxValue;
        foreach (LightState s in lights)
        {
            if (s.broken || s.light == null || (taken != null && taken.Contains(s.light))) continue;
            float d = ((Vector2)s.light.transform.position - near).sqrMagnitude;
            if (d < best) { best = d; light = s.light; }
        }
        if (light == null) return false;
        Vector2 p = light.transform.position;
        Vector2 inward = RoomCenter() - p;
        aim = p + (inward.sqrMagnitude > 0.0001f ? inward.normalized * inset : Vector2.zero);
        return true;
    }

    /// <summary>Breaks this wall light (a missile aimed at it landed). Phase 3 only.</summary>
    public void BreakLight(Light2D light)
    {
        if (!blackout || light == null) return;
        foreach (LightState s in lights)
            if (s.light == light && !s.broken) { StartCoroutine(BreakLight(s)); return; }
    }

    /// <summary>A blast at 'point' with this radius breaks every wall light it reaches (phase 3 only).</summary>
    public void BlastAt(Vector2 point, float radius)
    {
        if (!blackout) return;
        float reach = radius + lightHitPadding;
        foreach (LightState s in lights)
        {
            if (s.broken || s.light == null) continue;
            if (Vector2.Distance(point, s.light.transform.position) <= reach) StartCoroutine(BreakLight(s));
        }
    }

    private Vector2 RoomCenter()
    {
        if (lights.Count == 0) return transform.position;
        Vector2 sum = Vector2.zero; int n = 0;
        foreach (LightState s in lights) if (s.light != null) { sum += (Vector2)s.light.transform.position; n++; }
        return n > 0 ? sum / n : (Vector2)transform.position;
    }

    // The light spits sparks and stutters (brighter than normal, then out), then dies for good.
    private IEnumerator BreakLight(LightState s)
    {
        s.broken = true;
        Vector3 pos = s.light.transform.position;
        EnsureLightSparks();
        PlayFor(lightSparkSound, pos, lightBreakTime, 0.1f);   // cut as the light pops

        LightFlicker flicker = s.light.GetComponentInParent<LightFlicker>();
        float sparkDebt = 0f;
        for (float t = 0f; t < lightBreakTime; t += Time.deltaTime)
        {
            float k = t / lightBreakTime;
            if (Random.value < 0.5f) s.level = Random.value < 0.55f - 0.35f * k ? Random.Range(1f, 1.8f) : Random.Range(0f, 0.15f);
            sparkDebt += 30f * (1f - k) * Time.deltaTime;
            while (sparkDebt >= 1f) { sparkDebt -= 1f; ParticleFactory.EmitAt(lightSparks, pos, Random.Range(1, 4)); }
            yield return null;
        }

        // Pop: a last burst of sparks and it's gone.
        if (lightBreakSound != null) SfxPlayer.Play(lightBreakSound, pos, audioOutput, 0.1f);
        ParticleFactory.EmitAt(lightSparks, pos, breakSparks);
        CameraShaker.Shake(breakShake);
        s.level = 0f;
        s.dead = true;
        if (flicker != null)
        {
            flicker.enabled = false;
            if (flicker.glows != null) foreach (SpriteRenderer g in flicker.glows) if (g != null) g.enabled = false;
        }
        if (s.light != null) s.light.enabled = false;
        DimFixture(pos);
    }

    private void EnsureLightSparks()
    {
        if (lightSparks != null) return;
        lightSparks = ParticleFactory.Sparks(transform, sparkHot, sparkCool, "Enemies", 40);
        var m = lightSparks.main;
        m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 6f);
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
    }

    // The fixture tile goes dark too.
    private void DimFixture(Vector3 lightPos)
    {
        if (fixtureTiles == null) return;
        Vector3Int c = fixtureTiles.WorldToCell(lightPos);
        for (int dx = -2; dx <= 1; dx++)
        for (int dy = -2; dy <= 1; dy++)
        {
            var cell = new Vector3Int(c.x + dx, c.y + dy, c.z);
            if (fixtureTiles.GetTile(cell) == null) continue;
            fixtureTiles.SetTileFlags(cell, TileFlags.None);
            fixtureTiles.SetColor(cell, deadFixtureTint);
        }
    }

    private float DarknessTarget()
    {
        if (lightsRestored || !blackout) return 0f;
        int total = 0, dead = 0;
        foreach (LightState s in lights) { if (s.light == null && !s.dead) continue; total++; if (s.dead) dead++; }
        return total > 0 ? Mathf.Lerp(phase3StartDarkness, 1f, (float)dead / total) : 1f;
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
        if (s.light != null) PlayFor(lightOnSound, s.light.transform.position, lightOnTime, 0.08f);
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
        if (!collected) return;
        if (blackout || darkness > 0f)
        {
            float speed = lightsRestored ? 1f / victoryLightTime : darkenSpeed;
            darkness = Mathf.MoveTowards(darkness, DarknessTarget(), speed * Time.deltaTime);
        }
        Apply();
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
            float dim = g.warnings ? 1f : 1f - darkness;   // warning shapes stay readable in the dark
            g.light.intensity = g.intensity * ambient * fight * dim;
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
        int warningId = SortingLayer.NameToID("Telegraph");
        foreach (Light2D l in FindObjectsByType<Light2D>(FindObjectsSortMode.None))
        {
            if (l.lightType != Light2D.LightType.Global) continue;
            bool floor = false, onlyWarnings = l.targetSortingLayers.Length > 0;
            foreach (int id in l.targetSortingLayers)
            {
                if (id == defaultId) floor = true;
                if (id != warningId) onlyWarnings = false;
            }
            globals.Add(new GlobalState { light = l, intensity = l.intensity, color = l.color, floor = floor, warnings = onlyWarnings });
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

/// <summary>
/// Screen-space "signal hijack" glitch for the phase 2 -> 3 transition, drawn over everything:
///   - Bars: horizontal streaks (with a red / cyan colour split) that last a few frames each.
///   - Static: scanlines over the whole screen that build up (SetStatic).
///   - Tear: a thick band of broken signal across the screen (on each eye flash).
///   - Tint: a short red wash over the screen.
/// No camera movement.
/// </summary>
public class GlitchOverlay : MonoBehaviour
{
    private Color color;
    private RectTransform area;
    private readonly List<Image> pool = new List<Image>();
    private RawImage scan, tint;
    private float fade = 1f, staticLevel, tintLevel;
    private static Texture2D scanTex;

    private static readonly Color Cyan = new Color(0.2f, 0.95f, 1f, 1f);

    public static GlitchOverlay Create(Color color)
    {
        var go = new GameObject("GlitchOverlay");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var g = go.AddComponent<GlitchOverlay>();
        g.color = color;
        g.area = (RectTransform)go.transform;
        g.tint = g.FullScreen("Tint", null);
        g.tint.color = new Color(color.r, color.g, color.b, 0f);
        g.scan = g.FullScreen("Static", ScanTexture());
        g.scan.color = new Color(0f, 0f, 0f, 0f);
        return g;
    }

    private static float Px => Screen.height / 1080f;

    /// <summary>One bar: a horizontal streak at a random height (sometimes with a cyan copy split off it).</summary>
    public void Bar()
    {
        float w = Screen.width, h = Screen.height;
        float barH = Random.Range(4f, 30f) * Px;
        float barW = Random.Range(0.2f, 1f) * w;
        Vector2 pos = new Vector2(Random.Range(0f, w), Random.Range(0f, h));
        float life = Random.Range(0.05f, 0.16f);
        float a = Random.Range(0.55f, 1f);
        Color c = Random.value < 0.2f ? new Color(1f, 0.9f, 0.92f, 1f) : color;
        Show(pos, new Vector2(barW, barH), c, a, life);
        if (Random.value < 0.5f)   // colour split
            Show(pos + new Vector2(Random.Range(-18f, 18f) * Px, barH * 0.6f), new Vector2(barW * Random.Range(0.6f, 1f), barH * 0.5f),
                 Cyan, a * 0.7f, life);
        if (Random.value < 0.25f)  // a cluster of broken blocks
            for (int i = 0; i < 4; i++)
                Show(pos + new Vector2(Random.Range(-0.3f, 0.3f) * w, Random.Range(-40f, 40f) * Px),
                     new Vector2(Random.Range(20f, 90f), Random.Range(10f, 40f)) * Px, i % 2 == 0 ? color : Cyan, a * 0.8f, life);
    }

    public void Burst(int count)
    {
        for (int i = 0; i < count; i++) Bar();
    }

    /// <summary>A thick band of broken signal across the whole screen.</summary>
    public void Tear()
    {
        float w = Screen.width, h = Screen.height;
        float y = Random.Range(0.15f, 0.85f) * h;
        float bandH = Random.Range(60f, 180f) * Px;
        float life = Random.Range(0.1f, 0.18f);
        Show(new Vector2(w * 0.5f, y), new Vector2(w, bandH), color, 0.45f, life);
        for (int i = 0; i < 6; i++)   // ragged edges
            Show(new Vector2(Random.Range(0f, w), y + Random.Range(-0.5f, 0.5f) * bandH), new Vector2(Random.Range(0.1f, 0.5f) * w, Random.Range(3f, 12f) * Px),
                 i % 3 == 0 ? Cyan : color, 0.9f, life);
    }

    /// <summary>A red wash over the screen that fades quickly (strength 0..1).</summary>
    public void Tint(float strength) => tintLevel = Mathf.Max(tintLevel, strength);

    /// <summary>How strong the scanline static is (0..1).</summary>
    public void SetStatic(float level) => staticLevel = Mathf.Clamp01(level);

    public void FadeAndDestroy(float time) => StartCoroutine(FadeOut(time));

    private void Update()
    {
        tintLevel = Mathf.MoveTowards(tintLevel, 0f, Time.deltaTime * 1.2f);
        Color t = tint.color; t.a = tintLevel * fade; tint.color = t;
        float flick = 0.75f + 0.25f * Random.value;
        scan.color = new Color(0f, 0f, 0f, staticLevel * flick * fade);
        float rows = Screen.height / (3f * Px);   // a dark line every 3 (reference) pixels, crawling
        scan.uvRect = new Rect(0f, Random.Range(0f, 1f), 1f, rows);
    }

    private void Show(Vector2 pos, Vector2 size, Color c, float alpha, float life)
    {
        Image img = Get();
        var rt = img.rectTransform;
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        c.a = alpha * color.a * fade;
        img.color = c;
        img.gameObject.SetActive(true);
        StartCoroutine(Hide(img, life));
    }

    private Image Get()
    {
        foreach (Image i in pool) if (!i.gameObject.activeSelf) return i;
        var go = new GameObject("Bar");
        go.transform.SetParent(area, false);
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = new Vector2(0.5f, 0.5f);
        pool.Add(img);
        return img;
    }

    private RawImage FullScreen(string n, Texture tex)
    {
        var go = new GameObject(n);
        go.transform.SetParent(area, false);
        var img = go.AddComponent<RawImage>();
        img.raycastTarget = false;
        if (tex != null) img.texture = tex;
        var rt = img.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.sizeDelta = Vector2.zero;
        return img;
    }

    // 1 x 3 texture: one dark row, two clear ones (repeated down the screen = scanlines).
    private static Texture2D ScanTexture()
    {
        if (scanTex != null) return scanTex;
        scanTex = new Texture2D(1, 3, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
        scanTex.SetPixels(new[] { Color.white, new Color(1f, 1f, 1f, 0f), new Color(1f, 1f, 1f, 0f) });
        scanTex.Apply();
        return scanTex;
    }

    private IEnumerator Hide(Image img, float after)
    {
        yield return new WaitForSeconds(after);
        if (img != null) img.gameObject.SetActive(false);
    }

    private IEnumerator FadeOut(float time)
    {
        for (float t = 0f; t < time; t += Time.deltaTime) { fade = 1f - t / time; yield return null; }
        Destroy(gameObject);
    }
}
