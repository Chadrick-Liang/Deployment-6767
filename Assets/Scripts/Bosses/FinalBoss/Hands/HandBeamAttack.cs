using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Charged beam (Plasma hand): pull back, a warning line tracks the player (the hand keeps backing away from them
/// while it aims) and locks, then a laser fires along it,
/// damaging every tick. The laser is the BeamRepeat frames stretched from the muzzle to Beam Length.
/// </summary>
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
    [SerializeField, Min(0.05f)] private float backOffTime = 0.35f;
    [Tooltip("While aiming, how quickly the hand keeps moving away if the player comes closer. 0 = holds still.")]
    [SerializeField, Min(0f)] private float aimRetreatSharpness = 5f;

    [Header("Visuals / Audio")]
    [SerializeField] private Sprite[] chargeFrames;
    [SerializeField, Min(0.05f)] private float chargeVisualSize = 2f;
    [SerializeField] private Sprite[] beamRepeatFrames;
    [Tooltip("Thickness of the laser artwork (1 = as imported).")]
    [SerializeField, Min(0.05f)] private float beamArtScale = 0.7f;
    [SerializeField] private float fps = 16f;
    [SerializeField] private AudioClip chargeSound;
    [SerializeField] private AudioClip fireSound;

    private SpriteFx laser;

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
        Boss.PlaySfx(chargeSound);
        ShapeTelegraph line = SpawnShapeTelegraph(HazardArea.Box(Hand.Fingertip, dir, beamLength, beamWidth), telegraphColor);
        SpriteFx charge = PlayFx(chargeFrames, Hand.Fingertip, 0f, Vector2.one * chargeVisualSize, fps, loop: true);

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
            if (charge != null) charge.transform.position = Hand.Fingertip;
            yield return null;
        }
        if (charge != null) charge.Stop();
        CloseShapeTelegraphs();

        // 2. Fire: the hand holds still; damage ticks along the beam.
        Boss.PlaySfx(fireSound);
        laser = PlayFx(beamRepeatFrames, Hand.Fingertip, Angle(dir), Vector2.one, fps, loop: true);
        float tick = 0f;
        t = 0f;
        while (t < beamDuration)
        {
            t += Time.deltaTime;
            Vector2 origin = Hand.Fingertip;
            PlaceLaser(origin, dir);

            tick -= Time.deltaTime;
            if (tick <= 0f)
            {
                tick += tickInterval;
                DealDamage(HazardArea.Box(origin, dir, beamLength, beamWidth), damagePerTick, new HashSet<IDamageable>());
            }
            yield return null;
        }
        StopLaser(0.15f);
    }

    // Left edge on the muzzle, stretched lengthwise to Beam Length (sized from the first frame so it doesn't jitter).
    private void PlaceLaser(Vector2 origin, Vector2 dir)
    {
        float angle = Angle(dir);
        Bounds b = beamRepeatFrames[0].bounds;
        float sx = beamLength / b.size.x;
        float sy = beamArtScale;
        laser.transform.localScale = new Vector3(sx, sy, 1f);
        laser.transform.SetPositionAndRotation(origin - Rotate(new Vector2(b.min.x * sx, b.center.y * sy), angle),
                                               Quaternion.Euler(0f, 0f, angle));
    }

    private void StopLaser(float fade)
    {
        if (laser != null) laser.Stop(fade);
        laser = null;
    }

    protected override void CleanUp() => StopLaser(0f);
}
