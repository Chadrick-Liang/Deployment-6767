using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D.IK;

/// <summary>
/// A final boss phase 2 hand: an arm hanging from the ceiling.
/// The shoulder and upper arm are fixed. The IK (IK Manager 2D + CCD Solver 2D, chain Elbow -> Wrist) rotates the
/// elbow so the wrist follows the HandTarget; this script moves and turns the HandTarget.
/// Between attacks the hand hovers near the player. It lowers out of the ceiling when its phase starts and pulls
/// back up when it dies, dropping its broken hand.
/// Hand Animator parameters: Aim (Bool), Charging (Bool).
/// Weight: the hand and the rail glide ease in and out (momentum instead of constant speed), the whole arm sways
/// from its shoulder like a hanging weight (lagging behind rail glides, tugged by the hand, kicked by slams and
/// recoil), and the elbow / wrist throw sparks when they turn fast.
/// </summary>
[DefaultExecutionOrder(-20)]   // move the HandTarget before the IK Manager (-10) solves
public class HandBoss : BossController
{
    // Final boss (every phase): immune to Knockback and Wall Pin, projectiles can't be deflected.
    public override bool IsFinalBoss => true;

    public enum HandPose { Fist, Aim }

    [Header("Arm")]
    [SerializeField] private Transform elbow;
    [SerializeField] private Transform wrist;
    [Tooltip("Moved by this script; the IK pulls the wrist onto it. Must not be inside the arm.")]
    [SerializeField] private Transform handTarget;
    [SerializeField] private SpriteRenderer handSprite;
    [Tooltip("Forearm hit box size compared to its sprite.")]
    [SerializeField, Range(0.3f, 1f)] private float forearmHitboxScale = 0.8f;
    [Tooltip("Moves where shots come out, in the hand sprite's space (X = sideways, Y = along the hand).")]
    [SerializeField] private Vector2 muzzleOffset = Vector2.zero;

    [Header("Movement")]
    [SerializeField, Min(0.1f)] private float handSpeed = 3.5f;
    [Tooltip("Degrees per second.")]
    [SerializeField] private float turnSpeed = 240f;
    [Tooltip("Where the hand hovers relative to the player between attacks.")]
    [SerializeField] private Vector2 hoverOffset = new Vector2(3f, 3f);
    [Tooltip("Between attacks the hand only repositions once its hover spot is this far off (so it doesn't " +
             "shadow every step the player takes).")]
    [SerializeField, Min(0f)] private float hoverDeadZone = 2f;

    [Header("Weight")]
    [Tooltip("How long the hand takes to ease toward where it's heading between attacks (higher = heavier).")]
    [SerializeField, Min(0.01f)] private float handSmoothTime = 0.45f;
    [Tooltip("How long the arm takes to ease along its rail (higher = heavier).")]
    [SerializeField, Min(0.01f)] private float railSmoothTime = 0.7f;
    [Tooltip("Most the whole arm swings from its shoulder, in degrees.")]
    [SerializeField, Range(0f, 20f)] private float maxSway = 3f;
    [Tooltip("Degrees of sway per unit/second the arm glides along its rail (it lags behind, like a hanging weight).")]
    [SerializeField, Min(0f)] private float swayPerRailSpeed = 1.5f;
    [Tooltip("Degrees of sway per unit/second the hand moves sideways (the hand tugs the shoulder along).")]
    [SerializeField, Min(0f)] private float swayPerHandSpeed = 0.3f;
    [Tooltip("How hard the sway springs back (higher = quicker).")]
    [SerializeField, Min(1f)] private float swayStiffness = 20f;
    [Tooltip("How fast the swing dies down. About 2 x sqrt(Stiffness) or more = settles without wobbling back and forth.")]
    [SerializeField, Min(0f)] private float swayDamping = 9f;
    [Tooltip("Swing kick from a slam landing (degrees per second). 0 = none.")]
    [SerializeField, Min(0f)] private float impactJolt = 12f;

    [Header("Joint Sparks (coloured like the death sparks)")]
    [Tooltip("The elbow / wrist throw sparks when turning faster than this (degrees per second).")]
    [SerializeField, Min(0f)] private float sparkMinTurnSpeed = 120f;
    [Tooltip("Sparks per degree turned above that speed.")]
    [SerializeField, Min(0f)] private float sparksPerDegree = 0.06f;
    [Tooltip("Sparks thrown on a slam impact (half as many at each joint).")]
    [SerializeField, Min(0)] private int impactSparks = 16;

