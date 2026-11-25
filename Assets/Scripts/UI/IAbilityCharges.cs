/// <summary>
/// Optional: implement alongside IAbilityCooldown for abilities with several
/// uses per cooldown (e.g. dash chain). AbilityCooldownUI shows them as pips.
/// </summary>
public interface IAbilityCharges
{
    int MaxCharges { get; }
    int ChargesRemaining { get; }
}
