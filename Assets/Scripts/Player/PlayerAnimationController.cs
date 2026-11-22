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

    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private Rigidbody2D body;
    [SerializeField] private PlayerMovement movement;

    [Header("Movement")]
    [SerializeField, Min(0f)] private float movingThreshold = 0.05f;

    private readonly HashSet<int> availableParameters = new HashSet<int>();
    private bool isDead;

    private void Awake()
    {
        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (body == null)
            body = GetComponent<Rigidbody2D>();

        if (movement == null)
            movement = GetComponent<PlayerMovement>();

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

    public void PlayMelee()
    {
        SetTriggerIfAvailable(MeleeParameter);
    }

    public void PlayFullSpin()
    {
    SetTriggerIfAvailable(FullSpinParameter);
    }

    public void PlayDeath()
    {
        if (isDead)
            return;

        isDead = true;
        SetFloatIfAvailable(SpeedParameter, 0f);
        ResetTriggerIfAvailable(ShootParameter);
        ResetTriggerIfAvailable(HitParameter);
        ResetTriggerIfAvailable(MeleeParameter);
        ResetTriggerIfAvailable(FullSpinParameter);
        SetTriggerIfAvailable(DieParameter);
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
}