    [Header("Rail (the whole arm glides sideways)")]
    [Tooltip("Left end of the rail: how far the arm may glide left of where it's placed in the scene.")]
    [SerializeField, Min(0f)] private float railLeft = 1.5f;
    [Tooltip("Right end of the rail: how far the arm may glide right of where it's placed in the scene.")]
    [SerializeField, Min(0f)] private float railRight = 1.5f;
    [Tooltip("Gliding speed along the rail.")]
    [SerializeField, Min(0.1f)] private float railSpeed = 1.8f;

    [Header("Arrival / Death")]
    [Tooltip("Starts this far above where it's placed and lowers in when its phase begins.")]
    [SerializeField, Min(0f)] private float hiddenHeight = 12f;
    [SerializeField, Min(0f)] private float descendTime = 1.6f;
    [SerializeField] private Sprite brokenSprite;
    [SerializeField, Min(0.1f)] private float deathRetractTime = 1.6f;
    [SerializeField] private float brokenFallDistance = 3f;
    [Tooltip("Freeze-frame when the hand is destroyed (real seconds). 0 = none.")]
    [SerializeField, Min(0f)] private float deathHitStop = 0.12f;
    [SerializeField, Range(0f, 1f)] private float deathShake = 0.55f;
    [SerializeField] private Color deathSparkHot = new Color(1f, 0.95f, 0.75f, 1f);
    [SerializeField] private Color deathSparkCool = new Color(0.75f, 0.75f, 0.85f, 1f);
    [SerializeField, Min(0)] private int deathSparks = 40;
    [Tooltip("The broken hand stays on the floor, dimmed to this colour.")]
    [SerializeField] private Color brokenTint = new Color(0.55f, 0.55f, 0.6f, 1f);

    private const string AimParam = "Aim";
    private const string ChargingParam = "Charging";

    private Animator handAnimator;
    private bool hasAimParam, hasChargingParam;
    private float forearmLength;

    private Vector2 destination;
    private bool moving;

    private Vector2? aimDirection;
    private float handAngle;          // where the fingers point (degrees)
    private float handAngleInWrist;   // finger direction relative to the wrist's rotation
    private float handBendAtRest;     // finger direction minus forearm direction at rest

    private float baseY;
    private float lift;               // extra height while up in the ceiling
    private bool descended, descending;

    // Rail: where the arm's root is along it, and what it's gliding for right now.
    private enum RailMode { Hold, Hover, KeepAway }
    private float homeX, rootX;
    private RailMode railMode = RailMode.Hold;
    private float keepAwayDistance;

    // Weight: hand / rail momentum, shoulder sway, joint sparks.
    private Vector2 handVel;          // SmoothDamp velocity of the hand target while gliding
    private float railVel;            // SmoothDamp velocity along the rail
    private Vector2 wristVel;         // measured (smoothed) wrist velocity
    private Vector2 lastWrist;
    private Transform shoulder;
    private Quaternion shoulderRest;
    private float sway, swayVel;
    private ParticleSystem sparks;
    private bool jointsTracked;
    private float lastElbowAngle, lastWristAngle, elbowSparkDebt, wristSparkDebt;
    private bool hoverChosen;
    private Vector2 hoverSpot;        // where the hand is drifting to between attacks
    private float hoverPlayerX;       // the player's x when that spot was chosen (the rail follows this, not every step)

    // Only one hand at a time runs an exclusive attack, so their big moves take turns.
    private static readonly HashSet<HandBoss> busyHands = new HashSet<HandBoss>();

    // ================================================================ used by the attacks

    public Vector2 Wrist => wrist.position;
    public Vector2 HandDirection => (Tip - Wrist).normalized;
    public Vector2 PalmCenter => handSprite.transform.TransformPoint(handSprite.sprite.bounds.center);
    public SpriteRenderer HandRenderer => handSprite;

    /// <summary>Where shots come out: near the end of the hand, plus the Muzzle Offset.</summary>
    public Vector2 Fingertip
    {
        get
        {
            Bounds b = handSprite.sprite.bounds;
            Vector2 local = Vector2.Lerp(b.center, new Vector2(b.center.x, b.min.y), 0.85f) + muzzleOffset;
            return handSprite.transform.TransformPoint(local);
        }
    }

