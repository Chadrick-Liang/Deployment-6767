using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fist slam: a shadow follows the player, locks, then the fist crashes down onto it.
/// Only chosen when the fist can reach the player.
/// </summary>
public class HandSlamAttack : HandAttack
{
    [Header("Slam")]
    [Tooltip("How high above the target the fist waits before slamming.")]
    [SerializeField] private float liftHeight = 3f;
    [Tooltip("The shadow follows the player for this long...")]
    [SerializeField, Min(0f)] private float trackTime = 1.1f;
    [Tooltip("...then stays put this long before the fist comes down.")]
    [SerializeField, Min(0f)] private float lockTime = 0.4f;
    [Tooltip("How quickly the raised fist follows the shadow (lower = calmer, lags behind more).")]
    [SerializeField, Min(0.5f)] private float followSharpness = 4f;
    [SerializeField, Min(0.02f)] private float slamTime = 0.2f;
    [SerializeField, Min(0.1f)] private float radius = 2f;
    [SerializeField, Min(0)] private int damage = 2;
    [SerializeField] private Color shadowColor = new Color(0f, 0f, 0f, 0.55f);
    [Tooltip("Camera shake when the fist lands (0 = none).")]
    [SerializeField, Range(0f, 1f)] private float impactShake = 0.15f;

    [Header("Visuals / Audio")]
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float impactFps = 16f;
    [Tooltip("Impact effect size compared to the damage circle.")]
    [SerializeField] private float impactSizeMultiplier = 1.25f;
    [Tooltip("The attack's one sound: plays when the fist lands (not during the shadow warning) and is cut when the hand recovers (Recovery Time).")]
    [SerializeField] private AudioClip attackSound;

    protected override void Reset()
    {
        base.Reset();
        cooldown = 2f;
    }

    public override bool CanUseNow() => base.CanUseNow() && Hand.CanReach(PlayerPos, radius * 0.9f);

    protected override IEnumerator Perform()
    {
        Hand.SetPose(HandBoss.HandPose.Fist);
        Hand.AimAt(Vector2.down);

        // 1. Shadow follows the player, then locks; the fist hangs above it.
        Vector2 target = ReachableTarget(PlayerPos);
        Telegraph shadow = SpawnFillTelegraph(target, radius, shadowColor);
        float total = trackTime + lockTime, t = 0f;
        while (t < total)
        {
            t += Time.deltaTime;
            if (t < trackTime) target = ReachableTarget(PlayerPos);
            shadow.transform.position = target;
            shadow.SetProgress(t / total);
            GlideWrist(Hand.WristForPalm(target + Vector2.up * liftHeight, Vector2.down), followSharpness);
            yield return null;
        }

        // 2. Crash down.
        yield return MoveWrist(Hand.WristForPalm(target, Vector2.down), slamTime, easeIn: true);
        CloseTelegraph();

        // 3. Impact where the fist actually is.
        Vector2 hit = Hand.PalmCenter;
        PlayAttackSound(attackSound);
        Hand.Impact(hit, impactShake);
        DealDamage(HazardArea.Circle(hit, radius), damage, new HashSet<IDamageable>());
        float size = radius * 2f * impactSizeMultiplier;
        PlayFx(impactFrames, hit, 0f, new Vector2(size, size), impactFps);
    }

    // Where the fist can actually land closest to 'wanted'.
    private Vector2 ReachableTarget(Vector2 wanted)
    {
        Vector2 wrist = Hand.ClampToReach(Hand.WristForPalm(wanted, Vector2.down));
        return Hand.PalmForWrist(wrist, Vector2.down);
    }
}
