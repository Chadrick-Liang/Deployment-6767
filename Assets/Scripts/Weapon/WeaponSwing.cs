using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rotates a standalone melee sprite through an arc centred on the cursor
/// direction captured when the attack starts. The aim remains locked until
/// recovery completes, while idle aiming remains owned by WeaponAim.
/// </summary>
[DisallowMultipleComponent]
public sealed class WeaponSwing : MonoBehaviour
{
    private static readonly int SlashTrigger = Animator.StringToHash("Slash");
    private static readonly int HiddenState = Animator.StringToHash("Hidden");

    [Header("Swing")]
    [SerializeField, Min(0.05f)] private float duration = 0.25f;
    [SerializeField, Range(0f, 1f)] private float impactTime = 0.5f;
    [SerializeField, Range(0.05f, 0.8f)] private float windupEnd = 0.32f;
    [SerializeField, Range(0.1f, 0.95f)] private float strikeEnd = 0.6f;

    [Header("Arc Relative To Aim")]
    [Tooltip("Total angle the weapon sweeps around the hand. The arc is centred on the cursor: " +
             "it starts half this angle above the aim and ends half this angle below it.")]
    [SerializeField, Range(10f, 300f)] private float swingArc = 120f;
    [Tooltip("On: the hand stays on its pivot and only the weapon rotates around it. " +
             "Off: the hand also moves by the Windup / Strike Hand Offsets below.")]
    [SerializeField] private bool swingFromHandPivot = true;
    [SerializeField]
    private Vector2 windupHandOffset =
        new Vector2(-0.08f, 0.18f);
    [SerializeField]
    private Vector2 strikeHandOffset =
        new Vector2(0.12f, -0.1f);

    [Header("References")]
    [SerializeField] private WeaponAim weaponAim;
    [Tooltip("Standalone wrench on the player's opposite hand.")]
    [SerializeField] private Transform secondaryWeaponTransform;
    [SerializeField] private SpriteRenderer secondaryWeaponRenderer;
    [SerializeField] private Animator slashAnimator;
    [SerializeField] private SpriteRenderer slashRenderer;
    [SerializeField] private Animator secondarySlashAnimator;
    [SerializeField] private SpriteRenderer secondarySlashRenderer;

    [Header("Slash Look")]
    [Tooltip("Material for the slash effect. Empty = the body's lit material, so the slash reacts to room light " +
             "exactly like the Full Spin artwork. Assign an unlit material only if you want it to ignore lighting.")]
    [SerializeField] private Material slashMaterial;
    [Tooltip("Tint for the slash effect (white = the artwork's own colours).")]
    [SerializeField] private Color slashColor = Color.white;
    [Tooltip("Diagonal angle used by each half of the Dual Wrench X slash.")]
    [SerializeField, Range(20f, 70f)] private float dualSlashAngle = 45f;
    [Tooltip("Local X distance from the slash sprite pivot to the visible arc centre.")]
    [SerializeField, Min(0f)] private float dualSlashArtworkCenterOffset = 0.82f;
    [Header("Slash Follows Swing Arc")]
    [Tooltip("On: the slash glow is centred on the hand and sweeps with the weapon's arc (cursor in the middle, " +
             "top to bottom), timed to the strike. Off: the slash placement settings below are used instead.")]
    [SerializeField] private bool glowFollowsSwingArc = true;
    [Tooltip("Centre of the circle the slash artwork's crescent is painted on, in sprite units at scale 1 " +
             "(measured from slash_sheet_1x: slightly left of the sprite centre).")]
    [SerializeField] private Vector2 slashArtArcCenter = new Vector2(-0.065f, 0f);
    [Tooltip("Direction (degrees, sprite space) of the middle of the painted crescent. 0 = along the sprite's +X.")]
    [SerializeField] private float slashArtArcMidAngle = 5f;
    [Tooltip("Point in the slash animation (0-1) where the crescent has finished sweeping; the rest is fade-out. " +
             "That point is lined up with the end of the weapon's strike.")]
    [SerializeField, Range(0.1f, 1f)] private float slashArtSweepFraction = 0.6f;

