using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Flame cone (Fire hand): pull back, a cone warning tracks the player, then the hand holds still and breathes fire
/// into it, damaging every tick. Only chosen when the player is within the flames' range.
/// </summary>
public class HandFlameConeAttack : HandAttack
{
    [Header("Flame Cone")]
    [Tooltip("Warning time; the cone turns to follow the player.")]
    [SerializeField, Min(0f)] private float windupTime = 0.8f;
    [SerializeField, Min(0.1f)] private float flameDuration = 2f;
    [SerializeField, Min(0.5f)] private float coneRange = 6f;
    [Tooltip("Half the cone's width in degrees (28 = a 56 degree cone).")]
    [SerializeField, Range(5f, 90f)] private float coneHalfAngle = 28f;
    [SerializeField, Min(0)] private int damagePerTick = 1;
    [SerializeField, Min(0.05f)] private float tickInterval = 0.25f;
    [Tooltip("Degrees per second the warning turns to follow the player.")]
    [SerializeField] private float trackTurnSpeed = 120f;
    [SerializeField] private Color telegraphColor = new Color(1f, 0.45f, 0.1f, 0.45f);

    [Header("Back Off")]
    [Tooltip("Before firing, swing back to at least this far from the player (never so far the flames can't reach)...")]
    [SerializeField, Min(0f)] private float backOffDistance = 3.5f;
    [Tooltip("...and at least this much further than it was.")]
    [SerializeField, Min(0f)] private float pullBack = 1f;
    [SerializeField, Min(0.05f)] private float backOffTime = 0.6f;

    [Header("Visuals / Audio")]
    [SerializeField] private Sprite[] flameFrames;
    [SerializeField] private float fps = 16f;
    [Tooltip("Where the flame artwork starts / how long / how tall it is, as fractions of its frame.")]
    [SerializeField, Range(0f, 1f)] private float flameArtStart = 0.08f;
    [SerializeField, Range(0.05f, 1f)] private float flameArtLength = 0.8f;
    [SerializeField, Range(0.05f, 1f)] private float flameArtHeight = 0.65f;
    [Tooltip("The attack's one sound: plays when the flames start (not during the cone warning) and is cut when they stop (Flame Duration).")]
    [SerializeField] private AudioClip attackSound;

    private SpriteFx flames;

    protected override void Reset()
    {
        base.Reset();
        cooldown = 5f;
    }

    public override bool CanUseNow() =>
        base.CanUseNow() && Vector2.Distance(Hand.PalmCenter, PlayerPos) <= coneRange * 0.9f;

    protected override IEnumerator Perform()
    {
        Hand.SetPose(HandBoss.HandPose.Aim);
        float now = Vector2.Distance(Hand.PalmCenter, PlayerPos);
        float maxBack = coneRange * 0.8f;
        yield return BackOff(Mathf.Min(backOffDistance, maxBack), Mathf.Clamp(maxBack - now, 0f, pullBack), backOffTime);

        // 1. The cone warning turns to track the player.
        Vector2 dir = (PlayerPos - Hand.Fingertip).normalized;
        Hand.SetCharging(true);
        ShapeTelegraph cone = SpawnShapeTelegraph(HazardArea.Arc(Hand.Fingertip, dir, coneRange, coneHalfAngle), telegraphColor);
        float t = 0f;
        while (t < windupTime)
        {
            t += Time.deltaTime;
            dir = RotateToward(dir, PlayerPos - Hand.Fingertip, trackTurnSpeed * Time.deltaTime);
            Hand.AimAt(dir);
            cone.Place(Hand.Fingertip, dir);
            cone.SetProgress(t / windupTime);
            yield return null;
        }
        CloseShapeTelegraphs();

        // 2. Flames: the hand holds still; damage ticks in the cone.
        PlayAttackSound(attackSound);
        flames = PlayFx(flameFrames, Hand.Fingertip, Angle(dir), Vector2.one, fps, loop: true);
        float height = 2f * coneRange * Mathf.Sin(coneHalfAngle * Mathf.Deg2Rad);

        float tick = 0f;
        t = 0f;
        while (t < flameDuration)
        {
            t += Time.deltaTime;
            Vector2 origin = Hand.Fingertip;
            FitAlong(flames, origin, dir, coneRange, height, flameArtStart, flameArtLength, flameArtHeight);

            tick -= Time.deltaTime;
            if (tick <= 0f)
            {
                tick += tickInterval;
                DealDamage(HazardArea.Arc(origin, dir, coneRange, coneHalfAngle), damagePerTick, new HashSet<IDamageable>());
            }
            yield return null;
        }
        StopFlames(0.2f);
        CutAttackSound();   // the flames are out
    }

    private void StopFlames(float fade)
    {
        if (flames != null) flames.Stop(fade);
        flames = null;
    }

    protected override void CleanUp() => StopFlames(0f);
}