    /// <summary>Glide the hand toward a point at Hand Speed.</summary>
    public void MoveTo(Vector2 worldPosition)
    {
        if (!moving) handVel = wristVel;   // carry the momentum it already has
        destination = worldPosition;
        moving = true;
    }

    /// <summary>Kicks the arm's sway (degrees per second; positive swings the hand to the right).</summary>
    public void Jolt(float degreesPerSecond) => swayVel += degreesPerSecond;

    /// <summary>A heavy hit lands at 'point': camera shake, a rattle through the arm and sparks at the joints.</summary>
    public void Impact(Vector2 point, float shake)
    {
        if (shake > 0f) CameraShaker.Shake(shake);
        Jolt((Random.value < 0.5f ? -1f : 1f) * impactJolt);
        EmitSparks(point, impactSparks);
        EmitSparks(elbow.position, impactSparks / 2);
        EmitSparks(wrist.position, impactSparks / 2);
    }

    public void StopMoving()
    {
        destination = handTarget.position;
        moving = false;
        handVel = Vector2.zero;
        hoverChosen = false;   // pick a fresh hover spot after the attack
    }

    /// <summary>Put the hand at a point this frame (for attacks that drive it directly).</summary>
    public void SetWrist(Vector2 worldPosition)
    {
        moving = false;
        destination = ClampToReach(worldPosition);
        handTarget.position = destination;
    }

    /// <summary>The closest point the wrist can be at: one forearm-length from the elbow, not above it.</summary>
    public Vector2 ClampToReach(Vector2 worldPosition)
    {
        Vector2 e = elbow.position;
        Vector2 d = worldPosition - e;
        if (d.y > 0f) d.y = 0f;
        if (d.sqrMagnitude < 0.000001f) d = Vector2.down;
        return e + d.normalized * forearmLength;
    }

    /// <summary>True if the palm (hand pointing down) can get within 'tolerance' of this point.</summary>
    public bool CanReach(Vector2 palmPoint, float tolerance)
    {
        Vector2 w = WristForPalm(palmPoint, Vector2.down);
        return Vector2.Distance(ClampToReach(w), w) <= tolerance + 0.05f;
    }

    /// <summary>
    /// A wrist position on the arm's arc whose palm is at least 'minDistance' from 'point', nearest 'preferred'.
    /// If none is that far, the one furthest from 'point'.
    /// </summary>
    public Vector2 SpotAwayFrom(Vector2 point, float minDistance, Vector2 preferred)
    {
        Vector2 e = elbow.position;
        float handLength = Vector2.Distance(Wrist, Tip);
        Vector2 best = preferred, furthest = preferred;
        float bestScore = float.MaxValue, furthestDist = -1f;
        bool found = false;

        const int steps = 24;
        for (int i = 0; i <= steps; i++)   // from pointing left, through straight down, to pointing right
        {
            float a = Mathf.Lerp(-180f, 0f, (float)i / steps) * Mathf.Deg2Rad;
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            Vector2 spot = e + dir * forearmLength;
            float d = Vector2.Distance(spot + dir * handLength * 0.5f, point);

            if (d >= minDistance)
            {
                float score = Vector2.Distance(spot, preferred);
                if (score < bestScore) { bestScore = score; best = spot; found = true; }
            }
            if (d > furthestDist) { furthestDist = d; furthest = spot; }
        }
        return found ? best : furthest;
    }

    public void SetPose(HandPose pose)
    {
        if (hasAimParam) handAnimator.SetBool(AimParam, pose == HandPose.Aim);
    }

    public void SetCharging(bool charging)
    {
        if (hasChargingParam) handAnimator.SetBool(ChargingParam, charging);
    }

    /// <summary>Point the hand this way (null = carry on from the forearm).</summary>
    public void AimAt(Vector2? direction)
    {
        aimDirection = direction.HasValue ? direction.Value.normalized : (Vector2?)null;
    }

    /// <summary>Where the wrist must be for the palm to land on 'palm' with the hand pointing 'handDir'.</summary>
    public Vector2 WristForPalm(Vector2 palm, Vector2 handDir) => palm - HandAttack.Rotate(PalmCenter - Wrist, TurnTo(handDir));

