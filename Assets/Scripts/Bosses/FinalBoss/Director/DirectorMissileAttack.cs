using System.Collections;
using UnityEngine;

/// <summary>
/// Missiles (Director): the missile bay opens, missiles leave the launch points one after another and fly to
/// marked spots around the player, exploding when they land. The bay smokes for a moment, then closes.
/// Animator bools: "BayOpen" (true = open, false = close), "Missiles" (true while firing, false = start smoking).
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

    protected override void Reset()
    {
        base.Reset();
        cooldown = 4f;
    }

    public override IEnumerator Execute()
    {
        // 1. Open the bay.
        Boss.SetAnimBool(bayOpenBool, true);
        Boss.PlaySfx(bayOpenSound);
        yield return new WaitForSeconds(bayOpenTime);

        // 2. Fire.
        Boss.SetAnimBool(animatorBool, true);
        for (int i = 0; i < missileCount; i++)
        {
            Vector2 target = PlayerPos + (i == 0 ? Vector2.zero : Random.insideUnitCircle * targetSpread);
            Launch(target);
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

    private void Launch(Vector2 target)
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