    [Header("Slash Placement (single slash = dual main stroke)")]
    [Tooltip("Place the single-wrench slash exactly like the Dual Wrench main stroke, so switching between " +
             "one and two wrenches only adds the second stroke. Off = the old single slash placement.")]
    [SerializeField] private bool singleMatchesDualStroke = true;
    [Tooltip("Main stroke sprite pivot relative to the player, in aim space (x = forward along the aim, " +
             "y = sideways, negative = right of the aim), for a 1-unit hit range. The second stroke mirrors " +
             "it across the aim. Default makes the strokes sweep in to out and cross on the hit centre.")]
    [SerializeField] private Vector2 strokePivot = new Vector2(0.12f, -0.605f);
    [Tooltip("Hit range the slash placement and size are tuned for. Longer ranges (e.g. Wrench Range) scale the " +
             "whole slash up around the player by hitRange / this value, so the drawn arc covers the same wedge " +
             "the hit check uses: from the player out to the full range.")]
    [SerializeField, Min(0.01f)] private float slashReferenceRange = 1f;
    [Tooltip("Colour of the second (off-hand) Dual Wrench stroke.")]
    [SerializeField] private Color offhandSlashTint = new Color(1f, 0.35f, 0.35f, 1f);

    [Header("Hit Area = Slash Glow")]
    [Tooltip("On: enemies are hit, and (with Deflect) bullets are deflected, exactly where the slash glow is " +
             "drawn: every stroke (Dual Wrench), at its drawn size (Wrench Range), for whichever slash art is " +
             "playing (Electric Wrench). Off: the old invisible wedge (Normal Attack Range / Angle).")]
    [SerializeField] private bool hitMatchesSlashArt = true;
    [Tooltip("How opaque the glow must be to count. Lower = the soft outer glow counts too.")]
    [SerializeField, Range(0.02f, 1f)] private float slashHitAlphaThreshold = 0.25f;
    [Tooltip("Layers searched for enemy bullets to deflect.")]
    [SerializeField] private LayerMask deflectableLayers = ~0;
    [Tooltip("Play mode, object selected: draw the current hit area (red) and deflect area (cyan).")]
    [SerializeField] private bool drawHitAreaGizmo = true;

    private Coroutine swingRoutine;
    private Vector3 restLocalPosition;
    private Quaternion restRotation;
    private Vector3 secondaryRestLocalPosition;
    private Quaternion secondaryRestRotation;
    private bool hasRestPose;
    private bool hasSecondaryRestPose;

    // Live swing state used by the glow hit area / deflect.
    private bool activeDualWield;
    private bool slashActive;
    private RuntimeAnimatorController activeSlashController;
    private readonly Dictionary<RuntimeAnimatorController, Sprite> lastSlashSprite = new();
    private readonly HashSet<Collider2D> hitCandidates = new();
    private readonly HashSet<Bullet> deflectedThisSwing = new();
    private readonly List<Collider2D> overlapBuffer = new();

    public bool IsSwinging => swingRoutine != null;
    public float Duration => duration;

    /// <summary>
    /// Sets how long one swing lasts (e.g. 1 / attacks-per-second). Takes effect on the next
    /// swing; the one in progress keeps its timing.
    /// </summary>
    public void SetDuration(float seconds)
    {
        if (IsSwinging) return;
        duration = Mathf.Max(0.05f, seconds);
    }

    public void ConfigureSecondaryWeapon(
        Transform weaponTransform,
        SpriteRenderer weaponSpriteRenderer)
    {
        secondaryWeaponTransform = weaponTransform;
        secondaryWeaponRenderer = weaponSpriteRenderer;
    }

    private void Awake()
    {
        if (weaponAim == null)
            weaponAim = GetComponent<WeaponAim>();

        if (secondaryWeaponTransform == null)
            secondaryWeaponTransform = transform.root.Find("Offhand Wrench");

        if (secondaryWeaponRenderer == null && secondaryWeaponTransform != null)
            secondaryWeaponRenderer = secondaryWeaponTransform.GetComponent<SpriteRenderer>();

        EnsureSlashVisual(false);
    }

    public bool TrySwing(
        MeleeWeaponData weapon,
        GameObject owner,
        Transform attackOrigin,
        Vector2 direction,
        Action onFinished,
        float rangeBonus = 0f,
        int damageAmount = -1,
        Func<int, IDamageable, int> damageResolver = null,
        Action<IDamageable> onHit = null,
        RuntimeAnimatorController slashControllerOverride = null,
        bool dualWield = false,
        Func<Bullet, bool> deflectHandler = null) // damageAmount < 0 = use the weapon asset's damage
    {
        if (IsSwinging ||
            weapon == null ||
            owner == null ||
            attackOrigin == null ||
            direction.sqrMagnitude < 0.001f)
        {
            return false;
        }

        Vector2 lockedDirection = direction.normalized;
        swingRoutine = StartCoroutine(SwingRoutine(
            weapon,
            owner,
            attackOrigin,
            lockedDirection,
            onFinished,
            rangeBonus,
            damageAmount,
            damageResolver,
            onHit,
            slashControllerOverride,
            dualWield,
            deflectHandler));
        return true;
    }

    public void CancelSwing()
    {
        slashActive = false;
        if (swingRoutine != null)
        {
            StopCoroutine(swingRoutine);
            swingRoutine = null;
        }

        RestoreRestPose();
        StopSlashVisual();
    }

