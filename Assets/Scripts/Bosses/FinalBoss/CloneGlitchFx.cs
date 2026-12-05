using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Digital "glitch" look for the player clones (final boss, phase 1), built the same way as the player's
/// special-attack flame outline (SpriteOutlineGlow): solid-colour copies of the body sprite drawn behind it.
///
///   Moving  : the copies split into a cyan / pink colour fringe that jitters, and the body "tears" sideways
///             for a frame or two, leaving a fading ghost. Stronger the faster the clone moves.
///   Spawn   : PlaySpawnIn() - the clone flickers in from a thin horizontal line with a heavy glitch that settles.
///   Hit     : Spike() - a short burst of glitch.
///   Death   : PlayDeath() - violent: wild colour split, constant tearing, ghosts and pixel debris flying off,
///             then the image collapses to a line and blinks out (like a CRT switching off).
///
/// Put it on the clone root (next to PlayerCloneMob). PlayerCloneMob calls Spike / PlayDeath, SpawnPod calls PlaySpawnIn.
/// </summary>
[DisallowMultipleComponent]
public class CloneGlitchFx : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The Body sprite. Found automatically (the SpriteRenderer next to the Animator) if empty.")]
    [SerializeField] private SpriteRenderer body;
    [Tooltip("Solid-colour unlit material, the same one the player's outline uses (Assets/Materials/SpriteGlowOutline.mat).")]
    [SerializeField] private Material glowMaterial;

    [Header("Colours (the player's special-attack palette)")]
    [SerializeField] private Color splitLeft = new Color(1f, 0.12f, 0.16f, 1f);   // red
    [SerializeField] private Color splitRight = new Color(0.65f, 0.02f, 0.08f, 1f); // dark crimson
    [SerializeField] private Color[] debrisPalette =
    {
        new Color(1f, 0.12f, 0.16f, 1f),
        new Color(0.65f, 0.02f, 0.08f, 1f),
        new Color(1f, 0.35f, 0.2f, 1f),
    };
    [Tooltip("Fringe colours once the clone is the last one left (brighter, hotter).")]
    [SerializeField] private Color enragedLeft = new Color(1f, 0.4f, 0.15f, 1f);
    [SerializeField] private Color enragedRight = new Color(1f, 0.05f, 0.1f, 1f);
    [Tooltip("Colour of the death flash and the final collapsing line.")]
    [SerializeField] private Color deathFlashColor = new Color(1f, 0.25f, 0.25f, 1f);

    [Header("Glow (so the clone is as readable as the player)")]
    [Tooltip("Soft unlit glow on the floor under the clone, like the player's Floor Glow. Alpha 0 = none.")]
    [SerializeField] private Color floorGlowColor = new Color(1f, 0.2f, 0.22f, 0.35f);
    [SerializeField] private Vector2 floorGlowSize = new Vector2(1.1f, 0.55f);
    [SerializeField] private Vector2 floorGlowOffset = new Vector2(0f, -0.5f);
    [Tooltip("Optional light on the clone (like the player's light). Found in children if empty. Fades out on death.")]
    [SerializeField] private Light2D cloneLight;

    [Header("While moving")]
    [Tooltip("Movement speed (units/s) that gives the full moving glitch.")]
    [SerializeField, Min(0.1f)] private float fullGlitchSpeed = 2.5f;
    [Tooltip("Glitch kept even when standing still (0 = clean when idle).")]
    [SerializeField, Range(0f, 1f)] private float idleGlitch = 0.06f;
    [Tooltip("How far the colour copies split apart at full glitch (sprite pixels).")]
    [SerializeField] private float splitPixels = 2f;
    [SerializeField, Range(0f, 1f)] private float splitAlpha = 0.75f;
    [Tooltip("Tears per second at full glitch.")]
    [SerializeField] private float tearsPerSecond = 6f;
    [Tooltip("How far the body jumps sideways in a tear (sprite pixels).")]
    [SerializeField] private float tearPixels = 3f;
    [SerializeField, Min(0.02f)] private float ghostLife = 0.18f;

    [Header("Spawn in")]
    [SerializeField, Min(0.05f)] private float spawnDuration = 0.7f;

    [Header("Hit")]
    [SerializeField, Range(0f, 2f)] private float hitSpike = 0.7f;

    [Header("Death")]
    [SerializeField, Min(0.1f)] private float deathDuration = 0.75f;
    [SerializeField, Range(0f, 1f)] private float deathShake = 0.3f;
    [SerializeField, Min(0)] private int debrisPerColour = 14;
    [Tooltip("Optional glitch-out sound.")]
    [SerializeField] private AudioClip deathGlitchSound;
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

    /// <summary>How long PlayDeath takes before the clone is fully gone.</summary>
    public float DeathDuration => deathDuration;

    private SpriteRenderer[] copies;      // 0 = left fringe, 1 = right fringe, 2 = extra (death)
    private Vector3 bodyBasePos;
    private Vector3 bodyBaseScale;
    private Vector3 lastPos;
    private float smoothedSpeed;
    private float spike;                  // extra glitch that decays (hits, spawn)
    private float nextTear;
    private int tearFrames;
    private float tearOffset;
    private bool dying;
    private float px = 1f / 32f;
    private SpriteRenderer floorGlow;
    private float lightBase;

    // ---------------------------------------------------------------- setup

    private void Awake()
    {
        if (body == null)
        {
            Animator a = GetComponentInChildren<Animator>(true);
            if (a != null) body = a.GetComponent<SpriteRenderer>();
        }
        if (body == null) { enabled = false; return; }

        bodyBasePos = body.transform.localPosition;
        bodyBaseScale = body.transform.localScale;
        lastPos = transform.position;

        if (cloneLight == null) cloneLight = GetComponentInChildren<Light2D>(true);
        if (cloneLight != null) lightBase = cloneLight.intensity;

        Material mat = glowMaterial != null ? glowMaterial : Telegraph.UnlitMaterial;
        copies = new SpriteRenderer[3];
        for (int i = 0; i < copies.Length; i++)
        {
            var go = new GameObject("Glitch" + i);
            go.transform.SetParent(body.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sharedMaterial = mat;
            sr.enabled = false;
            copies[i] = sr;
        }
    }

    // Created after MobBase.Awake, so damage flashes and tints don't touch it.
    private void Start()
    {
        if (body == null || floorGlowColor.a <= 0f) return;
        var go = new GameObject("CloneFloorGlow");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = floorGlowOffset;
        Vector3 ls = transform.lossyScale;
        go.transform.localScale = new Vector3(floorGlowSize.x / Mathf.Max(0.0001f, Mathf.Abs(ls.x)), floorGlowSize.y / Mathf.Max(0.0001f, Mathf.Abs(ls.y)), 1f);
        floorGlow = go.AddComponent<SpriteRenderer>();
        floorGlow.sprite = ProceduralSprites.SoftCircle;
        floorGlow.sharedMaterial = Telegraph.UnlitMaterial;
        floorGlow.color = floorGlowColor;
        floorGlow.sortingLayerName = "Default";   // on the floor, under everything standing on it
        floorGlow.sortingOrder = 1;
    }

    // ---------------------------------------------------------------- public

    /// <summary>A short burst of glitch (e.g. when hit).</summary>
    public void Spike(float amount = -1f) => spike = Mathf.Max(spike, amount < 0f ? hitSpike : amount);

    /// <summary>The clone flickers in from a thin line with a heavy glitch that settles.</summary>
    public void PlaySpawnIn()
    {
        if (!enabled || body == null) return;
        StartCoroutine(SpawnIn());
    }

    /// <summary>Last clone standing: angrier colours and a constant glitch.</summary>
    public void SetEnraged(Color tint)
    {
        splitLeft = enragedLeft;
        splitRight = enragedRight;
        idleGlitch = Mathf.Max(idleGlitch, 0.3f);
        tearsPerSecond *= 1.5f;
        Spike(1.6f);
    }

    /// <summary>Violent glitch-out. The clone is invisible once DeathDuration has passed.</summary>
    public void PlayDeath()
    {
        if (!enabled || body == null || dying) return;
        dying = true;
        StopAllCoroutines();
        StartCoroutine(Death());
    }

    // ---------------------------------------------------------------- per frame

    private void LateUpdate()
    {
        if (body == null || dying) return;

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        float speed = ((Vector2)(transform.position - lastPos)).magnitude / dt;
        lastPos = transform.position;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, 1f - Mathf.Exp(-12f * dt));
        spike = Mathf.MoveTowards(spike, 0f, dt * 2.5f);

        float moving = Mathf.Clamp01(smoothedSpeed / fullGlitchSpeed);
        float g = Mathf.Max(idleGlitch, moving) + spike;
        ApplyGlitch(g, dt);
    }

    private void ApplyGlitch(float g, float dt)
    {
        px = body.sprite != null ? 1f / body.sprite.pixelsPerUnit : px;

        // Tearing: the body jumps sideways for a frame or two, leaving a ghost behind.
        if (tearFrames > 0)
        {
            tearFrames--;
            if (tearFrames == 0) tearOffset = 0f;
        }
        else if (g > 0.15f && Time.time >= nextTear)
        {
            float rate = Mathf.Max(0.5f, tearsPerSecond * g);
            nextTear = Time.time + Random.Range(0.4f, 1.6f) / rate;
            tearFrames = Random.Range(1, 4);
            tearOffset = (Random.value < 0.5f ? -1f : 1f) * tearPixels * px * Random.Range(0.6f, 1.4f) * Mathf.Max(1f, g);
            SpawnGhost(Random.value < 0.5f ? splitLeft : splitRight, -tearOffset, 0.55f);
        }
        body.transform.localPosition = bodyBasePos + new Vector3(tearOffset, 0f, 0f);

        // Colour fringe.
        bool show = g > 0.02f && body.enabled && body.sprite != null;
        float d = splitPixels * px * g;
        for (int i = 0; i < 2; i++)
        {
            SpriteRenderer c = copies[i];
            c.enabled = show;
            if (!show) continue;
            CopySprite(c, -1);
            float side = i == 0 ? -1f : 1f;
            float jitterX = (Random.value - 0.5f) * px * 2f * g;
            float jitterY = Random.value < 0.15f * g ? (Random.value - 0.5f) * px * 3f : 0f;
            c.transform.localPosition = new Vector3(side * d + jitterX - tearOffset * 0.5f, jitterY, 0f);
            Color col = i == 0 ? splitLeft : splitRight;
            col.a = splitAlpha * Mathf.Clamp01(g * 1.5f) * Random.Range(0.7f, 1f);
            c.color = col;
        }
        copies[2].enabled = false;
    }

    private void CopySprite(SpriteRenderer c, int orderOffset)
    {
        c.sprite = body.sprite;
        c.flipX = body.flipX;
        c.flipY = body.flipY;
        c.sortingLayerID = body.sortingLayerID;
        c.sortingOrder = body.sortingOrder + orderOffset;
    }

    // ---------------------------------------------------------------- spawn in

    private IEnumerator SpawnIn()
    {
        float t = 0f;
        float squashTime = Mathf.Min(0.18f, spawnDuration * 0.35f);
        while (t < spawnDuration)
        {
            t += Time.deltaTime;
            float k = t / spawnDuration;
            spike = Mathf.Max(spike, Mathf.Lerp(2f, 0f, k));

            // Thin line that snaps open, with a few dropped frames.
            float s = Mathf.Clamp01(t / squashTime);
            body.transform.localScale = Vector3.Scale(bodyBaseScale,
                new Vector3(Mathf.Lerp(1.7f, 1f, s), Mathf.Lerp(0.06f, 1f, s * s), 1f));
            body.enabled = !(k < 0.6f && Random.value < 0.25f);
            yield return null;
        }
        body.transform.localScale = bodyBaseScale;
        body.enabled = true;
    }

    // ---------------------------------------------------------------- death

    private IEnumerator Death()
    {
        Vector3 center = body.bounds.center;
        CameraShaker.Shake(deathShake);
        if (deathGlitchSound != null) SfxPlayer.PlayFor(deathGlitchSound, center, audioOutput, deathDuration, 0.08f);

        // Debris lives on its own object so it outlives the clone.
        var debrisRoot = new GameObject("Clone Glitch Debris").transform;
        debrisRoot.position = center;
        Destroy(debrisRoot.gameObject, deathDuration + 1.5f);
        var bursts = new ParticleSystem[debrisPalette.Length];
        for (int i = 0; i < bursts.Length; i++)
        {
            bursts[i] = ParticleFactory.Debris(debrisRoot, debrisPalette[i], SortingLayer.IDToName(body.sortingLayerID), body.sortingOrder + 3);
            var main = bursts[i].main;
            main.gravityModifier = 0.2f;                                 // pixels drift, not fall
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f);
            main.startSize = new ParticleSystem.MinMaxCurve(px * 1f, px * 3f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            ParticleFactory.EmitAt(bursts[i], center, debrisPerColour);
        }

        // Bright pop at the start.
        var flash = new GameObject("Glitch Flash").AddComponent<SpriteRenderer>();
        Color flashTint = deathFlashColor;
        flash.transform.position = center;
        flash.sprite = ProceduralSprites.SoftCircle;
        flash.sharedMaterial = Telegraph.UnlitMaterial;
        flash.sortingLayerID = body.sortingLayerID;
        flash.sortingOrder = body.sortingOrder + 4;
        Destroy(flash.gameObject, 0.25f);

        float collapse = Mathf.Min(0.18f, deathDuration * 0.3f);
        float wild = deathDuration - collapse;
        float t = 0f;
        float nextGhost = 0f;
        bool burstAgain = true;

        // 1. Wild: the image shreds itself.
        while (t < wild)
        {
            t += Time.deltaTime;
            float k = t / wild;
            if (flash != null)
            {
                flash.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 2.4f, Mathf.Clamp01(t / 0.2f));
                flash.color = new Color(flashTint.r, flashTint.g, flashTint.b, Mathf.Lerp(0.9f, 0f, Mathf.Clamp01(t / 0.22f)));
            }

            float g = Mathf.Lerp(2.5f, 4f, k);
            px = body.sprite != null ? 1f / body.sprite.pixelsPerUnit : px;

            // Big, constant tearing and random scale stretches.
            float tear = (Random.value - 0.5f) * 2f * tearPixels * px * g * 1.4f;
            body.transform.localPosition = bodyBasePos + new Vector3(tear, (Random.value - 0.5f) * px * 4f, 0f);
            body.transform.localScale = Vector3.Scale(bodyBaseScale,
                new Vector3(Random.Range(0.85f, 1.35f), Random.Range(0.8f, 1.1f), 1f));
            body.enabled = Random.value > 0.3f + 0.3f * k;
            if (floorGlow != null) floorGlow.color = new Color(floorGlowColor.r, floorGlowColor.g, floorGlowColor.b, floorGlowColor.a * (1f - k));
            if (cloneLight != null) cloneLight.intensity = lightBase * (1f - k) * (Random.value < 0.3f ? 0.3f : 1f);

            // Three wildly split colour copies, some drawn in front.
            for (int i = 0; i < copies.Length; i++)
            {
                SpriteRenderer c = copies[i];
                c.enabled = body.sprite != null && Random.value > 0.15f;
                if (!c.enabled) continue;
                CopySprite(c, Random.value < 0.4f ? 1 : -1);
                c.transform.localPosition = new Vector3((Random.value - 0.5f) * 2f * splitPixels * px * g * 2.5f,
                                                        (Random.value - 0.5f) * px * 6f, 0f);
                Color col = i == 0 ? splitLeft : i == 1 ? splitRight : debrisPalette[Random.Range(0, debrisPalette.Length)];
                col.a = Random.Range(0.5f, 1f);
                c.color = col;
            }

            if (t >= nextGhost)
            {
                nextGhost = t + 0.035f;
                Color gc = Random.value < 0.5f ? splitLeft : splitRight;
                SpawnGhost(gc, (Random.value - 0.5f) * 2f * px * 10f, 0.7f, true);
            }
            if (burstAgain && k > 0.5f)
            {
                burstAgain = false;
                CameraShaker.Shake(deathShake * 0.6f);
                foreach (ParticleSystem b in bursts) ParticleFactory.EmitAt(b, body.bounds.center, debrisPerColour / 2);
            }
            yield return null;
        }

        // 2. Collapse to a bright line, then blink out.
        foreach (SpriteRenderer c in copies) c.enabled = false;
        if (floorGlow != null) floorGlow.enabled = false;
        if (cloneLight != null) cloneLight.enabled = false;
        body.enabled = true;
        body.transform.localPosition = bodyBasePos;
        Color bodyColor = body.color;
        t = 0f;
        while (t < collapse)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / collapse);
            float y = Mathf.Lerp(1f, 0.04f, Mathf.Clamp01(k * 2f));
            float x = k < 0.5f ? Mathf.Lerp(1f, 1.8f, k * 2f) : Mathf.Lerp(1.8f, 0f, (k - 0.5f) * 2f);
            body.transform.localScale = Vector3.Scale(bodyBaseScale, new Vector3(x, y, 1f));
            body.color = Color.Lerp(bodyColor, deathFlashColor, k);
            yield return null;
        }
        body.enabled = false;
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>A solid-colour copy of the current frame that stays in place and fades out.</summary>
    private void SpawnGhost(Color color, float xOffset, float alpha, bool scatter = false)
    {
        if (body.sprite == null) return;
        var go = new GameObject("Glitch Ghost");
        go.transform.SetPositionAndRotation(body.transform.position + new Vector3(xOffset, 0f, 0f), body.transform.rotation);
        go.transform.localScale = body.transform.lossyScale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sharedMaterial = copies[0].sharedMaterial;
        sr.sprite = body.sprite;
        sr.flipX = body.flipX;
        sr.sortingLayerID = body.sortingLayerID;
        sr.sortingOrder = body.sortingOrder - 2;
        color.a = alpha;
        sr.color = color;
        var ghost = go.AddComponent<GlitchGhost>();
        ghost.Init(ghostLife, scatter ? new Vector2((Random.value - 0.5f) * 3f, (Random.value - 0.5f) * 1.5f) : Vector2.zero);
    }

    /// <summary>Fades and removes itself (outlives the clone).</summary>
    private class GlitchGhost : MonoBehaviour
    {
        private SpriteRenderer sr;
        private float life, age, startAlpha;
        private Vector2 velocity;

        public void Init(float lifetime, Vector2 vel)
        {
            sr = GetComponent<SpriteRenderer>();
            life = lifetime;
            startAlpha = sr.color.a;
            velocity = vel;
        }

        private void Update()
        {
            age += Time.deltaTime;
            if (age >= life) { Destroy(gameObject); return; }
            transform.position += (Vector3)(velocity * Time.deltaTime);
            Color c = sr.color;
            c.a = startAlpha * (1f - age / life) * (Random.value < 0.2f ? 0.3f : 1f);
            sr.color = c;
        }
    }
}
