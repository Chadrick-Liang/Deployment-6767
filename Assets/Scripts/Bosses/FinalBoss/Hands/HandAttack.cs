using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Base class for the hands' attacks (on the same object as HandBoss).
/// Exclusive attacks take turns between the two hands; non-exclusive ones (projectiles) can overlap.
/// Subclasses implement Perform() and, if they spawn lasting things, CleanUp() for when the hand dies mid-attack.
/// </summary>
public abstract class HandAttack : BossAttack
{
    [Header("Hand Attack")]
    [Tooltip("Only one hand at a time runs an exclusive attack.")]
    [SerializeField] protected bool exclusive = true;
    [Tooltip("Pause after the attack before the hand goes back to hovering.")]
    [SerializeField, Min(0f)] protected float recoveryTime = 0.6f;

    protected HandBoss Hand { get; private set; }

    private bool holdingTurn;
    private readonly List<ShapeTelegraph> shapeTelegraphs = new List<ShapeTelegraph>();
    private readonly List<SpriteFx> liveEffects = new List<SpriteFx>();

    protected override void Awake()
    {
        base.Awake();
        Hand = GetComponent<HandBoss>();
    }

    public override bool CanUseNow() => !exclusive || !HandBoss.OtherHandBusy(Hand);

    public sealed override IEnumerator Execute()
    {
        if (exclusive) { HandBoss.SetBusy(Hand, true); holdingTurn = true; }
        Boss.Stop();
        Hand.StopMoving();   // only the attack moves the hand now
        Hand.HoldRail();     // the arm stays put on its rail unless the attack backs off

        yield return Perform();

        // Done shooting: back to the fist, then recover.
        CloseShapeTelegraphs();
        Hand.HoldRail();
        Hand.SetCharging(false);
        Hand.AimAt(null);
        Hand.SetPose(HandBoss.HandPose.Fist);
        if (recoveryTime > 0f) yield return new WaitForSeconds(recoveryTime);

        ReleaseTurn();
    }

    protected abstract IEnumerator Perform();

    protected virtual void CleanUp() { }

    public override void Cancel()
    {
        base.Cancel();
        Hand.HoldRail();
        Hand.SetCharging(false);
        CleanUp();
        CloseShapeTelegraphs();
        foreach (SpriteFx fx in liveEffects) if (fx != null) fx.Stop(0f);
        liveEffects.Clear();
        ReleaseTurn();
    }

    private void ReleaseTurn()
    {
        if (!holdingTurn) return;
        holdingTurn = false;
        HandBoss.SetBusy(Hand, false);
    }

    // ---------------------------------------------------------------- movement