    private void OnDisable()
    {
        CancelSwing();
    }

    private IEnumerator SwingRoutine(
        MeleeWeaponData weapon,
        GameObject owner,
        Transform attackOrigin,
        Vector2 lockedDirection,
        Action onFinished,
        float rangeBonus,
        int damageAmount,
        Func<int, IDamageable, int> damageResolver,
        Action<IDamageable> onHit,
        RuntimeAnimatorController slashControllerOverride,
        bool dualWield,
        Func<Bullet, bool> deflectHandler)
    {
        dualWield = dualWield && secondaryWeaponTransform != null;
        EnsureSlashVisual(dualWield);

        activeDualWield = dualWield;
        activeSlashController = slashControllerOverride != null
            ? slashControllerOverride
            : weapon.SlashAnimatorController;
        slashActive = false;
        deflectedThisSwing.Clear();

        restLocalPosition = transform.localPosition;
        restRotation = transform.rotation;
        if (dualWield)
        {
            secondaryRestLocalPosition = secondaryWeaponTransform.localPosition;
            secondaryRestRotation = secondaryWeaponTransform.rotation;
            hasSecondaryRestPose = true;
        }
        hasRestPose = true;

        float aimAngle = Mathf.Atan2(
            lockedDirection.y,
            lockedDirection.x) * Mathf.Rad2Deg;

        Vector2 windupOffset = swingFromHandPivot ? Vector2.zero : windupHandOffset;
        Vector2 strikeOffset = swingFromHandPivot ? Vector2.zero : strikeHandOffset;

        Vector3 raisedPosition = restLocalPosition +
            RotateOffset(windupOffset, aimAngle);
        Vector3 followThroughPosition = restLocalPosition +
            RotateOffset(strikeOffset, aimAngle);

        // Arc centred on the cursor, swung around the hand. Aiming left mirrors it so the
        // weapon always starts above the aim line and comes down through it.
        float halfArc = swingArc * 0.5f * (lockedDirection.x < 0f ? -1f : 1f);
        float windupAngle = halfArc;
        float strikeAngle = -halfArc;
        float raisedAngle = aimAngle + windupAngle;
        float followThroughAngle = aimAngle + strikeAngle;

        // Mirror the offhand across the attack's vertical axis. Both
        // wrenches therefore begin above the player, cross during the
        // strike, and finish below on opposite sides.
        Vector2 mirroredWindupOffset = new Vector2(
            -windupOffset.x,
            windupOffset.y);
        Vector2 mirroredStrikeOffset = new Vector2(
            -strikeOffset.x,
            strikeOffset.y);
        Vector3 secondaryRaisedPosition = secondaryRestLocalPosition +
            RotateOffset(mirroredWindupOffset, aimAngle);
        Vector3 secondaryFollowThroughPosition = secondaryRestLocalPosition +
            RotateOffset(mirroredStrikeOffset, aimAngle);
        float secondaryRaisedAngle =
            aimAngle + 180f - windupAngle;
        float secondaryFollowThroughAngle =
            aimAngle + 180f - strikeAngle;

        ConfigureSlashTransform(weapon, owner.transform.root, aimAngle, dualWield, rangeBonus);
        StopSlashVisual();

        bool damageApplied = false;
        bool slashStarted = false;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            float normalizedTime = Mathf.Clamp01(elapsed / duration);
            ApplySwingPose(
                normalizedTime,
                restLocalPosition,
                raisedPosition,
                followThroughPosition,
                secondaryRestLocalPosition,
                secondaryRaisedPosition,
                secondaryFollowThroughPosition,
                aimAngle,
                raisedAngle,
                followThroughAngle,
                secondaryRaisedAngle,
                secondaryFollowThroughAngle,
                lockedDirection,
                dualWield);

            if (!slashStarted && normalizedTime >= SlashStartTime(weapon))
            {
                StartSlashVisual(weapon, slashControllerOverride, dualWield);
                slashStarted = true;
                slashActive = true;
            }

            if (slashStarted)
            {
                RememberSlashSprites();

                // Deflect: bullets bounce off the moment they touch the drawn arc.
                if (deflectHandler != null)
                    DeflectBulletsTouchingSlash(owner, deflectHandler);
            }

            if (!damageApplied && normalizedTime >= impactTime)
            {
                damageApplied = TryDealSwingDamage(
                    weapon,
                    owner,
                    attackOrigin,
                    lockedDirection,
                    damageAmount,
                    rangeBonus,
                    damageResolver,
                    onHit,
                    false);
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (!damageApplied)
            TryDealSwingDamage(
                weapon,
                owner,
                attackOrigin,
                lockedDirection,
                damageAmount,
                rangeBonus,
                damageResolver,
                onHit,
                true);

        slashActive = false;

        transform.localPosition = restLocalPosition;
        transform.rotation = Quaternion.Euler(0f, 0f, aimAngle);
        if (dualWield)
        {
            secondaryWeaponTransform.localPosition = secondaryRestLocalPosition;
            secondaryWeaponTransform.rotation = Quaternion.Euler(0f, 0f, aimAngle);
        }
        weaponAim?.ApplyWeaponPresentation(lockedDirection);
        hasRestPose = false;
        hasSecondaryRestPose = false;
        StopSlashVisual();

        swingRoutine = null;
        onFinished?.Invoke();
    }

    /// <returns>False only when the slash art isn't on screen yet and the hit should wait a frame.</returns>
    private bool TryDealSwingDamage(
        MeleeWeaponData weapon,
        GameObject owner,
        Transform attackOrigin,
        Vector2 direction,
        int damageAmount,
        float rangeBonus,
        Func<int, IDamageable, int> damageResolver,
        Action<IDamageable> onHit,
        bool force)
    {
        if (hitMatchesSlashArt && activeSlashController != null)
        {
            Sprite mainSprite = GetSlashSprite(slashRenderer);
            if (mainSprite == null && !force)
                return false;

            if (mainSprite != null)
            {
                DealSlashAreaDamage(
                    weapon,
                    owner,
                    attackOrigin,
                    mainSprite,
                    damageAmount < 0 ? weapon.damage : damageAmount,
                    damageResolver,
                    onHit);
                return true;
            }
        }

        DealWedgeDamage(
            weapon,
            owner,
            attackOrigin,
            direction,
            damageAmount,
            rangeBonus,
            damageResolver,
            onHit);
        return true;
    }

    // Hit area = everything the slash glow covers over the whole animation (the full arc), for
    // every stroke. Enemies pressed against the player are always hit, as before.
    private void DealSlashAreaDamage(
        MeleeWeaponData weapon,
        GameObject owner,
        Transform attackOrigin,
        Sprite mainSprite,
        int damageAmount,
        Func<int, IDamageable, int> damageResolver,
        Action<IDamageable> onHit)
    {
        hitCandidates.Clear();
        Transform ownerRoot = owner.transform.root;

        AddStrokeHits(slashRenderer, mainSprite, weapon.EnemyLayers, ownerRoot);
        if (activeDualWield)
        {
            Sprite offSprite = GetSlashSprite(secondarySlashRenderer);
            AddStrokeHits(
                secondarySlashRenderer,
                offSprite != null ? offSprite : mainSprite,
                weapon.EnemyLayers,
                ownerRoot);
        }

        foreach (Collider2D c in Physics2D.OverlapCircleAll(
                     attackOrigin.position,
                     MeleeWeaponData.PointBlankDistance,
                     weapon.EnemyLayers))
        {
            if (c.transform.root != ownerRoot)
                hitCandidates.Add(c);
        }

        weapon.DamageColliders(owner, hitCandidates, damageAmount, damageResolver, onHit);
        hitCandidates.Clear();
    }

    private void AddStrokeHits(
        SpriteRenderer stroke,
        Sprite sprite,
        LayerMask layers,
        Transform ownerRoot)
    {
        if (stroke == null || sprite == null)
            return;

        if (!SlashHitShape.TryGetWorldCircle(
                stroke, sprite, true, slashHitAlphaThreshold,
                out Vector2 centre, out float radius))
            return;

        foreach (Collider2D c in Physics2D.OverlapCircleAll(centre, radius, layers))
        {
            if (c.transform.root == ownerRoot || hitCandidates.Contains(c))
                continue;
            if (SlashHitShape.OverlapsCollider(stroke, sprite, true, slashHitAlphaThreshold, c))
                hitCandidates.Add(c);
        }
    }

    private void DeflectBulletsTouchingSlash(GameObject owner, Func<Bullet, bool> deflectHandler)
    {
        DeflectBulletsTouchingStroke(slashRenderer, owner, deflectHandler);
        if (activeDualWield)
            DeflectBulletsTouchingStroke(secondarySlashRenderer, owner, deflectHandler);
    }

    private void DeflectBulletsTouchingStroke(
        SpriteRenderer stroke,
        GameObject owner,
        Func<Bullet, bool> deflectHandler)
    {
        if (stroke == null || !stroke.enabled || stroke.sprite == null)
            return;

        if (!SlashHitShape.TryGetWorldCircle(
                stroke, stroke.sprite, false, slashHitAlphaThreshold,
                out Vector2 centre, out float radius))
            return;

        // Margin so a fast bullet that crossed the arc since last frame is still found.
        ContactFilter2D filter = new ContactFilter2D();
        filter.SetLayerMask(deflectableLayers);
        filter.useTriggers = true;
        overlapBuffer.Clear();
        Physics2D.OverlapCircle(centre, radius + 1.5f, filter, overlapBuffer);

        foreach (Collider2D c in overlapBuffer)
        {
            Bullet bullet = c != null ? c.GetComponentInParent<Bullet>() : null;
            if (bullet == null ||
                deflectedThisSwing.Contains(bullet) ||
                !bullet.IsHostileTo(owner))
                continue;

            if (!BulletTouchesStroke(stroke, bullet))
                continue;

            deflectedThisSwing.Add(bullet);
            deflectHandler(bullet);
        }
    }

    /// <summary>
    /// True while a normal swing's slash glow is on screen and touching the bullet (either stroke).
    /// PlayerHealth uses this so a bullet that reaches the body inside the arc is still deflected.
    /// </summary>
    public bool IsTouchingSlash(Bullet bullet)
    {
        if (!slashActive || bullet == null)
            return false;

        return BulletTouchesStroke(slashRenderer, bullet) ||
               (activeDualWield && BulletTouchesStroke(secondarySlashRenderer, bullet));
    }

    // Tests the bullet's path since the previous frame, so fast bullets can't skip over the thin arc.
    private bool BulletTouchesStroke(SpriteRenderer stroke, Bullet bullet)
    {
        if (stroke == null || !stroke.enabled || stroke.sprite == null)
            return false;

        Vector2 now = bullet.transform.position;
        float travel = bullet.Speed * Mathf.Max(Time.deltaTime, Time.fixedDeltaTime);
        Vector2 back = -bullet.Direction.normalized * travel;
        float radius = bullet.ContactRadius;
        int samples = Mathf.Clamp(Mathf.CeilToInt(travel / Mathf.Max(0.05f, radius * 2f)), 1, 12);

        for (int i = 0; i <= samples; i++)
        {
            Vector2 p = now + back * (i / (float)samples);
            if (SlashHitShape.ContainsCircle(stroke, stroke.sprite, false, slashHitAlphaThreshold, p, radius))
                return true;
        }
        return false;
    }

    private void RememberSlashSprites()
    {
        if (activeSlashController == null)
            return;
        if (slashRenderer != null && slashRenderer.sprite != null)
            lastSlashSprite[activeSlashController] = slashRenderer.sprite;
    }

    // The renderer's current frame, or the last frame seen for this slash art (the hit uses the
    // whole sheet anyway, so any frame of it identifies the art).
    private Sprite GetSlashSprite(SpriteRenderer stroke)
    {
        if (stroke != null && stroke.sprite != null)
            return stroke.sprite;
        return activeSlashController != null &&
               lastSlashSprite.TryGetValue(activeSlashController, out Sprite s)
            ? s
            : null;
    }

    private static void DealWedgeDamage(
        MeleeWeaponData weapon,
        GameObject owner,
        Transform attackOrigin,
        Vector2 direction,
        int damageAmount,
        float rangeBonus,
        Func<int, IDamageable, int> damageResolver,
        Action<IDamageable> onHit)
    {

        float finalRange = weapon.normalAttackRange +
        Mathf.Max(0f, rangeBonus);

        if (damageAmount < 0)
{
    weapon.AttackWithRange(
        owner,
        attackOrigin,
        direction,
        finalRange,
        weapon.damage,
        damageResolver,
        onHit
    );
}
else
{
    weapon.AttackWithRange(
        owner,
        attackOrigin,
        direction,
        finalRange,
        damageAmount,
        damageResolver,
        onHit
    );
}
    }

    private void ApplySwingPose(
        float normalizedTime,
        Vector3 restPosition,
        Vector3 raisedPosition,
        Vector3 followThroughPosition,
        Vector3 secondaryRestPosition,
        Vector3 secondaryRaisedPosition,
        Vector3 secondaryFollowThroughPosition,
        float restAngle,
        float raisedAngle,
        float followThroughAngle,
        float secondaryRaisedAngle,
        float secondaryFollowThroughAngle,
        Vector2 lockedDirection,
        bool dualWield)
    {
        if (normalizedTime < windupEnd)
        {
            float phase = Mathf.SmoothStep(
                0f,
                1f,
                normalizedTime / Mathf.Max(0.001f, windupEnd));
            ApplyPose(
                Vector3.LerpUnclamped(restPosition, raisedPosition, phase),
                Mathf.LerpUnclamped(restAngle, raisedAngle, phase),
                Vector3.LerpUnclamped(
                    secondaryRestPosition,
                    secondaryRaisedPosition,
                    phase),
                Mathf.LerpUnclamped(restAngle, secondaryRaisedAngle, phase),
                lockedDirection,
                dualWield);
            return;
        }

        if (normalizedTime < strikeEnd)
        {
            float phase = (normalizedTime - windupEnd) /
                Mathf.Max(0.001f, strikeEnd - windupEnd);
            phase = 1f - Mathf.Pow(1f - phase, 3f);
            ApplyPose(
                Vector3.LerpUnclamped(
                    raisedPosition,
                    followThroughPosition,
                    phase),
                Mathf.LerpUnclamped(raisedAngle, followThroughAngle, phase),
                Vector3.LerpUnclamped(
                    secondaryRaisedPosition,
                    secondaryFollowThroughPosition,
                    phase),
                Mathf.LerpUnclamped(
                    secondaryRaisedAngle,
                    secondaryFollowThroughAngle,
                    phase),
                lockedDirection,
                dualWield);
            return;
        }

        float recovery = Mathf.SmoothStep(
            0f,
            1f,
            (normalizedTime - strikeEnd) /
            Mathf.Max(0.001f, 1f - strikeEnd));
        ApplyPose(
            Vector3.LerpUnclamped(
                followThroughPosition,
                restPosition,
                recovery),
            Mathf.LerpUnclamped(followThroughAngle, restAngle, recovery),
            Vector3.LerpUnclamped(
                secondaryFollowThroughPosition,
                secondaryRestPosition,
                recovery),
            // Shortest way back to rest (the arc is mirrored when aiming left).
            Mathf.LerpAngle(
                secondaryFollowThroughAngle,
                restAngle,
                recovery),
            lockedDirection,
            dualWield);
    }

    private void ApplyPose(
        Vector3 localPosition,
        float worldAngle,
        Vector3 secondaryLocalPosition,
        float secondaryWorldAngle,
        Vector2 lockedDirection,
        bool dualWield)
    {
        transform.localPosition = localPosition;
        transform.rotation = Quaternion.Euler(0f, 0f, worldAngle);

        if (dualWield && secondaryWeaponTransform != null)
        {
            secondaryWeaponTransform.localPosition = secondaryLocalPosition;
            secondaryWeaponTransform.rotation = Quaternion.Euler(
                0f,
                0f,
                secondaryWorldAngle);
        }

        weaponAim?.ApplyWeaponPresentation(lockedDirection);
    }

    private void ConfigureSlashTransform(
        MeleeWeaponData weapon,
        Transform ownerRoot,
        float aimAngle,
        bool dualWield,
        float rangeBonus = 0f)
    {
        // The hit check is a filled wedge from the player out to hitRange, so the slash is scaled
        // about the player (position and size together) instead of being pushed forward. At the
        // reference range this is exactly the original look; every stroke (single, Dual Wrench
        // offhand, Electric Wrench override) shares this factor so range bonuses stack cleanly.
        float hitRange = weapon.normalAttackRange + Mathf.Max(0f, rangeBonus);
        float rangeScale = hitRange / Mathf.Max(0.01f, slashReferenceRange);
        float slashScale = weapon.SlashScale * rangeScale;

        if (glowFollowsSwingArc)
        {
            // Same mirroring as the weapon: aiming left flips the arc so it still starts above the aim.
            bool aimingLeft = Mathf.Cos(aimAngle * Mathf.Deg2Rad) < 0f;

            PlaceSlashOnArc(slashAnimator, slashRenderer, transform.position, aimAngle, slashScale, aimingLeft);
            if (slashRenderer != null) slashRenderer.color = slashColor;

            // Offhand: from its own hand, sweeping the other way, so the two strokes mirror each other.
            if (dualWield && secondaryWeaponTransform != null)
            {
                PlaceSlashOnArc(secondarySlashAnimator, secondarySlashRenderer,
                    secondaryWeaponTransform.position, aimAngle, slashScale, !aimingLeft);
                if (secondarySlashRenderer != null) secondarySlashRenderer.color = slashColor * offhandSlashTint;
            }
            return;
        }

        if (dualWield || singleMatchesDualStroke)
        {
            // Main stroke: sweeps in to out and crosses the aim line on the hit centre.
            Vector2 pivot = strokePivot * rangeScale;

            ConfigureSlashTransform(
                slashAnimator,
                slashRenderer,
                pivot,
                aimAngle,
                aimAngle + dualSlashAngle,
                slashScale,
                ownerRoot,
                0f,
                false);
            if (slashRenderer != null) slashRenderer.color = slashColor;

            if (!dualWield)
                return;

            // Second stroke: the main one mirrored across the aim, tinted.
            ConfigureSlashTransform(
                secondarySlashAnimator,
                secondarySlashRenderer,
                new Vector2(pivot.x, -pivot.y),
                aimAngle,
                aimAngle - dualSlashAngle,
                slashScale,
                ownerRoot,
                0f,
                true);
            if (secondarySlashRenderer != null) secondarySlashRenderer.color = slashColor * offhandSlashTint;
            return;
        }

        // Old single-slash placement (singleMatchesDualStroke off).
        ConfigureSlashTransform(
            slashAnimator,
            slashRenderer,
            weapon.SlashOffset * rangeScale,
            aimAngle,
            aimAngle + weapon.SlashAngleOffset,
            slashScale,
            ownerRoot,
            0f);
    }

    /// <summary>When the slash glow starts, as a fraction of the swing.</summary>
    private float SlashStartTime(MeleeWeaponData weapon) =>
        glowFollowsSwingArc ? windupEnd : weapon.SlashStartTime;

    /// <summary>
    /// Puts the centre of the painted crescent on <paramref name="handPosition"/> and turns it so the
    /// middle of the crescent points along the aim. The artwork sweeps from its top (+Y) to its bottom;
    /// <paramref name="mirror"/> flips it (flipY) so it sweeps the other way.
    /// </summary>
    private void PlaceSlashOnArc(
        Animator animator,
        SpriteRenderer renderer,
        Vector3 handPosition,
        float aimAngle,
        float scale,
        bool mirror)
    {
        if (animator == null || renderer == null)
            return;

        float midAngle = mirror ? -slashArtArcMidAngle : slashArtArcMidAngle;
        float angle = aimAngle - midAngle;

        Vector2 artCenter = slashArtArcCenter;
        if (mirror) artCenter.y = -artCenter.y;

        Transform slashTransform = animator.transform;
        Vector3 position = handPosition - RotateOffset(artCenter * scale, angle);
        position.z = slashTransform.position.z;

        slashTransform.position = position;
        slashTransform.rotation = Quaternion.Euler(0f, 0f, angle);
        slashTransform.localScale = Vector3.one * scale;
        renderer.flipX = false;
        renderer.flipY = mirror;
    }

    private static void ConfigureSlashTransform(
        Animator animator,
        SpriteRenderer renderer,
        Vector2 offset,
        float offsetAngle,
        float angle,
        float scale,
        Transform ownerRoot,
        float artworkCenterOffset,
        bool mirror = false)
    {
        if (animator == null || renderer == null)
            return;

        Transform slashTransform = animator.transform;
        Vector3 position = ownerRoot.position + RotateOffset(offset, offsetAngle);
        if (artworkCenterOffset > 0f)
        {
            // The painted arc sits to the right of the sprite's centred
            // pivot. Pull that painted centre back to the common crossing
            // point after applying this stroke's independent Z rotation.
            position -= RotateOffset(
                Vector2.right * artworkCenterOffset * scale,
                angle);
        }
        slashTransform.position = position;
        slashTransform.rotation = Quaternion.Euler(0f, 0f, angle);
        slashTransform.localScale = Vector3.one * scale;
        // Rotation supplies the two diagonals. Keeping both sprites
        // unmirrored preserves their shared top-to-bottom frame direction
        // and prevents them joining into one larger arc.
        // One dual stroke may be mirrored across its own length (flipY) so the X is symmetric about
        // the aim line.
        renderer.flipX = false;
        renderer.flipY = mirror;
    }

    private void EnsureSlashVisual(bool includeSecondary)
    {
        EnsureSlashVisual(
            ref slashAnimator,
            ref slashRenderer,
            "Melee Slash",
            2);

        if (includeSecondary)
        {
            EnsureSlashVisual(
                ref secondarySlashAnimator,
                ref secondarySlashRenderer,
                "Melee Slash Offhand",
                3);
        }
    }

    private void EnsureSlashVisual(
        ref Animator animator,
        ref SpriteRenderer renderer,
        string objectName,
        int sortingOffset)
    {
        if (animator != null && renderer != null)
            return;

        Transform ownerRoot = transform.root;
        Transform slashTransform = ownerRoot.Find(objectName);

        if (slashTransform == null)
        {
            GameObject slashObject = new GameObject(objectName);
            slashObject.layer = gameObject.layer;
            slashTransform = slashObject.transform;
            slashTransform.SetParent(ownerRoot, false);
        }

        if (renderer == null)
        {
            renderer = slashTransform.GetComponent<SpriteRenderer>();
            if (renderer == null)
                renderer = slashTransform.gameObject.AddComponent<SpriteRenderer>();
        }

        if (animator == null)
        {
            animator = slashTransform.GetComponent<Animator>();
            if (animator == null)
                animator = slashTransform.gameObject.AddComponent<Animator>();
        }

        SpriteRenderer bodyRenderer =
            ownerRoot.Find("Body")?.GetComponent<SpriteRenderer>();
        if (bodyRenderer != null)
        {
            renderer.sharedMaterial = slashMaterial != null
                ? slashMaterial
                : bodyRenderer.sharedMaterial;
            renderer.sortingLayerID = bodyRenderer.sortingLayerID;
            renderer.sortingOrder = bodyRenderer.sortingOrder + sortingOffset;
        }
        else if (slashMaterial != null)
        {
            renderer.sharedMaterial = slashMaterial;
        }

        renderer.color = slashColor;
    }

    private void StartSlashVisual(
        MeleeWeaponData weapon,
        RuntimeAnimatorController slashControllerOverride,
        bool dualWield)
    {
        RuntimeAnimatorController controller = slashControllerOverride != null
            ? slashControllerOverride
            : weapon.SlashAnimatorController;

        if (controller == null)
            return;

        // Arc mode: the crescent finishes sweeping (slashArtSweepFraction of the clip) exactly when the
        // weapon's strike ends, then fades out.
        float targetDuration = glowFollowsSwingArc
            ? duration * Mathf.Max(0.001f, strikeEnd - windupEnd) / slashArtSweepFraction
            : duration * Mathf.Max(0.001f, weapon.SlashEndTime - weapon.SlashStartTime);
        float clipDuration = GetSlashClipDuration(
            controller);

        StartSlashVisual(
            slashAnimator,
            controller,
            targetDuration,
            clipDuration);

        if (dualWield)
        {
            StartSlashVisual(
                secondarySlashAnimator,
                controller,
                targetDuration,
                clipDuration);
        }
    }

    private static void StartSlashVisual(
        Animator animator,
        RuntimeAnimatorController controller,
        float targetDuration,
        float clipDuration)
    {
        if (animator == null)
            return;

        if (animator.runtimeAnimatorController != controller)
            animator.runtimeAnimatorController = controller;

        animator.speed = clipDuration > 0f
            ? clipDuration / targetDuration
            : 1f;
        animator.ResetTrigger(SlashTrigger);
        animator.SetTrigger(SlashTrigger);
    }

    private void StopSlashVisual()
    {
        StopSlashVisual(slashAnimator, slashRenderer);
        StopSlashVisual(secondarySlashAnimator, secondarySlashRenderer);
    }

    private static void StopSlashVisual(
        Animator animator,
        SpriteRenderer renderer)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
        {
            if (renderer != null)
                renderer.sprite = null;
            return;
        }

        animator.ResetTrigger(SlashTrigger);
        animator.speed = 1f;
        animator.Play(HiddenState, 0, 0f);
        animator.Update(0f);
    }