    /// <summary>Where the palm is when the wrist is at 'wristPos' and the hand points 'handDir'.</summary>
    public Vector2 PalmForWrist(Vector2 wristPos, Vector2 handDir) => wristPos + HandAttack.Rotate(PalmCenter - Wrist, TurnTo(handDir));

    /// <summary>
    /// While aiming: glide the arm along its rail away from the player until the palm is at least 'distance'
    /// from them (as far as the rail allows).
    /// </summary>
    public void KeepAwayFrom(float distance)
    {
        keepAwayDistance = Mathf.Max(0f, distance);
        railMode = keepAwayDistance > 0f ? RailMode.KeepAway : RailMode.Hold;
    }

    /// <summary>Stop gliding along the rail (the arm stays where it is).</summary>
    public void HoldRail()
    {
        keepAwayDistance = 0f;
        railMode = RailMode.Hold;
    }

    // Statics survive play sessions when domain reload is off: start every session with no hand busy.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => busyHands.Clear();

    public static bool OtherHandBusy(HandBoss me)
    {
        busyHands.RemoveWhere(h => h == null);   // a hand destroyed mid-attack (scene unload, play mode exit) never blocks the other
        foreach (HandBoss h in busyHands)
            if (h != me && h.isActiveAndEnabled && !h.IsDead) return true;
        return false;
    }

    public static void SetBusy(HandBoss hand, bool busy)
    {
        if (hand == null) return;
        if (busy) busyHands.Add(hand); else busyHands.Remove(hand);
    }

    // ================================================================ setup

    protected override void Awake()
    {
        spriteRenderer = handSprite;   // BossController flips / flashes the hand
        handAnimator = handSprite.GetComponent<Animator>();
        hasAimParam = HasParam(AimParam);
        hasChargingParam = HasParam(ChargingParam);
        AddForearmHitbox();            // before base.Awake, so it's switched off with the rest on death
        base.Awake();

        baseY = rb.position.y;
        homeX = rootX = rb.position.x;
        if (elbow.parent != null && elbow.parent != transform)
        {
            shoulder = elbow.parent;   // the arm swings from here
            shoulderRest = shoulder.localRotation;
        }
        lastWrist = wrist.position;
        forearmLength = Vector2.Distance(elbow.position, wrist.position);
        destination = wrist.position;
        handTarget.position = wrist.position;
        handTarget.rotation = wrist.rotation;

        float fingers = DirAngle(Tip - Wrist);
        handAngle = fingers;
        handAngleInWrist = fingers - wrist.eulerAngles.z;
        handBendAtRest = fingers - DirAngle(Wrist - (Vector2)elbow.position);

        CCDSolver2D solver = GetComponentInChildren<CCDSolver2D>();
        IKChain2D chain = solver.GetChain(0);
        chain.target = handTarget;
        chain.transformCount = 2;          // Elbow -> Wrist only
        solver.velocity = 1f;              // no lag behind the target
        solver.constrainRotation = true;   // the wrist copies the target's rotation (aiming)
        solver.Initialize();
    }

    private bool HasParam(string paramName)
    {
        if (handAnimator == null) return false;
        foreach (AnimatorControllerParameter p in handAnimator.parameters)
            if (p.name == paramName) return true;
        return false;
    }

    // The forearm can be hit too: a box fitted to its sprite, on the enemy's layer.
    private void AddForearmHitbox()
    {
        // The forearm sprite: the one under the Elbow that isn't the wrist or hand.
        SpriteRenderer forearmSprite = null;
        foreach (SpriteRenderer sr in elbow.GetComponentsInChildren<SpriteRenderer>(true))
            if (sr.transform != elbow && !sr.transform.IsChildOf(wrist)) { forearmSprite = sr; break; }
        if (forearmSprite == null) return;

        forearmSprite.gameObject.layer = gameObject.layer;
        Bounds b = forearmSprite.sprite.bounds;
        var box = forearmSprite.gameObject.AddComponent<BoxCollider2D>();
        box.offset = b.center;
        box.size = (Vector2)b.size * forearmHitboxScale;
        forearmHitbox = box;
    }

    private BoxCollider2D forearmHitbox;
    private const float AimInset = 0.15f;   // how far inside the forearm box the aim point sits

