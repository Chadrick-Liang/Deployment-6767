using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Missiles (Director): the missile bay opens, missiles leave the launch points one after another and fly to
/// marked spots around the player, exploding when they land. The bay smokes for a moment, then closes.
/// Animator bools: "BayOpen" (true = open, false = close), "Missiles" (true while firing, false = start smoking).
/// Phase 3 (dark room): the eye flashes red before the bay opens; missiles glow and carry their own light; every
/// Nth missile aims at a wall light, and any missile landing near one breaks it (FinalBossIntro darkens the room).
/// </summary>
public class DirectorMissileAttack : BossAttack
{
    [Header("Missiles")]
    [SerializeField] private DirectorMissile missilePrefab;
    [Tooltip("Missiles take turns leaving these points, heading out along each point's green (Y) arrow before turning.")]
    [SerializeField] private Transform[] launchPoints;
    [SerializeField, Min(1)] private int missileCount = 6;
    [SerializeField, Min(0f)] private float timeBetweenMissiles = 0.2f;
    [Tooltip("Seconds from launch to landing (also how long the warning circle shows).")]
    [SerializeField, Min(0.1f)] private float flightTime = 1.2f;
    [Tooltip("How far the missile flies out along the launch arrow before curving onto its target.")]
    [SerializeField, Min(0f)] private float launchDistance = 4f;
    [Tooltip("Missiles land within this distance of the player (the first one lands right on them).")]
    [SerializeField, Min(0f)] private float targetSpread = 3f;

    [Header("Explosion")]
    [SerializeField] private Explosion explosionPrefab;
    [Tooltip("Scale of the explosion (and its damage radius).")]
    [SerializeField, Min(0.1f)] private float explosionSize = 2f;
    [SerializeField, Min(0)] private int damage = 1;
    [SerializeField] private Color markerColor = new Color(1f, 0.3f, 0.1f, 0.45f);

    [Header("Eye flash (before firing)")]
    [SerializeField, Min(0)] private int eyeFlashes = 2;
    [SerializeField, Min(0f)] private float eyeFlashTime = 0.5f;

    [Header("Glow / light (shows in the dark)")]
    [SerializeField] private Color missileGlowColor = new Color(1f, 0.6f, 0.25f, 0.85f);
    [SerializeField, Min(0f)] private float missileGlowSize = 1.1f;
    [SerializeField] private Color missileLightColor = new Color(1f, 0.62f, 0.3f, 1f);
    [SerializeField, Min(0f)] private float missileLightIntensity = 1.4f;
    [SerializeField, Min(0f)] private float missileLightRadius = 3f;
    [SerializeField, Min(0f)] private float explosionLightIntensity = 2.5f;
    [SerializeField, Min(0f)] private float explosionLightRadius = 5f;

    [Header("Breaking wall lights")]
    [Tooltip("Every wall light is broken by the end of this many missile attacks (their missiles share out the " +
             "lights left; 0 = only lights a missile happens to land near).")]
    [SerializeField, Min(0)] private int darkAfterVolleys = 2;
    [Tooltip("How far into the room from the light that missile lands.")]
    [SerializeField, Min(0f)] private float lightAimInset = 0.8f;
    [Tooltip("The room (breaks the lights, darkens). Found automatically if empty.")]
    [SerializeField] private FinalBossIntro room;

    [Header("Timing")]
    [Tooltip("Length of the bay opening animation; the first missile leaves after it.")]
    [SerializeField, Min(0f)] private float bayOpenTime = 0.6f;
    [Tooltip("How long the smoking animation plays after the last missile, before the bay closes.")]
    [SerializeField, Min(0f)] private float smokeTime = 1f;
    [Tooltip("Length of the bay closing animation.")]
    [SerializeField, Min(0f)] private float bayCloseTime = 0.5f;
    [SerializeField, Min(0f)] private float recoveryTime = 0.5f;

    [Header("Animation / Audio")]
    [Tooltip("True from the start of the attack until the last missile is out; false plays the closing animation.")]
    [SerializeField] private string bayOpenBool = "BayOpen";
    [Tooltip("True while the missiles are firing.")]
    [SerializeField] private string animatorBool = "Missiles";
    [SerializeField] private AudioClip bayOpenSound;
    [SerializeField] private AudioClip bayCloseSound;
    [SerializeField] private AudioClip launchSound;
    [SerializeField] private AudioClip missileLoopSound;