    private void RestoreRestPose()
    {
        if (!hasRestPose)
            return;

        transform.localPosition = restLocalPosition;
        transform.rotation = restRotation;

        if (hasSecondaryRestPose && secondaryWeaponTransform != null)
        {
            secondaryWeaponTransform.localPosition = secondaryRestLocalPosition;
            secondaryWeaponTransform.rotation = secondaryRestRotation;
        }

        hasRestPose = false;
        hasSecondaryRestPose = false;
    }

    private readonly List<Vector3> gizmoCells = new();

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying || !drawHitAreaGizmo || !hitMatchesSlashArt || !slashActive)
            return;

        DrawStrokeGizmo(slashRenderer);
        if (activeDualWield)
            DrawStrokeGizmo(secondarySlashRenderer);
    }

    private void DrawStrokeGizmo(SpriteRenderer stroke)
    {
        Sprite sprite = GetSlashSprite(stroke);
        if (sprite == null) return;

        gizmoCells.Clear();
        float size = SlashHitShape.CollectWorldCells(stroke, sprite, true, slashHitAlphaThreshold, gizmoCells);
        Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.35f);
        foreach (Vector3 c in gizmoCells) Gizmos.DrawCube(c, Vector3.one * size);

        if (stroke.sprite == null) return;
        gizmoCells.Clear();
        size = SlashHitShape.CollectWorldCells(stroke, stroke.sprite, false, slashHitAlphaThreshold, gizmoCells);
        Gizmos.color = new Color(0.2f, 1f, 1f, 0.6f);
        foreach (Vector3 c in gizmoCells) Gizmos.DrawWireCube(c, Vector3.one * size);
    }

    private static Vector3 RotateOffset(Vector2 offset, float angle)
    {
        return Quaternion.Euler(0f, 0f, angle) * (Vector3)offset;
    }

    private static float GetSlashClipDuration(
        RuntimeAnimatorController controller)
    {
        foreach (AnimationClip clip in controller.animationClips)
        {
            if (clip != null && clip.name == "MeleeSlash")
                return clip.length;
        }

        return 0f;
    }
}