    /// <summary>Moves the wrist to 'to' over 'time'. easeIn = speeds up (slams); otherwise smooth.</summary>
    protected IEnumerator MoveWrist(Vector2 to, float time, bool easeIn = false)
    {
        to = Hand.ClampToReach(to);
        Vector2 from = Hand.Wrist;
        float t = 0f;
        while (t < time)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / time);
            k = easeIn ? k * k : Mathf.SmoothStep(0f, 1f, k);
            Hand.SetWrist(Vector2.Lerp(from, to, k));
            yield return null;
        }
        Hand.SetWrist(to);
    }

    /// <summary>One frame of easing the wrist toward 'to'.</summary>
    protected void GlideWrist(Vector2 to, float sharpness)
    {
        Hand.SetWrist(Vector2.Lerp(Hand.Wrist, Hand.ClampToReach(to), 1f - Mathf.Exp(-sharpness * Time.deltaTime)));
    }

    /// <summary>
    /// Before shooting: swing back to at least 'minDistance' from the player and at least 'pullBack' further than now
    /// (as far as the arm allows).
    /// </summary>
    protected IEnumerator BackOff(float minDistance, float pullBack, float time)
    {
        float now = Vector2.Distance(Hand.PalmCenter, PlayerPos);
        float wanted = Mathf.Max(minDistance, now + pullBack);

        // For the rest of the attack the arm also glides along its rail away from the player to keep this much room.
        Hand.KeepAwayFrom(wanted);

        if (wanted <= now + 0.05f) yield break;
        yield return MoveWrist(Hand.SpotAwayFrom(PlayerPos, wanted, Hand.Wrist), time);
    }

    // ---------------------------------------------------------------- math

    protected static Vector2 RotateToward(Vector2 current, Vector2 target, float maxDegrees)
    {
        float r = Mathf.MoveTowardsAngle(Angle(current), Angle(target), maxDegrees) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(r), Mathf.Sin(r));
    }

    protected static float Angle(Vector2 dir) => Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

    public static Vector2 Rotate(Vector2 v, float degrees)
    {
        float r = degrees * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }

    // ---------------------------------------------------------------- damage / telegraphs / effects

    protected void DealDamage(HazardArea area, int damage, HashSet<IDamageable> alreadyHit) =>
        area.DealDamage(Boss.DamageLayers, damage, alreadyHit, NotifyHit);

    protected ShapeTelegraph SpawnShapeTelegraph(HazardArea area, Color color)
    {
        ShapeTelegraph t = ShapeTelegraph.For(area, color);
        shapeTelegraphs.Add(t);
        return t;
    }

    protected void CloseShapeTelegraphs()
    {
        foreach (ShapeTelegraph t in shapeTelegraphs) if (t != null) t.Close();
        shapeTelegraphs.Clear();
        CloseTelegraph();
    }

    private HandGlowSet glowSet;
    private bool glowLooked;
    /// <summary>The hand's glow set (null if it has none).</summary>
    protected HandGlowSet Glow
    {
        get
        {
            if (!glowLooked) { glowLooked = true; glowSet = GetComponent<HandGlowSet>(); }
            return glowSet;
        }
    }

    /// <summary>Lets the effects spawned so far outlive the hand (e.g. a burning fire wall).</summary>
    protected void KeepEffectsAfterAttack() => liveEffects.Clear();

    /// <summary>Sorting layer the warning shapes (ShapeTelegraph) are drawn on.</summary>
    protected const string TelegraphLayer = "Telegraph";

    /// <summary>
    /// Plays a sprite-sheet effect just above the hand. 'size' = world size of one frame. Empty frames = nothing.
    /// overTelegraphs = draw it on top of the warning shapes (e.g. a charge-up orb at the start of a warning line).
    /// orderOffset = sorting order above the hand (5 = the usual effect level).
    /// </summary>
    protected SpriteFx PlayFx(Sprite[] frames, Vector2 position, float angle, Vector2 size, float fps,
                              bool loop = false, Transform parent = null, bool overTelegraphs = false, int orderOffset = 5)
    {
        if (frames == null || frames.Length == 0) return null;

        Vector2 frame = frames[0].bounds.size;
        Vector2 scale = new Vector2(size.x / frame.x, size.y / frame.y);
        SpriteRenderer hr = Hand.HandRenderer;
        string layer = overTelegraphs ? TelegraphLayer : hr.sortingLayerName;
        int order = overTelegraphs ? 20 + orderOffset : hr.sortingOrder + orderOffset;
        SpriteFx fx = SpriteFx.Spawn(frames, position, angle, scale, fps, loop, 0f, layer, order, parent);
        if (fx != null && Glow != null) Glow.DecorateEffect(fx.Renderer);   // unlit + glow layer
        if (loop) liveEffects.Add(fx);
        return fx;
    }

    /// <summary>
    /// Fits a right-pointing effect so its artwork runs from 'origin' along 'dir' for 'length', 'width' wide.
    /// contentStart / contentLength / contentHeight = the part of the frame the artwork covers (fractions).
    /// </summary>
    protected static void FitAlong(SpriteFx fx, Vector2 origin, Vector2 dir, float length, float width,
                                   float contentStart, float contentLength, float contentHeight)
    {
        Vector2 frame = fx.Renderer.sprite.bounds.size;
        float sx = length / (frame.x * contentLength);
        float sy = width / (frame.y * contentHeight);
        fx.transform.localScale = new Vector3(sx, sy, 1f);
        fx.transform.rotation = Quaternion.Euler(0f, 0f, Angle(dir));
        fx.transform.position = origin + dir.normalized * ((0.5f - contentStart) * frame.x * sx);
    }
}
