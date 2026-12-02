using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attack 3 (phase 2): the boss jumps out of the screen and lands on the player.
///
/// Sequence:  wind-up  ->  jump up off-screen (untouchable)  ->  shadow appears under the player,
///            starts small and grows, follows the player then locks  ->  boss crashes down  ->  damage + recovery
/// </summary>
public class LeapAttack : BossAttack
{
    [Header("Jump")]
    [SerializeField] private float windupTime = 0.4f;
    [Tooltip("How far up the boss travels. Must be enough to leave the camera view (bigger than the camera's Size for an orthographic camera).")]
    [SerializeField] private float leapHeight = 14f;
    [SerializeField] private float riseTime = 0.5f;

    [Header("Shadow (telegraph)")]
    [Tooltip("How long the shadow takes to grow to full size. The boss lands when it is full.")]
    [SerializeField] private float shadowGrowTime = 1.8f;
    [Tooltip("The shadow follows the player for this long, then locks in place.")]
    [SerializeField] private float shadowTrackTime = 1.0f;
    [Tooltip("The shadow starts at this fraction of its final size.")]
    [SerializeField, Range(0.05f, 0.9f)] private float shadowStartScale = 0.15f;
    [SerializeField] private Color shadowColor = new Color(0f, 0f, 0f, 0.55f);

    [Header("Landing")]
    [Tooltip("How fast the boss crashes down once the shadow is full.")]
    [SerializeField] private float fallTime = 0.2f;
    [Tooltip("Radius of the landing damage. Also the final size of the shadow.")]
    [SerializeField] private float landingRadius = 2.5f;
    [SerializeField] private int damage = 2;
    [SerializeField] private float recoveryTime = 1f;
    [Tooltip("Colour of the simple flash used when no landing effect is assigned.")]
    [SerializeField] private Color fallbackImpactColor = new Color(1f, 0.8f, 0.3f, 0.8f);

    [Header("Audio")]
    [Tooltip("The attack's one sound: plays as the leap starts (the boss lands after Wind-up + Rise + Shadow Grow + Fall Time, about 2.9 s) and is cut when the attack ends.")]
    [SerializeField] private AudioClip attackSound;

    [Header("Visuals / Animation (per stage)")]
    [Tooltip("Crouch before jumping.")]
    [SerializeField] private AttackFeedback windupFeedback = new AttackFeedback { animatorTrigger = "LeapWindup" };
    [Tooltip("The take-off (e.g. dust effect, jump animation). Plays while the boss rises.")]
    [SerializeField] private AttackFeedback jumpFeedback = new AttackFeedback { animatorTrigger = "Leap" };
    [Tooltip("The landing (e.g. impact animation). Plays at the landing spot. Set an Effect Duration matching your clip length.")]
    [SerializeField] private AttackFeedback landFeedback = new AttackFeedback { animatorTrigger = "Land", effectDuration = 0.8f };

    // Only used from phase 2 onward by default.
    protected override void Reset()
    {
        base.Reset();
        availableFromPhase = 2;
    }

    protected override void Awake()
    {
        base.Awake();
        InitFeedbacks(windupFeedback, jumpFeedback, landFeedback);
    }

    public override IEnumerator Execute()
    {
        // ---- 1. Wind-up ----
        Boss.Stop();
        Boss.FacePlayer();
        PlayAttackSound(attackSound);
        windupFeedback.Play(Boss, Boss.Position, Boss.transform);
        yield return new WaitForSeconds(windupTime);
        windupFeedback.Stop();

        // ---- 2. Jump up and out of view. While airborne the boss can't be hit. ----
        jumpFeedback.Play(Boss, Boss.Position, Boss.transform);
        Boss.Invulnerable = true;
        Boss.SetBodyColliders(false);

        Vector2 skyPos = Boss.Position + Vector2.up * leapHeight;
        yield return MoveBetween(Boss.Position, skyPos, riseTime);
        jumpFeedback.Stop();

        // ---- 3. Shadow: starts small, grows to full size, follows the player then locks ----
        // (showOuter = false, so the player only sees the growing shadow, not the final size)
        Telegraph shadow = SpawnFillTelegraph(PlayerPos, landingRadius, shadowColor, null, false);
        float t = 0f;
        while (t < shadowGrowTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / shadowGrowTime);
            shadow.SetProgress(Mathf.Lerp(shadowStartScale, 1f, k));

            if (t < shadowTrackTime)
                shadow.transform.position = PlayerPos;

            yield return null;
        }

        Vector2 landPos = shadow.transform.position;

        // ---- 4. Boss crashes down onto the shadow ----
        yield return MoveBetween(landPos + Vector2.up * leapHeight, landPos, fallTime);

        // ---- 5. Landing: become hittable again, effect, damage ----
        CloseTelegraph();
        Boss.SetBodyColliders(true);
        Boss.Invulnerable = false;

        landFeedback.Play(Boss, landPos, null, true);
        if (landFeedback.effect == null)
            Telegraph.Burst(landPos, landingRadius, fallbackImpactColor, 0.3f);

        DealAreaDamage(landPos, landingRadius, damage, new HashSet<IDamageable>());

        // ---- 6. Recovery ----
        yield return new WaitForSeconds(recoveryTime);
        landFeedback.Stop();
    }

    // Moves the boss between two points, accelerating (ease-in) like a jump/fall.
    private IEnumerator MoveBetween(Vector2 from, Vector2 to, float duration)
    {
        float t = 0f;
        while (t < duration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / duration);
            Boss.Teleport(Vector2.Lerp(from, to, k * k));
            yield return null;
        }
        Boss.Teleport(to);
    }

    public override void Cancel()
    {
        base.Cancel();
        // Undo the "airborne" state in case we were interrupted mid-jump.
        Boss.Invulnerable = false;
        Boss.SetBodyColliders(true);
        ForceStopFeedbacks(windupFeedback, jumpFeedback, landFeedback);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(transform.position, landingRadius);
    }
}
