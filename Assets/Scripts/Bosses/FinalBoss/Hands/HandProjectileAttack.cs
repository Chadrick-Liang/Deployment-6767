using System.Collections;
using UnityEngine;

/// <summary>
/// Shooting (Plasma finger gun / Fire fireballs): pull back, aim and charge, then fire volleys from the muzzle.
/// If Projectile Frames are set, they replace the prefab's sprite; leave them empty to use the prefab's own look.
/// </summary>
public class HandProjectileAttack : HandAttack
{
    [Header("Projectile")]
    [Tooltip("An enemy Bullet prefab (e.g. a RangedProjectile variant).")]
    [SerializeField] private Bullet projectilePrefab;
    [SerializeField] private Sprite[] projectileFrames;
    [SerializeField] private float projectileFps = 14f;
    [Tooltip("World size of one projectile frame.")]
    [SerializeField, Min(0.05f)] private float projectileVisualSize = 1.4f;
    [SerializeField, Min(0.1f)] private float projectileSpeed = 9f;
    [SerializeField, Min(0)] private int damage = 1;

    [Header("Back Off")]
    [Tooltip("Before firing, swing back to at least this far from the player...")]
    [SerializeField, Min(0f)] private float backOffDistance = 4f;
    [Tooltip("...and at least this much further than it was.")]
    [SerializeField, Min(0f)] private float pullBack = 1.5f;
    [SerializeField, Min(0.05f)] private float backOffTime = 0.6f;
    [Tooltip("While aiming, how quickly the hand keeps moving away if the player comes closer. 0 = holds still.")]
    [SerializeField, Min(0f)] private float aimRetreatSharpness = 2f;

    [Header("Volleys")]
    [SerializeField, Min(0f)] private float chargeTime = 0.6f;
    [SerializeField, Min(1)] private int volleys = 3;
    [SerializeField, Min(0f)] private float timeBetweenVolleys = 0.3f;
    [SerializeField, Min(1)] private int projectilesPerVolley = 1;
    [Tooltip("Total fan angle when firing several projectiles per volley.")]
    [SerializeField, Range(0f, 120f)] private float spreadAngle = 0f;
    [Tooltip("Degrees per second the hand turns to follow the player between volleys.")]
    [SerializeField] private float aimTurnSpeed = 200f;

    [Header("Visuals / Audio")]
    [SerializeField] private Sprite[] chargeFrames;
    [SerializeField, Min(0.05f)] private float chargeVisualSize = 1.6f;
    [SerializeField] private Sprite[] muzzleFrames;
    [SerializeField, Min(0.05f)] private float muzzleVisualSize = 1.4f;
    [SerializeField] private float effectFps = 18f;
    [Tooltip("The attack's one sound: plays when the first volley fires (not during the charge) and is cut when the hand recovers after the last volley.")]
    [SerializeField] private AudioClip attackSound;

    protected override void Reset()
    {
        base.Reset();
        exclusive = false;
        cooldown = 2f;
        recoveryTime = 0.4f;
    }

    protected override IEnumerator Perform()
    {
        Hand.SetPose(HandBoss.HandPose.Aim);
        yield return BackOff(backOffDistance, pullBack, backOffTime);

        // 1. Charge while turning toward the player.
        Vector2 aim = (PlayerPos - Hand.Fingertip).normalized;
        Hand.AimAt(aim);
        Hand.SetCharging(true);
        SpriteFx charge = PlayFx(chargeFrames, Hand.Fingertip, 0f, Vector2.one * chargeVisualSize, effectFps, loop: true);

        float t = 0f;
        while (t < chargeTime)
        {
            t += Time.deltaTime;
            KeepBackingOff();
            aim = RotateToward(aim, PlayerPos - Hand.Fingertip, aimTurnSpeed * 2f * Time.deltaTime);
            Hand.AimAt(aim);
            if (charge != null) charge.transform.position = Hand.Fingertip;
            yield return null;
        }
        if (charge != null) charge.Stop();

        // 2. Volleys.
        for (int v = 0; v < volleys; v++)
        {
            if (v > 0)
            {
                float w = 0f;
                while (w < timeBetweenVolleys)
                {
                    w += Time.deltaTime;
                    KeepBackingOff();
                    aim = RotateToward(aim, PlayerPos - Hand.Fingertip, aimTurnSpeed * Time.deltaTime);
                    Hand.AimAt(aim);
                    yield return null;
                }
            }
            if (v == 0) PlayAttackSound(attackSound);
            FireVolley(Hand.HandDirection);
        }
    }

    // Keep backing away from the player while aiming (same as the beam).
    private void KeepBackingOff()
    {
        if (aimRetreatSharpness > 0f)
            GlideWrist(Hand.SpotAwayFrom(PlayerPos, backOffDistance, Hand.Wrist), aimRetreatSharpness);
    }

    private void FireVolley(Vector2 dir)
    {
        Vector2 muzzle = Hand.Fingertip;
        PlayFx(muzzleFrames, muzzle, Angle(dir), Vector2.one * muzzleVisualSize, effectFps);

        for (int i = 0; i < projectilesPerVolley; i++)
        {
            float offset = projectilesPerVolley == 1 ? 0f
                : Mathf.Lerp(-spreadAngle * 0.5f, spreadAngle * 0.5f, (float)i / (projectilesPerVolley - 1));
            Vector2 d = Quaternion.Euler(0f, 0f, offset) * dir;

            Bullet b = Instantiate(projectilePrefab, muzzle, Quaternion.Euler(0f, 0f, Angle(d)));
            if (projectileFrames.Length > 0) ApplyLook(b);   // empty = keep the prefab's own (animated) look
            else if (Glow != null) Glow.DecorateEffect(b.GetComponent<SpriteRenderer>());
            b.Launch(d, projectileSpeed, damage, Boss.gameObject);
        }
    }

    // Shows the animated frames on a child (so the bullet's collider isn't rescaled) and hides the prefab's sprite.
    private void ApplyLook(Bullet b)
    {
        SpriteRenderer own = b.GetComponent<SpriteRenderer>();
        var go = new GameObject("Look");
        go.transform.SetParent(b.transform, false);
        go.transform.localScale = Vector3.one * (projectileVisualSize / projectileFrames[0].bounds.size.x) / b.transform.lossyScale.x;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sortingLayerID = own.sortingLayerID;
        sr.sortingOrder = own.sortingOrder;
        sr.sharedMaterial = own.sharedMaterial;
        own.enabled = false;
        SpriteFx.Attach(sr, projectileFrames, projectileFps);
        if (Glow != null) Glow.DecorateEffect(sr);
    }
}
