using System.Collections;
using UnityEngine;

/// <summary>
/// Attack 1 (phase 1+): dash to the player, then slash with the sword hitbox while creeping toward them.
///
/// Sequence:  wind-up  ->  dash  ->  charge pause  ->  swing  ->  recovery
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
    [Tooltip("Speed multiplier at the start of the dash: a sudden piercing lunge.")]
    [SerializeField, Min(0.1f)] private float dashBurstMultiplier = 2f;
    [Tooltip("Speed multiplier at the end of the dash: it brakes hard after the lunge.")]
    [SerializeField, Min(0.05f)] private float dashEndMultiplier = 0.25f;

    [Header("Slash")]
    [Tooltip("Pause (SlashCharge animation) between the dash and the swing — the player's time to react.")]
    [SerializeField] private float slashChargeTime = 0.6f;
    [SerializeField] private float swingDuration = 0.45f;
    [Tooltip("Speed the boss creeps toward the player during the swing.")]
    [SerializeField] private float swingMoveSpeed = 3f;
    [SerializeField] private int damage = 1;
    [SerializeField] private float recoveryTime = 0.6f;

    [Header("Sword Hitbox")]
    [Tooltip("Arm/sword hitbox under the boss. The Slash animation turns its GameObject on/off (like the melee mob's Arm).")]
    [SerializeField] private MeleeHitbox swordHitbox;
    [Tooltip("Parent of the hitbox. Its X scale is flipped to -1 when the boss faces left.")]
    [SerializeField] private Transform swordPivot;
    [Tooltip("Tick if the hitbox is authored on the RIGHT side of the boss.")]
    [SerializeField] private bool pivotAuthoredFacingRight = true;

    [Header("Audio")]
    [Tooltip("The attack's one sound (e.g. the sword swing): plays as the swing starts and is cut when the attack ends.")]
    [SerializeField] private AudioClip attackSound;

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

        if (swordHitbox == null || swordPivot == null)
        {
            Debug.LogError("DashAttack: assign the Sword Hitbox and Sword Pivot. The attack is disabled until then.", this);
            enabled = false;   // the controller never picks a disabled attack
            return;
        }

        swordHitbox.Init(damage, Boss.transform, Boss.DamageLayers);
        swordHitbox.Hit += _ => onHitTarget.Invoke();
        swordHitbox.gameObject.SetActive(false);   // only the Slash animation turns it on
    }

    // Mirrors the hitbox to the side the boss is facing.
    private void UpdateSwordFacing()
    {
        bool flip = Boss.FacingRight != pivotAuthoredFacingRight;
        Vector3 s = swordPivot.localScale;
        s.x = Mathf.Abs(s.x) * (flip ? -1f : 1f);
        swordPivot.localScale = s;
    }

    private void DisableSword()
    {
        if (swordHitbox != null) swordHitbox.gameObject.SetActive(false);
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
        float dashLength = Mathf.Max(0.01f, Vector2.Distance(Boss.Position, targetPos) - dashStopDistance);
        while (t < dashMaxTime && Vector2.Distance(Boss.Position, targetPos) > dashStopDistance)
        {
            Vector2 dir = (targetPos - Boss.Position).normalized;
            // Fast-then-slow: full burst at the start, braking towards the end of the dash.
            float progress = 1f - Mathf.Clamp01((Vector2.Distance(Boss.Position, targetPos) - dashStopDistance) / dashLength);
            float speed = dashSpeed * Mathf.Lerp(dashBurstMultiplier, dashEndMultiplier, Mathf.Sqrt(progress));
            Boss.SetVelocity(dir * speed);
            Boss.FaceX(dir.x);

            t += Time.deltaTime;
            yield return null;
        }
        Boss.Stop();
        dashFeedback.Stop();

        // ---- 3. Charge: short pause with the SlashCharge animation before the swing ----
        chargeFeedback.Play(Boss, Boss.Position, Boss.transform);
        yield return new WaitForSeconds(slashChargeTime);
        chargeFeedback.Stop();

        // ---- 4. Swing: creep toward the player ----
        // The Slash animation enables the sword hitbox on the frames that should hit.
        UpdateSwordFacing();
        PlayAttackSound(attackSound);
        swingFeedback.Play(Boss, Boss.Position, Boss.transform);

        float elapsed = 0f;
        while (elapsed < swingDuration)
        {
            // creep toward the player, but don't push into them
            Vector2 toPlayer = PlayerPos - Boss.Position;
            Boss.SetVelocity(toPlayer.magnitude > 0.8f
                ? toPlayer.normalized * swingMoveSpeed
                : Vector2.zero);

            elapsed += Time.deltaTime;
            yield return null;
        }

        Boss.Stop();
        DisableSword();          // safety net in case the animation left it on
        swingFeedback.Stop();

        // ---- 5. Recovery: the boss is open for a moment ----
        yield return new WaitForSeconds(recoveryTime);
    }

    public override void Cancel()
    {
        base.Cancel();
        DisableSword();
        ForceStopFeedbacks(windupFeedback, dashFeedback, chargeFeedback, swingFeedback);
    }
}
