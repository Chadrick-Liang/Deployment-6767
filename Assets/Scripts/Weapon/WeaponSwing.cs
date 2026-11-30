using System;
using System.Collections;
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
    [SerializeField] private float windupAngle = 75f;
    [SerializeField] private float strikeAngle = -45f;
    [SerializeField] private Vector2 windupHandOffset =
        new Vector2(-0.08f, 0.18f);
    [SerializeField] private Vector2 strikeHandOffset =
        new Vector2(0.12f, -0.1f);

    [Header("References")]
    [SerializeField] private WeaponAim weaponAim;
    [SerializeField] private Animator slashAnimator;
    [SerializeField] private SpriteRenderer slashRenderer;

    [Header("Slash Look")]
    [Tooltip("Material for the slash effect. Empty = the body's lit material, so the slash reacts to room light " +
             "exactly like the Full Spin artwork. Assign an unlit material only if you want it to ignore lighting.")]
    [SerializeField] private Material slashMaterial;
    [Tooltip("Tint for the slash effect (white = the artwork's own colours).")]
    [SerializeField] private Color slashColor = Color.white;

    private Coroutine swingRoutine;
    private Vector3 restLocalPosition;
    private Quaternion restRotation;
    private bool hasRestPose;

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

    private void Awake()
    {
        if (weaponAim == null)
            weaponAim = GetComponent<WeaponAim>();

        EnsureSlashVisual();
    }

    public bool TrySwing(
        MeleeWeaponData weapon,
        GameObject owner,
        Transform attackOrigin,
        Vector2 direction,
        Action onFinished,
        int damageAmount = -1,
        Func<int, IDamageable, int> damageResolver = null,
        Action<IDamageable> onHit = null,
        RuntimeAnimatorController slashControllerOverride = null) // < 0 = use the weapon asset's damage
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
            damageAmount,
            damageResolver,
            onHit,
            slashControllerOverride));
        return true;
    }

    public void CancelSwing()
    {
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
        int damageAmount,
        Func<int, IDamageable, int> damageResolver,
        Action<IDamageable> onHit,
        RuntimeAnimatorController slashControllerOverride)
    {
        EnsureSlashVisual();

        restLocalPosition = transform.localPosition;
        restRotation = transform.rotation;
        hasRestPose = true;

        float aimAngle = Mathf.Atan2(
            lockedDirection.y,
            lockedDirection.x) * Mathf.Rad2Deg;

        Vector3 raisedPosition = restLocalPosition +
            RotateOffset(windupHandOffset, aimAngle);
        Vector3 followThroughPosition = restLocalPosition +
            RotateOffset(strikeHandOffset, aimAngle);

        float raisedAngle = aimAngle + windupAngle;
        float followThroughAngle = aimAngle + strikeAngle;

        ConfigureSlashTransform(weapon, owner.transform.root, aimAngle);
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
                aimAngle,
                raisedAngle,
                followThroughAngle,
                lockedDirection);

            if (!slashStarted && normalizedTime >= weapon.SlashStartTime)
            {
                StartSlashVisual(weapon, slashControllerOverride);
                slashStarted = true;
            }

            if (!damageApplied && normalizedTime >= impactTime)
            {
                DealSwingDamage(
                    weapon,
                    owner,
                    attackOrigin,
                    lockedDirection,
                    damageAmount,
                    damageResolver,
                    onHit);
                damageApplied = true;
            }

            elapsed += Time.deltaTime;
            yield return null;
        }

        if (!damageApplied)
            DealSwingDamage(
                weapon,
                owner,
                attackOrigin,
                lockedDirection,
                damageAmount,
                damageResolver,
                onHit);

        transform.localPosition = restLocalPosition;
        transform.rotation = Quaternion.Euler(0f, 0f, aimAngle);
        weaponAim?.ApplyWeaponPresentation(lockedDirection);
        hasRestPose = false;
        StopSlashVisual();

        swingRoutine = null;
        onFinished?.Invoke();
    }

    private static void DealSwingDamage(
        MeleeWeaponData weapon,
        GameObject owner,
        Transform attackOrigin,
        Vector2 direction,
        int damageAmount,
        Func<int, IDamageable, int> damageResolver,
        Action<IDamageable> onHit)
    {
        if (damageAmount < 0)
            weapon.Attack(owner, attackOrigin, direction);
        else
            weapon.AttackWithRange(
                owner,
                attackOrigin,
                direction,
                weapon.normalAttackRange,
                damageAmount,
                damageResolver,
                onHit);
    }

    private void ApplySwingPose(
        float normalizedTime,
        Vector3 restPosition,
        Vector3 raisedPosition,
        Vector3 followThroughPosition,
        float restAngle,
        float raisedAngle,
        float followThroughAngle,
        Vector2 lockedDirection)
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
                lockedDirection);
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
                lockedDirection);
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
            lockedDirection);
    }

    private void ApplyPose(
        Vector3 localPosition,
        float worldAngle,
        Vector2 lockedDirection)
    {
        transform.localPosition = localPosition;
        transform.rotation = Quaternion.Euler(0f, 0f, worldAngle);
        weaponAim?.ApplyWeaponPresentation(lockedDirection);
    }

    private void ConfigureSlashTransform(
        MeleeWeaponData weapon,
        Transform ownerRoot,
        float aimAngle)
    {
        if (slashAnimator == null || slashRenderer == null)
            return;

        Vector3 rotatedOffset = RotateOffset(
            weapon.SlashOffset,
            aimAngle);
        Transform slashTransform = slashAnimator.transform;
        slashTransform.position = ownerRoot.position + rotatedOffset;
        slashTransform.rotation = Quaternion.Euler(
            0f,
            0f,
            aimAngle + weapon.SlashAngleOffset);
        slashTransform.localScale = Vector3.one * weapon.SlashScale;
        slashRenderer.flipX = false;
        slashRenderer.flipY = false;
    }

    private void EnsureSlashVisual()
    {
        if (slashAnimator != null && slashRenderer != null)
            return;

        Transform ownerRoot = transform.root;
        Transform slashTransform = ownerRoot.Find("Melee Slash");

        if (slashTransform == null)
        {
            GameObject slashObject = new GameObject("Melee Slash");
            slashObject.layer = gameObject.layer;
            slashTransform = slashObject.transform;
            slashTransform.SetParent(ownerRoot, false);
        }

        if (slashRenderer == null)
        {
            slashRenderer = slashTransform.GetComponent<SpriteRenderer>();
            if (slashRenderer == null)
                slashRenderer = slashTransform.gameObject.AddComponent<SpriteRenderer>();
        }

        if (slashAnimator == null)
        {
            slashAnimator = slashTransform.GetComponent<Animator>();
            if (slashAnimator == null)
                slashAnimator = slashTransform.gameObject.AddComponent<Animator>();
        }

        SpriteRenderer bodyRenderer =
            ownerRoot.Find("Body")?.GetComponent<SpriteRenderer>();
        if (bodyRenderer != null)
        {
            slashRenderer.sharedMaterial = slashMaterial != null
                ? slashMaterial
                : bodyRenderer.sharedMaterial;
            slashRenderer.sortingLayerID = bodyRenderer.sortingLayerID;
            slashRenderer.sortingOrder = bodyRenderer.sortingOrder + 2;
        }
        else if (slashMaterial != null)
        {
            slashRenderer.sharedMaterial = slashMaterial;
        }

        slashRenderer.color = slashColor;
    }

    private void StartSlashVisual(
        MeleeWeaponData weapon,
        RuntimeAnimatorController slashControllerOverride)
    {
        RuntimeAnimatorController controller = slashControllerOverride != null
            ? slashControllerOverride
            : weapon.SlashAnimatorController;

        if (slashAnimator == null ||
            controller == null)
        {
            return;
        }

        if (slashAnimator.runtimeAnimatorController !=
            controller)
        {
            slashAnimator.runtimeAnimatorController =
                controller;
        }

        float targetDuration = duration * Mathf.Max(
            0.001f,
            weapon.SlashEndTime - weapon.SlashStartTime);
        float clipDuration = GetSlashClipDuration(
            controller);

        slashAnimator.speed = clipDuration > 0f
            ? clipDuration / targetDuration
            : 1f;
        slashAnimator.ResetTrigger(SlashTrigger);
        slashAnimator.SetTrigger(SlashTrigger);
    }

    private void StopSlashVisual()
    {
        if (slashAnimator == null ||
            slashAnimator.runtimeAnimatorController == null)
        {
            if (slashRenderer != null)
                slashRenderer.sprite = null;
            return;
        }

        slashAnimator.ResetTrigger(SlashTrigger);
        slashAnimator.speed = 1f;
        slashAnimator.Play(HiddenState, 0, 0f);
        slashAnimator.Update(0f);
    }

    private void RestoreRestPose()
    {
        if (!hasRestPose)
            return;

        transform.localPosition = restLocalPosition;
        transform.rotation = restRotation;
        hasRestPose = false;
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