    private int nextPoint;
    private int volleysFired;
    private readonly HashSet<Light2D> targetedLights = new HashSet<Light2D>();

    private FinalBossIntro Room => room != null ? room : (room = FindAnyObjectByType<FinalBossIntro>());

    protected override void Reset()
    {
        base.Reset();
        cooldown = 4f;
    }

    public override IEnumerator Execute()
    {
        // 0. Warning: the eye flashes red.
        if (eyeFlashes > 0 && Boss is DirectorBoss director) yield return director.FlashEye(eyeFlashes, eyeFlashTime);

        // 1. Open the bay.
        Boss.SetAnimBool(bayOpenBool, true);
        Boss.PlaySfx(bayOpenSound);
        yield return new WaitForSeconds(bayOpenTime);

        // 2. Fire.
        Boss.SetAnimBool(animatorBool, true);
        bool[] atLight = PlanLightShots();
        volleysFired++;
        for (int i = 0; i < missileCount; i++)
        {
            Vector2 target = PlayerPos + (i == 0 ? Vector2.zero : Random.insideUnitCircle * targetSpread);
            Light2D aimedLight = null;
            if (atLight[i] && Room != null &&
                Room.TryGetLightTarget(PlayerPos, targetedLights, lightAimInset, out Light2D l, out Vector2 aim))
            {
                target = aim;
                aimedLight = l;
                targetedLights.Add(l);
            }
            Launch(target, aimedLight);
            if (i < missileCount - 1) yield return new WaitForSeconds(timeBetweenMissiles);
        }
        Boss.SetAnimBool(animatorBool, false);

        // 3. Smoke with the bay still open.
        yield return new WaitForSeconds(smokeTime);

        // 4. Close the bay.
        Boss.SetAnimBool(bayOpenBool, false);
        Boss.PlaySfx(bayCloseSound);
        yield return new WaitForSeconds(bayCloseTime + recoveryTime);
    }

    // Which missiles of this volley go for a wall light: the lights left, shared over the volleys left before the
    // room must be dark, spread evenly through the volley (the first missile always goes for the player).
    private bool[] PlanLightShots()
    {
        var plan = new bool[missileCount];
        if (darkAfterVolleys <= 0 || Room == null || missileCount < 2) return plan;
        int left = Room.WallLightsLeft - targetedLights.Count;
        if (left <= 0) return plan;
        int volleysLeft = Mathf.Max(1, darkAfterVolleys - volleysFired);
        int shots = Mathf.Min(missileCount - 1, Mathf.CeilToInt(left / (float)volleysLeft));
        for (int j = 0; j < shots; j++)
            plan[1 + Mathf.FloorToInt((j + 0.5f) * (missileCount - 1) / shots)] = true;
        return plan;
    }

    private void Launch(Vector2 target, Light2D aimedLight)
    {
        Vector2 pos = Boss.Center;
        Vector2 dir = Vector2.up;
        if (launchPoints.Length > 0)
        {
            Transform p = launchPoints[nextPoint++ % launchPoints.Length];
            pos = p.position;
            dir = p.up;
        }

        DirectorMissile m = Instantiate(missilePrefab, pos, Quaternion.identity);
        m.MakeBright(missileGlowColor, missileGlowSize, missileLightColor, missileLightIntensity, missileLightRadius,
                     explosionLightIntensity, explosionLightRadius);
        FinalBossIntro r = Room;
        m.Exploded += (at, radius) =>
        {
            if (aimedLight != null) targetedLights.Remove(aimedLight);
            if (r != null)
            {
                if (aimedLight != null) r.BreakLight(aimedLight);   // a missile aimed at a light always gets it
                r.BlastAt(at, radius);
            }
        };
        m.Launch(dir, launchDistance, target, flightTime, explosionPrefab, damage, explosionSize,
                 markerColor, missileLoopSound, Boss.AudioOutput);
        Boss.PlaySfx(launchSound);
    }

    public override void Cancel()
    {
        base.Cancel();
        Boss.SetAnimBool(animatorBool, false);
        Boss.SetAnimBool(bayOpenBool, false);
    }
}
