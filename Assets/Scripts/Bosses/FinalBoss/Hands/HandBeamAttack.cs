using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Charged beam (Plasma hand): pull back, a warning line tracks the player (the hand keeps backing away from them
/// while it aims) and locks, then a laser fires along it,
/// damaging every tick. The laser is the BeamRepeat frames stretched from the muzzle to Beam Length.
/// The charge orb, laser and muzzle flare are placed in LateUpdate AFTER the IK has solved the arm (execution
/// order 100), so they sit exactly on the muzzle instead of a frame behind it.
/// </summary>
[DefaultExecutionOrder(100)]
public class HandBeamAttack : HandAttack
{
    [Header("Beam")]
    [Tooltip("The warning line follows the player for this long...")]
    [SerializeField, Min(0f)] private float chargeTime = 1.1f;
    [Tooltip("...then stays put this long before the beam fires.")]
    [SerializeField, Min(0f)] private float lockTime = 0.35f;
    [SerializeField, Min(0.1f)] private float beamDuration = 1.2f;
    [SerializeField, Min(1f)] private float beamLength = 20f;
    [SerializeField, Min(0.1f)] private float beamWidth = 0.9f;
    [SerializeField, Min(0)] private int damagePerTick = 1;
    [SerializeField, Min(0.05f)] private float tickInterval = 0.2f;
    [Tooltip("Degrees per second the warning line turns to follow the player.")]
    [SerializeField] private float trackTurnSpeed = 150f;
    [SerializeField] private Color telegraphColor = new Color(0.6f, 0.3f, 1f, 0.5f);

    [Header("Back Off")]
    [Tooltip("Before firing, swing back to at least this far from the player...")]
    [SerializeField, Min(0f)] private float backOffDistance = 4.5f;
    [Tooltip("...and at least this much further than it was.")]
    [SerializeField, Min(0f)] private float pullBack = 1.5f;
    [SerializeField, Min(0.05f)] private float backOffTime = 0.6f;
    [Tooltip("While aiming, how quickly the hand keeps moving away if the player comes closer. 0 = holds still.")]
    [SerializeField, Min(0f)] private float aimRetreatSharpness = 2f;

    [Header("Visuals / Audio")]
    [SerializeField] private Sprite[] chargeFrames;
    [SerializeField, Min(0.05f)] private float chargeVisualSize = 2f;
    [SerializeField] private Sprite[] beamRepeatFrames;
    [Tooltip("Thickness of the laser artwork (1 = as imported).")]
    [SerializeField, Min(0.05f)] private float beamArtScale = 0.7f;
    [Tooltip("The laser starts this far back inside the barrel, so there's never a gap at the muzzle.")]
    [SerializeField, Min(0f)] private float beamStartInset = 0.1f;
    [Tooltip("While firing, a small charge orb glows on the muzzle (covers the laser's start). Size compared to the charge orb.")]
    [SerializeField, Range(0f, 1.5f)] private float muzzleFlareScale = 0.55f;
    [Tooltip("Kick the arm gets when the laser fires (degrees per second of sway).")]
    [SerializeField, Min(0f)] private float fireRecoil = 15f;
    [SerializeField] private float fps = 16f;
    [Tooltip("The attack's one sound: plays when the beam fires (not during the charge / warning line) and is cut when the beam stops (Beam Duration).")]
    [SerializeField] private AudioClip attackSound;

    private SpriteFx laser, charge, muzzleFlare;
    private Vector2 laserDir;

    protected override void Reset()
    {
        base.Reset();
        cooldown = 6f;
    }

    protected override IEnumerator Perform()
    {
        Hand.SetPose(HandBoss.HandPose.Aim);
        yield return BackOff(backOffDistance, pullBack, backOffTime);

        // 1. Charge: the warning line tracks the player, then locks.
        Vector2 dir = (PlayerPos - Hand.Fingertip).normalized;
        Hand.AimAt(dir);
        Hand.SetCharging(true);
        ShapeTelegraph line = SpawnShapeTelegraph(HazardArea.Box(Hand.Fingertip, dir, beamLength, beamWidth), telegraphColor);
        // The orb is drawn over the warning line, so the line seems to come out of it rather than sit on top of it.
        charge = PlayFx(chargeFrames, Hand.Fingertip, 0f, Vector2.one * chargeVisualSize, fps, loop: true, overTelegraphs: true);

        float total = chargeTime + lockTime, t = 0f;
        while (t < total)
        {
            t += Time.deltaTime;
            if (t < chargeTime)
            {
                // Keep backing away from the player while aiming.
                GlideWrist(Hand.SpotAwayFrom(PlayerPos, backOffDistance, Hand.Wrist), aimRetreatSharpness);
                dir = RotateToward(dir, PlayerPos - Hand.Fingertip, trackTurnSpeed * Time.deltaTime);
                Hand.AimAt(dir);
            }
            line.Place(Hand.Fingertip, dir);
            line.SetProgress(t / total);
            yield return null;
        }
        if (charge != null) charge.Stop();
        charge = null;
        CloseShapeTelegraphs();

        // 2. Fire: the hand (and the arm on its rail) holds still; damage ticks along the beam.
        Hand.HoldRail();
        Hand.Jolt(-Mathf.Sign(dir.x) * fireRecoil);
        PlayAttackSound(attackSound);
        laserDir = dir;
        laser = PlayFx(beamRepeatFrames, Hand.Fingertip, Angle(dir), Vector2.one, fps, loop: true);
        if (muzzleFlareScale > 0f)
            muzzleFlare = PlayFx(chargeFrames, Hand.Fingertip, 0f, Vector2.one * chargeVisualSize * muzzleFlareScale,
                                 fps, loop: true, orderOffset: 7);
        PlaceEffects();
        float tick = 0f;
        t = 0f;
        while (t < beamDuration)
        {
            t += Time.deltaTime;
            tick -= Time.deltaTime;
            if (tick <= 0f)
            {
                tick += tickInterval;
                DealDamage(HazardArea.Box(Hand.Fingertip, dir, beamLength, beamWidth), damagePerTick, new HashSet<IDamageable>());
            }
            yield return null;
        }
        StopLaser(0.15f);
        CutAttackSound();   // the beam is over
    }

    // After the IK has posed the arm this frame: pin the orb / laser / flare to the muzzle.
    private void LateUpdate() => PlaceEffects();

    private void PlaceEffects()
    {
        if (Hand == null) return;
        Vector2 muzzle = Hand.Fingertip;
        if (charge != null) charge.transform.position = muzzle;
        if (muzzleFlare != null) muzzleFlare.transform.position = muzzle;
        if (laser != null) PlaceLaser(muzzle - laserDir * beamStartInset, laserDir);
    }

    // Left edge on the muzzle, stretched lengthwise to Beam Length. Uses the frame being shown (the frames' pivots
    // differ slightly), so every frame starts exactly at the muzzle.
    private void PlaceLaser(Vector2 origin, Vector2 dir)
    {
        float angle = Angle(dir);
        Sprite current = laser.Renderer.sprite != null ? laser.Renderer.sprite : beamRepeatFrames[0];
        Bounds b = current.bounds;
        float sx = (beamLength + beamStartInset) / b.size.x;
        float sy = beamArtScale;
        laser.transform.localScale = new Vector3(sx, sy, 1f);
        laser.transform.SetPositionAndRotation(origin - Rotate(new Vector2(b.min.x * sx, b.center.y * sy), angle),
                                               Quaternion.Euler(0f, 0f, angle));
    }

    private void StopLaser(float fade)
    {
        if (laser != null) laser.Stop(fade);
        if (muzzleFlare != null) muzzleFlare.Stop(fade);
        laser = null;
        muzzleFlare = null;
    }

    protected override void CleanUp()
    {
        if (charge != null) charge.Stop(0f);
        charge = null;
        StopLaser(0f);
    }
}
