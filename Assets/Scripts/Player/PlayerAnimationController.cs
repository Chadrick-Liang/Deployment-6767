using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bridges the player's existing gameplay components to an Animator without
/// making movement, weapons, or health depend on a specific controller setup.
/// Missing Animator parameters are ignored, so clips can be added incrementally.
/// </summary>
[DisallowMultipleComponent]
public sealed class PlayerAnimationController : MonoBehaviour
{
    private static readonly int SpeedParameter = Animator.StringToHash("Speed");
    private static readonly int ShootParameter = Animator.StringToHash("Shoot");
    private static readonly int HitParameter = Animator.StringToHash("Hit");
    private static readonly int DieParameter = Animator.StringToHash("Die");

    private static readonly int MeleeParameter =
    Animator.StringToHash("Melee");

    private static readonly int FullSpinParameter =
        Animator.StringToHash("FullSpin");

    private static readonly int TeleportInParameter =
        Animator.StringToHash("TeleportIn");

    private static readonly int TeleportOutParameter =
        Animator.StringToHash("TeleportOut");

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private Rigidbody2D body;
    [SerializeField] private PlayerMovement movement;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float movingThreshold = 0.05f;

    [Header("Teleport")]
    [SerializeField] private AudioSource teleportAudioSource;
    [SerializeField] private AudioClip teleportAudioClip;

    private readonly HashSet<int> availableParameters = new HashSet<int>();
    private bool isDead;

    private void Awake()
    {
        if (animator == null)
        {
            Transform bodyTransform = transform.Find("Body");
            if (bodyTransform != null)
                animator = bodyTransform.GetComponent<Animator>();
        }

        if (body == null)
            body = GetComponent<Rigidbody2D>();

        if (movement == null)
            movement = GetComponent<PlayerMovement>();

        if (teleportAudioSource == null)
            teleportAudioSource = GetComponent<AudioSource>();

        CacheAvailableParameters();
    }

    private void Update()
    {
        if (isDead || animator == null)
            return;

        float speed = movement != null
            ? movement.MovementInput.magnitude
            : body != null
                ? body.linearVelocity.magnitude
                : 0f;
        SetFloatIfAvailable(SpeedParameter, speed < movingThreshold ? 0f : speed);
    }

    public void PlayShoot()
    {
        SetTriggerIfAvailable(ShootParameter);
    }

    public void PlayHit()
    {
        if (!isDead)
            SetTriggerIfAvailable(HitParameter);
    }

    public void PlayMelee(float playbackSpeed = 1f)
    {
        SetAttackPlaybackSpeed(playbackSpeed);
        SetTriggerIfAvailable(MeleeParameter);
    }

    public void PlayFullSpin(float playbackSpeed = 1f)
    {
        SetAttackPlaybackSpeed(playbackSpeed);
        SetTriggerIfAvailable(FullSpinParameter);
    }

    public void ResetAttackPlaybackSpeed()
    {
        SetAttackPlaybackSpeed(1f);
    }

    public void PlayTeleportIn()
    {
        PlayTeleport(TeleportInParameter);
    }

    public void PlayTeleportOut()
    {
        PlayTeleport(TeleportOutParameter);
    }

    public void PlayDeath()
    {
        if (isDead)
            return;

        isDead = true;
        ResetAttackPlaybackSpeed();
        SetFloatIfAvailable(SpeedParameter, 0f);
        ResetTriggerIfAvailable(ShootParameter);
        ResetTriggerIfAvailable(HitParameter);
        ResetTriggerIfAvailable(MeleeParameter);
        ResetTriggerIfAvailable(FullSpinParameter);
        ResetTriggerIfAvailable(TeleportInParameter);
        ResetTriggerIfAvailable(TeleportOutParameter);
        SetTriggerIfAvailable(DieParameter);
    }

    private void PlayTeleport(int parameter)
    {
        if (isDead || animator == null || !availableParameters.Contains(parameter))
            return;

        ResetAttackPlaybackSpeed();
        SetFloatIfAvailable(SpeedParameter, 0f);
        ResetTriggerIfAvailable(ShootParameter);
        ResetTriggerIfAvailable(HitParameter);
        ResetTriggerIfAvailable(MeleeParameter);
        ResetTriggerIfAvailable(FullSpinParameter);
        ResetTriggerIfAvailable(TeleportInParameter);
        ResetTriggerIfAvailable(TeleportOutParameter);
        animator.SetTrigger(parameter);

        if (teleportAudioSource != null && teleportAudioClip != null)
            teleportAudioSource.PlayOneShot(teleportAudioClip);
    }

    private void CacheAvailableParameters()
    {
        availableParameters.Clear();

        if (animator == null || animator.runtimeAnimatorController == null)
            return;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
            availableParameters.Add(parameter.nameHash);
    }

    private void SetFloatIfAvailable(int parameter, float value)
    {
        if (animator != null && availableParameters.Contains(parameter))
            animator.SetFloat(parameter, value);
    }

    private void SetTriggerIfAvailable(int parameter)
    {
        if (animator == null || !availableParameters.Contains(parameter))
            return;

        animator.ResetTrigger(parameter);
        animator.SetTrigger(parameter);
    }

    private void ResetTriggerIfAvailable(int parameter)
    {
        if (animator != null && availableParameters.Contains(parameter))
            animator.ResetTrigger(parameter);
    }

    private void SetAttackPlaybackSpeed(float playbackSpeed)
    {
        if (animator != null)
            animator.speed = Mathf.Max(0.01f, playbackSpeed);
    }
}
