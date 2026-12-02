using UnityEngine;

public class SpecialAttackCharge : MonoBehaviour, IAbilityCooldown
{
    [Header("Cooldown Settings")]
    [SerializeField, Min(0f)]
    private float cooldownDuration = 10f;

    private float cooldownEndTime;
    // Length of the cooldown currently running (with the skill reduction applied when it started),
    // so the pie always fills from empty to full, just faster at higher reduction levels.
    private float activeCooldownDuration;

    // Reference to the PlayerSkillManager to access special skill cooldown reduction
    private PlayerSkillManager skillManager;

    public bool IsReady => Time.time >= cooldownEndTime;

    public float RemainingCooldown =>
        Mathf.Max(0f, cooldownEndTime - Time.time);

    public float CooldownDuration =>
    Mathf.Max(0f, cooldownDuration -
        (skillManager != null
            ? skillManager.SpecialCooldownReduction
            : 0f));

    // IAbilityCooldown implementation
    public float CooldownProgress =>
        activeCooldownDuration <= 0f
            ? 1f
            : Mathf.Clamp01(
                1f - RemainingCooldown / activeCooldownDuration
            );

    public bool IsAbilityReady => IsReady;

    private void Awake()
    {
        skillManager = GetComponent<PlayerSkillManager>();
    }

    public bool TryStartCooldown()
    {
        if (!IsReady)
            return false;

        activeCooldownDuration = CooldownDuration;
        cooldownEndTime = Time.time + activeCooldownDuration;

        Debug.Log(
            $"[Special Attack] Cooldown started! " +
            $"{CooldownDuration} seconds."
        );

        return true;
    }
}
