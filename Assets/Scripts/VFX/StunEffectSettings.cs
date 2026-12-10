using UnityEngine;

/// <summary>
/// How a stunned enemy looks: a tint on its sprite plus a looping animation (e.g. circling birds)
/// above its head. One asset is shared by every skill that stuns (Wall Pin, Electric Wrench, ...)
/// so they all look the same.
/// </summary>
[CreateAssetMenu(fileName = "StunnedEffect", menuName = "VFX/Stun Effect Settings")]
public class StunEffectSettings : ScriptableObject
{
    [Tooltip("Tint on the enemy's sprite while stunned (multiplies its colours; grey = darker/dimmer).")]
    public Color tint = new Color(0.55f, 0.55f, 0.55f, 1f);

    [Tooltip("Looping animation above the enemy (Stunned_Birds_Combined).")]
    public RuntimeAnimatorController animation;
    [Tooltip("Width of the animation in world units. The same on every enemy, big or small.")]
    [Min(0.1f)] public float iconWidth = 1.3f;
    [Tooltip("Where the drawing starts inside each animation frame, as a fraction of the frame height " +
             "from the bottom (the birds frames have empty space below the birds: 0.23).")]
    [Range(0f, 1f)] public float contentBottom = 0.23f;
    [Tooltip("Extra height above the top of the enemy's sprite (world units). Negative = overlap the head.")]
    public float heightOffset = -0.05f;

    /// <summary>Stuns the mob for 'duration' with this look.</summary>
    public void Apply(MobBase mob, float duration)
    {
        if (mob == null || mob.IsDead || mob.ImmuneToCrowdControl || duration <= 0f) return;

        mob.Stun(duration, tint);
        StunIndicator.Show(mob, animation, iconWidth, contentBottom, heightOffset);
    }
}
