/// <summary>
/// Implement on any ability script so AbilityCooldownUI can display it.
/// </summary>
public interface IAbilityCooldown
{
    /// <summary>0 = cooldown just started, 1 = ready.</summary>
    float CooldownProgress { get; }

    /// <summary>True when the ability can be used.</summary>
    bool IsAbilityReady { get; }
}
