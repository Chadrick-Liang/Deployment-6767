using UnityEngine;

public class SpecialAttackCharge : MonoBehaviour, IAbilityCooldown
{
    [Header("Cooldown Settings")]
    [SerializeField, Min(0f)]
    private float cooldownDuration = 10f;

    private float cooldownEndTime;

    public bool IsReady => Time.time >= cooldownEndTime;

    public float RemainingCooldown =>
        Mathf.Max(0f, cooldownEndTime - Time.time);

    public float CooldownDuration => cooldownDuration;

    // IAbilityCooldown implementation
    public float CooldownProgress =>
        cooldownDuration <= 0f
            ? 1f
            : Mathf.Clamp01(
                1f - RemainingCooldown / cooldownDuration
            );

    public bool IsAbilityReady => IsReady;

    public bool TryStartCooldown()
    {
        if (!IsReady)
            return false;

        cooldownEndTime = Time.time + cooldownDuration;

        Debug.Log(
            $"[Special Attack] Cooldown started! " +
            $"{cooldownDuration} seconds."
        );

        return true;
    }
}