    /// <summary>
    /// Homing shots steer at the hand, not the first sprite under the root (the upper arm, which can't be hit).
    /// The hand sprite has no hitbox of its own, so unless one is added they aim at the spot on the forearm
    /// hitbox closest to the hand (the wrist end), which they can actually hit.
    /// </summary>
    public override Vector2 AimPoint
    {
        get
        {
            if (handSprite == null) return base.AimPoint;
            Vector2 hand = handSprite.bounds.center;

            Collider2D handHitbox = handSprite.GetComponent<Collider2D>();
            if (handHitbox != null && handHitbox.enabled) return hand;
            if (forearmHitbox == null || !forearmHitbox.enabled) return hand;

            // ClosestPoint lands on the box's edge; nudge it inside so a nail flying at it really overlaps.
            Vector2 edge = forearmHitbox.ClosestPoint(hand);
            Vector2 inward = (Vector2)forearmHitbox.bounds.center - edge;
            return inward.sqrMagnitude > AimInset * AimInset ? edge + inward.normalized * AimInset : edge;
        }
    }

    protected override SpriteRenderer[] GetFlashRenderers() => GetComponentsInChildren<SpriteRenderer>(true);

    private void OnEnable()
    {
        // Wait up in the ceiling until the phase starts.
        if (!descended && rb != null)
        {
            lift = hiddenHeight;
            PlaceRoot();
        }
    }

    private void OnDisable() => SetBusy(this, false);

    protected override void OnDestroy()
    {
        base.OnDestroy();
        SetBusy(this, false);
    }

    // ================================================================ arrival

    protected override void HandleAI()
    {
        if (descended) base.HandleAI();   // normal boss loop
        else if (!descending) StartCoroutine(Descend());
    }

