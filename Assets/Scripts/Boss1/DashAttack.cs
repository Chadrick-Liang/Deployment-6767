using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attack 1 (phase 1+): dash to the player, then slash 360 degrees while creeping toward them.
///
/// Sequence:  wind-up  ->  dash  ->  range circle fills (telegraph)  ->  swing (outline shows range)  ->  recovery
/// </summary>
public class DashAttack : BossAttack
{
    [Header("Dash")]
    [Tooltip("Pause before the dash starts.")]
    [SerializeField] private float windupTime = 0.35f;
    [SerializeField] private float dashSpeed = 14f;
    [Tooltip("Safety limit so the dash can never last forever.")]
    [SerializeField] private float dashMaxTime = 1f;
    [Tooltip("The boss stops this far from where the player was when the dash started.")]
    [SerializeField] private float dashStopDistance = 1f;

    [Header("Slash")]
    [Tooltip("Radius of the slash. Also the size of the telegraph and the range outline.")]
    [SerializeField] private float slashRadius = 2.2f;
    [Tooltip("How long the range circle takes to fill before the swing (the player's time to react).")]
    [SerializeField] private float slashChargeTime = 0.6f;
    [SerializeField] private float swingDuration = 0.45f;
    [Tooltip("Speed the boss creeps toward the player during the swing.")]
    [SerializeField] private float swingMoveSpeed = 3f;
    [SerializeField] private int damage = 1;
    [SerializeField] private float recoveryTime = 0.6f;

    [Header("Range Indicators")]
    [Tooltip("Colour of the filling circle shown before the swing.")]
    [SerializeField] private Color chargeColor = new Color(1f, 0.15f, 0.15f, 0.6f);
    [Tooltip("Show a ring outline of the slash range for the whole swing, so the player can see if they're in range.")]
    [SerializeField] private bool showSwingOutline = true;
    [SerializeField] private Color swingOutlineColor = new Color(1f, 0.9f, 0.2f, 0.95f);

    [Header("Visuals / Animation (per stage)")]
    [Tooltip("Pause before the dash (e.g. crouch animation).")]
    [SerializeField] private AttackFeedback windupFeedback = new AttackFeedback { animatorTrigger = "DashWindup" };
    [Tooltip("While dashing (e.g. dash trail effect).")]
    [SerializeField] private AttackFeedback dashFeedback = new AttackFeedback { animatorTrigger = "Dash" };
    [Tooltip("While the range circle fills (e.g. raise-weapon animation).")]
    [SerializeField] private AttackFeedback chargeFeedback = new AttackFeedback { animatorTrigger = "SlashCharge" };
    [Tooltip("During the swing (e.g. your slash effect/animation). The boss itself does not rotate.")]
    [SerializeField] private AttackFeedback swingFeedback = new AttackFeedback { animatorTrigger = "Slash" };

    protected override void Awake()
    {
        base.Awake();
        InitFeedbacks(windupFeedback, dashFeedback, chargeFeedback, swingFeedback);
    }

    public override IEnumerator Execute()
    {
        // ---- 1. Wind-up: stand still, face the player ----
        Boss.Stop();
        Boss.FacePlayer();
        windupFeedback.Play(Boss, Boss.Position, Boss.transform);
        yield return new WaitForSeconds(windupTime);
        windupFeedback.Stop();

        // ---- 2. Dash toward where the player WAS (locked at dash start, so it's dodgeable) ----
        Vector2 targetPos = PlayerPos;
        dashFeedback.Play(Boss, Boss.Position, Boss.transform);

        float t = 0f;
        while (t < dashMaxTime && Vector2.Distance(Boss.Position, targetPos) > dashStopDistance)
        {
            Vector2 dir = (targetPos - Boss.Position).normalized;
            Boss.SetVelocity(dir * dashSpeed);
            Boss.FaceX(dir.x);

            t += Time.deltaTime;
            yield return null;
        }
        Boss.Stop();
        dashFeedback.Stop();

        // ---- 3. Telegraph: a circle around the boss fills up, showing the slash range ----
        chargeFeedback.Play(Boss, Boss.Position, Boss.transform);
        Telegraph fill = SpawnFillTelegraph(Boss.Position, slashRadius, chargeColor, Boss.transform);
        yield return FillTelegraph(fill, slashChargeTime);
        CloseTelegraph();
        chargeFeedback.Stop();

        // ---- 4. Swing: damage everything in range, creep toward the player, show the range outline ----
        swingFeedback.Play(Boss, Boss.Position, Boss.transform);
        if (showSwingOutline)
            SpawnOutlineTelegraph(Boss.Position, slashRadius, swingOutlineColor, Boss.transform);

        var alreadyHit = new HashSet<IDamageable>();   // each target is hit once per swing
        float elapsed = 0f;
        while (elapsed < swingDuration)
        {
            // creep toward the player, but don't push into them
            Vector2 toPlayer = PlayerPos - Boss.Position;
            Boss.SetVelocity(toPlayer.magnitude > 0.8f
                ? toPlayer.normalized * swingMoveSpeed
                : Vector2.zero);

            DealAreaDamage(Boss.Position, slashRadius, damage, alreadyHit);

            elapsed += Time.deltaTime;
            yield return null;
        }

        Boss.Stop();
        CloseTelegraph();        // removes the outline
        swingFeedback.Stop();

        // ---- 5. Recovery: the boss is open for a moment ----
        yield return new WaitForSeconds(recoveryTime);
    }

    public override void Cancel()
    {
        base.Cancel();
        ForceStopFeedbacks(windupFeedback, dashFeedback, chargeFeedback, swingFeedback);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, slashRadius);
    }
}
