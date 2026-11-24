using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Fires a laser left or right that leaves a trail of fire. Used when the player is in the lane
public class LineBurnAttack : WelderAttack
{
    [Header("Prefabs")]
    [Tooltip("REQUIRED. Points right, pivot at left-centre.")]
    [SerializeField] private GameObject laserPrefab;
    [Tooltip("Scale a 1-unit laser to the beam length.")]
    [SerializeField] private bool stretchLaserToLength = true;
    [Tooltip("0 = prefab removes itself.")]
    [SerializeField, Min(0f)] private float laserPrefabLifetime = 1.5f;
    [Tooltip("REQUIRED. Fire patch dropped along the beam.")]
    [SerializeField] private GameObject firePrefab;

    [Header("Boss Animation")]
    [SerializeField] private string animationTrigger = "LineBurn";

    [Header("Timing")]
    [SerializeField, Min(0f)] private float laserAppearTime = 0f;
    [Tooltip("When the hitbox starts growing.")]
    [SerializeField, Min(0f)] private float beamStartTime = 0.8f;
    [Tooltip("Time to reach full length. 0 = instant.")]
    [SerializeField, Min(0f)] private float extendTime = 0.3f;
    [SerializeField, Min(0f)] private float holdTime = 0.3f;
    [SerializeField, Min(0f)] private float recoveryTime = 0.6f;

    [Header("Laser")]
    [SerializeField] private float maxLength = 10f;
    [SerializeField] private float beamWidth = 0.6f;
    [Tooltip("Laser spawn point from body centre, facing right.")]
    [SerializeField] private Vector2 eyeOffset = new Vector2(0.4f, 0.7f);
    [Tooltip("Damage lane height from body centre.")]
    [SerializeField] private float laneOffsetY = 0f;
    [Tooltip("Where the damage lane starts, from body centre.")]
    [SerializeField, Min(0f)] private float beamStartDistance = 1.5f;
    [SerializeField] private int beamDamage = 2;
    [Tooltip("Layers that stop the beam (walls).")]
    [SerializeField] private LayerMask blockingLayers = 0;
    [Tooltip("Extra lane height for deciding to fire.")]
    [SerializeField, Min(0f)] private float laneTolerance = 0.2f;

    [Header("Burning Trail")]
    [SerializeField] private float fireSpacing = 1f;
    [SerializeField] private float fireRadius = 0.5f;
    [SerializeField] private float fireDuration = 3f;
    [SerializeField] private int fireTickDamage = 1;
    [SerializeField] private float fireTickInterval = 0.5f;

    [Header("Line Burn Audio")]
    [Tooltip("Laser charging up at the start of the attack.")]
    [SerializeField] private AudioClip chargeSound;
    [Tooltip("The laser firing (at Beam Start Time).")]
    [SerializeField] private AudioClip fireSound;
    [Tooltip("Loop while the beam is out.")]
    [SerializeField] private AudioClip beamLoopSound;
    [Tooltip("The trail catching fire.")]
    [SerializeField] private AudioClip trailIgniteSound;
    [Tooltip("Sizzle loop while the burning trail lasts.")]
    [SerializeField] private AudioClip trailBurnLoopSound;

    protected override IEnumerable<string> MissingPrefabs()
    {
        if (laserPrefab == null) yield return "Laser Prefab";
        if (firePrefab == null) yield return "Fire Prefab";
    }

    protected override bool PlayerInRange() => LaneSideWithPlayer() != 0f;

    // +1/-1 for the lane the player is in, 0 if neither
    private float LaneSideWithPlayer()
    {
        if (Boss.Player == null) return 0f;
        foreach (float side in new[] { 1f, -1f })
        {
            Vector2 start = LaneStart(Boss.Center, side);
            Vector2 dir = new Vector2(side, 0f);
            if (PlayerTouches(HazardArea.Box(start, dir, BeamLength(start, dir), beamWidth + laneTolerance * 2f))) return side;
        }
        return 0f;
    }