    private IEnumerator Descend()
    {
        descending = true;
        Invulnerable = true;

        float start = lift, t = 0f;
        while (t < descendTime)
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / descendTime), 3f);   // ease out
            lift = Mathf.Lerp(start, 0f, k);
            PlaceRoot();
            yield return null;
        }
        lift = 0f;
        PlaceRoot();

        Invulnerable = false;
        descending = false;
        descended = true;
        Jolt((rootX >= PlayerPosition.x ? -1f : 1f) * impactJolt);   // settles in with a little swing
    }

    // Between attacks: hover near the player.
    protected override void WalkTowardPlayer(float minDistance = -1f)
    {
        railMode = RailMode.Hover;   // the arm glides along its rail toward the hover spot too
        Vector2 wanted = ClampToReach(PlayerPosition + hoverOffset);
        if (!hoverChosen || Vector2.Distance(wanted, hoverSpot) > hoverDeadZone)
        {
            hoverChosen = true;
            hoverSpot = wanted;
            hoverPlayerX = PlayerPosition.x;
        }
        MoveTo(ClampToReach(hoverSpot));
    }

    // ================================================================ per frame (before the IK solves)

    private void LateUpdate()
    {
        TrackJoints();   // reads the pose the IK solved last frame
        UpdateRail();
        UpdateSway();

        if (moving)
        {
            // Ease toward the goal (speeds up and slows down instead of moving at a constant speed).
            Vector2 goal = ClampToReach(destination);
            Vector2 next = Vector2.SmoothDamp(handTarget.position, goal, ref handVel, handSmoothTime, handSpeed);
            handTarget.position = next;
            if ((next - goal).sqrMagnitude < 0.0004f && handVel.sqrMagnitude < 0.01f) moving = false;
        }
        else
        {
            handTarget.position = ClampToReach(handTarget.position);
        }

        // Aim by turning the target (the wrist copies it).
        float forearm = DirAngle(Wrist - (Vector2)elbow.position);
        float wanted = aimDirection.HasValue ? DirAngle(aimDirection.Value) : forearm + handBendAtRest;
        handAngle = Mathf.MoveTowardsAngle(handAngle, wanted, turnSpeed * Time.deltaTime);
        handTarget.rotation = Quaternion.Euler(0f, 0f, handAngle - handAngleInWrist);

        // Hit box and attack-range centre follow the hand.
        Vector2 root = rb.position;
        Bounds hb = handSprite.bounds;
        body.offset = (Vector2)hb.center - root;
        body.size = (Vector2)hb.size * 0.75f;
        bodyCenterOffset = PalmCenter - root;
    }

    // Glides the whole arm along its rail: toward the hover spot between attacks, away from the player while
    // an aimed attack wants room, and not at all during the other attacks (slam, fire wall).
    private void UpdateRail()
    {
        if (!descended || isDead) { railVel = 0f; return; }

        if (railMode == RailMode.Hold)
        {
            // Coast to a stop instead of halting dead.
            if (Mathf.Abs(railVel) < 0.01f) { railVel = 0f; return; }
            railVel = Mathf.MoveTowards(railVel, 0f, railSpeed * 4f * Time.deltaTime);
            float coast = Mathf.Clamp(rootX + railVel * Time.deltaTime, homeX - railLeft, homeX + railRight);
            if (Mathf.Approximately(coast, rootX)) railVel = 0f;
            rootX = coast;
            PlaceRoot();
            return;
        }

        float goal = rootX;
        Vector2 playerPos = PlayerPosition;

        if (railMode == RailMode.Hover)
        {
            // Put the elbow above the hover spot, so the hand hangs near it.
            float off = ((hoverChosen ? hoverPlayerX : playerPos.x) + hoverOffset.x) - elbow.position.x;
            if (Mathf.Abs(off) > 0.1f) goal = rootX + off;
        }
        else   // KeepAway
        {
            float need = keepAwayDistance - Vector2.Distance(PalmCenter, playerPos);
            if (need > 0.1f)
            {
                float side = elbow.position.x >= playerPos.x ? 1f : -1f;   // glide to the side away from the player
                goal = rootX + side * need;
            }
        }

        goal = Mathf.Clamp(goal, homeX - railLeft, homeX + railRight);
        if (Mathf.Approximately(goal, rootX) && Mathf.Abs(railVel) < 0.01f) { railVel = 0f; return; }

        rootX = Mathf.SmoothDamp(rootX, goal, ref railVel, railSmoothTime, railSpeed);
        PlaceRoot();
    }

    // The whole arm hangs from its shoulder: it lags behind rail glides, gets tugged by the hand, and wobbles
    // back (a spring), so moves have weight.
    private void UpdateSway()
    {
        if (shoulder == null) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        float target = 0f;
        if (descended && !isDead)
            target = Mathf.Clamp(-railVel * swayPerRailSpeed + wristVel.x * swayPerHandSpeed, -maxSway, maxSway);

        swayVel += (target - sway) * swayStiffness * dt;
        swayVel *= Mathf.Exp(-swayDamping * dt);
        sway = Mathf.Clamp(sway + swayVel * dt, -maxSway * 1.5f, maxSway * 1.5f);
        shoulder.localRotation = shoulderRest * Quaternion.Euler(0f, 0f, sway);
    }

    // Measures the wrist's speed and how fast the elbow / wrist joints turn; fast turns grind out sparks.
    private void TrackJoints()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        Vector2 w = wrist.position;
        wristVel = Vector2.Lerp(wristVel, (w - lastWrist) / dt, 1f - Mathf.Exp(-20f * dt));
        lastWrist = w;

        float elbowAngle = elbow.localEulerAngles.z;   // upper arm -> forearm
        float wristAngle = wrist.localEulerAngles.z;   // forearm -> hand
        bool active = descended && !isDead && handSprite.enabled;
        if (active && jointsTracked)
        {
            elbowSparkDebt = Spark(elbow.position, Mathf.DeltaAngle(lastElbowAngle, elbowAngle), dt, elbowSparkDebt);
            wristSparkDebt = Spark(wrist.position, Mathf.DeltaAngle(lastWristAngle, wristAngle), dt, wristSparkDebt);
        }
        jointsTracked = active;
        lastElbowAngle = elbowAngle;
        lastWristAngle = wristAngle;
    }

    private float Spark(Vector2 at, float turned, float dt, float debt)
    {
        float speed = Mathf.Abs(turned) / dt;
        debt = Mathf.Min(debt + Mathf.Max(0f, speed - sparkMinTurnSpeed) * dt * sparksPerDegree, 12f);
        int n = Mathf.FloorToInt(debt);
        if (n > 0) { EmitSparks(at, n); debt -= n; }
        return debt;
    }

    private void EmitSparks(Vector2 at, int count)
    {
        if (count <= 0) return;
        if (sparks == null)
        {
            sparks = ParticleFactory.Sparks(transform, deathSparkHot, deathSparkCool,
                                            SortingLayer.IDToName(handSprite.sortingLayerID), handSprite.sortingOrder + 4);
            var m = sparks.main;
            m.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5.5f);
        }
        ParticleFactory.EmitAt(sparks, at, count);
    }

    private void PlaceRoot()
    {
        Vector2 p = new Vector2(rootX, baseY + lift);
        rb.position = p;
        transform.position = new Vector3(p.x, p.y, transform.position.z);
    }

    // ================================================================ death

    protected override void OnDeath()
    {
        base.OnDeath();   // stops attacks, turns off hit boxes, removes the object later
        SetBusy(this, false);
        HoldRail();
        AimAt(null);
        StopMoving();
        StartCoroutine(DeathRoutine());
    }

    // The broken hand falls and fades while the arm pulls back up into the ceiling.
    private IEnumerator DeathRoutine()
    {
        // The blow: freeze-frame, big shake, sparks bursting from the hand.
        HitStop.Play(deathHitStop);
        CameraShaker.Shake(deathShake);
        if (deathSparks > 0)
        {
            var root = new GameObject(name + " Death Sparks").transform;
            root.position = handSprite.transform.position;
            Destroy(root.gameObject, 2f);
            ParticleSystem ps = ParticleFactory.Sparks(root, deathSparkHot, deathSparkCool, SortingLayer.IDToName(handSprite.sortingLayerID), handSprite.sortingOrder + 5);
            var m = ps.main;
            m.startSpeed = new ParticleSystem.MinMaxCurve(3f, 10f);
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.7f);
            ParticleFactory.EmitAt(ps, handSprite.bounds.center, deathSparks);
        }

        var go = new GameObject(name + " Broken Hand");
        go.transform.SetPositionAndRotation(handSprite.transform.position, handSprite.transform.rotation);
        go.transform.localScale = handSprite.transform.lossyScale;
        SpriteRenderer drop = go.AddComponent<SpriteRenderer>();
        drop.sprite = brokenSprite;
        drop.sortingLayerID = handSprite.sortingLayerID;
        drop.sortingOrder = handSprite.sortingOrder;
        drop.sharedMaterial = handSprite.sharedMaterial;
        handSprite.enabled = false;

        Vector3 dropStart = go.transform.position;
        float start = lift, t = 0f;
        while (t < deathRetractTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / deathRetractTime);
            lift = Mathf.Lerp(start, hiddenHeight, k * k);
            PlaceRoot();

            drop.transform.position = dropStart + Vector3.down * brokenFallDistance * k * k;
            drop.color = Color.Lerp(Color.white, brokenTint, k);
            yield return null;
        }

        // Lands on the floor: a thud, then it lies there under everything standing on it.
        CameraShaker.Shake(deathShake * 0.4f);
        drop.sortingLayerName = "Default";
        drop.sortingOrder = 2;
    }

    // ================================================================ helpers

    // Bottom-centre of the hand artwork.
    private Vector2 Tip
    {
        get
        {
            Bounds b = handSprite.sprite.bounds;
            return handSprite.transform.TransformPoint(new Vector3(b.center.x, b.min.y, 0f));
        }
    }

    private float TurnTo(Vector2 dir) => DirAngle(dir) - DirAngle(HandDirection);

    private static float DirAngle(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;

    private void OnDrawGizmosSelected()
    {
        if (handSprite != null && handSprite.sprite != null)
        {
            Gizmos.color = Color.red;   // fire point
            Gizmos.DrawWireSphere(Fingertip, 0.15f);
        }
        if (elbow != null)
        {
            // The rail: where the arm (drawn at elbow height) can glide to.
            float home = Application.isPlaying ? homeX : transform.position.x;
            float dx = elbow.position.x - transform.position.x;
            float y = elbow.position.y;
            Gizmos.color = Color.yellow;
            Vector3 a = new Vector3(home - railLeft + dx, y), b = new Vector3(home + railRight + dx, y);
            Gizmos.DrawLine(a, b);
            Gizmos.DrawLine(a + Vector3.up * 0.3f, a + Vector3.down * 0.3f);
            Gizmos.DrawLine(b + Vector3.up * 0.3f, b + Vector3.down * 0.3f);
        }
        if (elbow != null && wrist != null)
        {
            Gizmos.color = new Color(0f, 1f, 1f, 0.6f);   // where the wrist can be
            Gizmos.DrawWireSphere(elbow.position, Vector2.Distance(elbow.position, wrist.position));
        }
    }
}
