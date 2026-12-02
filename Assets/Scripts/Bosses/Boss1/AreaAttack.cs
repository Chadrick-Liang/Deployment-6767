using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attack 2 (phase 1+): an area attack on the player's location.
///
/// Sequence:  marker appears under the player and follows them briefly  ->  marker locks and fills
///            ->  impact (burst effect + damage)  ->  recovery
/// </summary>
public class AreaAttack : BossAttack
{
    [Header("Area")]
    [SerializeField] private float radius = 2.5f;
    [SerializeField] private int damage = 2;

    [Header("Timing")]
    [Tooltip("Total time from the marker appearing to the impact.")]
    [SerializeField] private float windupTime = 1.3f;
    [Tooltip("The marker follows the player for this long, then locks in place. Must be less than the wind-up time.")]
    [SerializeField] private float trackTime = 0.6f;
    [SerializeField] private float recoveryTime = 0.8f;

    [Header("Telegraph")]
    [SerializeField] private Color telegraphColor = new Color(1f, 0.15f, 0.15f, 0.6f);
    [Tooltip("Show an artillery targeting reticle (and a falling shell) instead of the plain filling disc.")]
    [SerializeField] private bool useTargetReticle = true;
    [Tooltip("Crosshair sprite drawn on top of the warning circle (e.g. target_round_b).")]
    [SerializeField] private Sprite reticleSprite;
    [SerializeField] private Color reticleColor = Color.white;
    [Tooltip("Smoke sheet (e.g. FX_Smoke, 4x4 frames) for the falling shell's trail.")]
    [SerializeField] private Texture2D smokeSheet;
    [Tooltip("The shell is seen falling onto the target for this long before impact.")]
    [SerializeField, Min(0f)] private float shellFallTime = 0.35f;
    [Tooltip("Colour of the simple flash used when no impact effect is assigned.")]
    [SerializeField] private Color fallbackImpactColor = new Color(1f, 0.8f, 0.3f, 0.8f);

    [Header("Audio")]
    [Tooltip("The attack's one sound: plays as the warning appears (the shell lands at Wind-up Time) and is cut when the attack ends.")]
    [SerializeField] private AudioClip attackSound;

    [Header("Visuals / Animation (per stage)")]
    [Tooltip("While the marker is filling (e.g. boss raising its arms).")]
    [SerializeField] private AttackFeedback windupFeedback = new AttackFeedback { animatorTrigger = "SlamWindup" };
    [Tooltip("The moment the marker finishes: your burst-of-damage animation. It plays at the locked marker position. Set an Effect Duration matching your clip length.")]
    [SerializeField] private AttackFeedback impactFeedback = new AttackFeedback { animatorTrigger = "Slam", effectDuration = 0.8f };

    protected override void Awake()
    {
        base.Awake();
        InitFeedbacks(windupFeedback, impactFeedback);
    }

    public override IEnumerator Execute()
    {
        // ---- 1. Wind-up: boss stands still; a marker appears on the player ----
        Boss.Stop();
        Boss.FacePlayer();
        PlayAttackSound(attackSound);
        windupFeedback.Play(Boss, Boss.Position, Boss.transform);

        Vector2 impactPos;
        if (useTargetReticle)
        {
            // The usual expanding warning circle, with the crosshair on top.
            Telegraph marker = SpawnFillTelegraph(PlayerPos, radius, telegraphColor);
            reticle = TargetReticle.Spawn(PlayerPos, radius, reticleSprite, reticleColor, 1.4f, false);
            Sprite[] smoke = smokeSheet != null ? SpriteSheet.Grid(smokeSheet, 4, 4, 70f, new Vector2(0.5f, 0.35f)) : null;
            bool dropped = false;
            for (float t = 0f; t < windupTime; t += Time.deltaTime)
            {
                if (t < trackTime) marker.transform.position = PlayerPos;   // follows the player, then locks
                reticle.transform.position = marker.transform.position;
                marker.SetProgress(t / windupTime);
                reticle.SetProgress(t / windupTime, t >= trackTime);
                if (!dropped && t >= windupTime - shellFallTime) { dropped = true; reticle.DropShell(shellFallTime, smoke); }
                yield return null;
            }
            impactPos = marker.transform.position;
            CloseTelegraph();
            Destroy(reticle.gameObject);
            reticle = null;
        }
        else
        {
            Telegraph marker = SpawnFillTelegraph(PlayerPos, radius, telegraphColor);
            yield return FillTelegraph(marker, windupTime, trackTime);   // follows the player, then locks
            impactPos = marker.transform.position;
            CloseTelegraph();
        }

        // ---- 2. Impact at the locked position ----
        windupFeedback.Stop();

        impactFeedback.Play(Boss, impactPos, null, true);   // true = move the effect to the impact point
        if (impactFeedback.effect == null)
            Telegraph.Burst(impactPos, radius, fallbackImpactColor, 0.3f);

        DealAreaDamage(impactPos, radius, damage, new HashSet<IDamageable>());

        // ---- 3. Recovery ----
        yield return new WaitForSeconds(recoveryTime);
        impactFeedback.Stop();
    }

    private TargetReticle reticle;

    public override void Cancel()
    {
        base.Cancel();
        if (reticle != null) { Destroy(reticle.gameObject); reticle = null; }
        ForceStopFeedbacks(windupFeedback, impactFeedback);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, radius);
    }
}