    private Vector2 Eye(Vector2 center, float side) => center + new Vector2(eyeOffset.x * side, eyeOffset.y);
    private Vector2 LaneStart(Vector2 center, float side) => new Vector2(center.x + side * beamStartDistance, center.y + laneOffsetY);

    public override IEnumerator Execute()
    {
        Boss.Stop();
        float side = LaneSideWithPlayer();
        if (side == 0f) side = PlayerPos.x >= Boss.Center.x ? 1f : -1f;
        Boss.FaceX(side);

        Vector2 dir = new Vector2(side, 0f);
        Vector2 eye = Eye(Boss.Center, side);            // visual start
        Vector2 origin = LaneStart(Boss.Center, side);   // damage start
        float length = BeamLength(origin, dir);

        Boss.PlayAnim(animationTrigger);
        float start = Time.time;
        Boss.PlaySfx(chargeSound);

        float laserLength = Mathf.Abs(origin.x + side * length - eye.x);
        StartCoroutine(ShowLaser(start, eye, side, laserLength));

        // Hitbox grows outward, hits once, drops fire.
        yield return WaitUntilElapsed(start, beamStartTime);

        Boss.PlaySfx(fireSound);
        Boss.PlaySfx(trailIgniteSound);
        AudioSource beamLoop = Boss.StartLoopSfx(beamLoopSound);
        AudioSource trailLoop = SfxPlayer.StartLoop(trailBurnLoopSound, Boss.transform, Boss.AudioOutput);
        if (trailLoop != null) Destroy(trailLoop.gameObject, extendTime + holdTime + fireDuration);

        var hit = new HashSet<IDamageable>();
        float spacing = Mathf.Max(0.1f, fireSpacing);
        float nextFire = spacing * 0.5f;

        for (float t = 0f; t < extendTime + holdTime; t += Time.deltaTime)
        {
            float current = extendTime > 0f ? length * Mathf.Clamp01(t / extendTime) : length;
            DealDamage(HazardArea.Box(origin, dir, current, beamWidth), beamDamage, hit);

            while (nextFire <= current)
            {
                HazardArea patch = HazardArea.Circle(origin + dir * nextFire, fireRadius);
                SpawnFire(patch, fireTickDamage, fireTickInterval, fireDuration, firePrefab);
                nextFire += spacing;
            }
            yield return null;
        }

        if (beamLoop != null) Destroy(beamLoop.gameObject);
        yield return new WaitForSeconds(recoveryTime);
    }

    private IEnumerator ShowLaser(float start, Vector2 eye, float side, float length)
    {
        yield return WaitUntilElapsed(start, laserAppearTime);

        GameObject laser = SpawnEffect(laserPrefab, eye, laserPrefabLifetime);
        Vector3 s = laser.transform.localScale;
        float xScale = stretchLaserToLength ? length : Mathf.Abs(s.x);
        laser.transform.localScale = new Vector3(xScale * side, s.y, s.z);
    }

    private float BeamLength(Vector2 origin, Vector2 dir)
    {
        if (blockingLayers.value == 0) return maxLength;
        RaycastHit2D wall = Physics2D.Raycast(origin, dir, maxLength, blockingLayers);
        return wall.collider != null ? wall.distance : maxLength;
    }

    // yellow = damage lane, cyan = trigger lane, red = eye.
    protected override void OnDrawGizmosSelected()
    {
        Vector2 center = GizmoCenter;
        foreach (float side in new[] { 1f, -1f })
        {
            Vector2 dir = new Vector2(side, 0f);
            Vector2 eye = Eye(center, side);
            Vector2 lane = LaneStart(center, side);

            Gizmos.color = new Color(0f, 1f, 1f, 0.6f);
            HazardArea.Box(lane, dir, maxLength, beamWidth + laneTolerance * 2f).DrawGizmo();
            Gizmos.color = Color.yellow;
            HazardArea.Box(lane, dir, maxLength, beamWidth).DrawGizmo();
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(eye, 0.12f);
            Gizmos.DrawLine(eye, lane);
        }
    }
}
