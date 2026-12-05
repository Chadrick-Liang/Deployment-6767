using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Looping "stunned" animation (e.g. circling birds) above an enemy's sprite. One per enemy: showing
/// it again while it's up reuses the same one. It stays for as long as the enemy is actually stunned
/// (so overlapping stuns from different skills share it) and removes itself when the stun ends or
/// the enemy dies.
/// </summary>
public class StunIndicator : MonoBehaviour
{
    private static readonly Dictionary<MobBase, StunIndicator> active = new();

    private MobBase mob;
    private SpriteRenderer mobRenderer;
    private float heightOffset;
    private float lift; // centre of the frame above the point where the drawing starts

    /// <param name="contentBottom">Fraction of the frame height (from the bottom) where the drawing starts.</param>
    /// <param name="iconWidth">Width of the animation in world units (the same on every enemy).</param>
    public static StunIndicator Show(MobBase mob, RuntimeAnimatorController animation, float iconWidth,
        float contentBottom, float heightOffset)
    {
        if (mob == null || animation == null) return null;

        if (active.TryGetValue(mob, out StunIndicator existing) && existing != null)
            return existing;

        GameObject go = new GameObject("Stunned (" + mob.name + ")");
        StunIndicator s = go.AddComponent<StunIndicator>();
        s.mob = mob;
        s.mobRenderer = mob.GetComponentInChildren<SpriteRenderer>();
        s.heightOffset = heightOffset;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        Animator anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = animation;
        anim.Update(0f); // show the first frame immediately

        if (s.mobRenderer != null)
        {
            sr.sortingLayerID = s.mobRenderer.sortingLayerID;
            sr.sortingOrder = s.mobRenderer.sortingOrder + 20;
        }

        // Fixed world size, so the icon looks the same on a small mob and a big boss.
        float frameWidth = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
        float scale = iconWidth / Mathf.Max(0.01f, frameWidth);
        go.transform.localScale = Vector3.one * scale;
        float frameHeight = (sr.sprite != null ? sr.sprite.bounds.size.y : 1f) * scale;
        s.lift = frameHeight * (0.5f - contentBottom);

        active[mob] = s;
        s.Follow();
        return s;
    }

    private void LateUpdate()
    {
        if (mob == null || mob.IsDead || !mob.IsStunned)
        {
            Destroy(gameObject);
            return;
        }
        Follow();
    }

    // Bottom of the drawing (not the frame) sits on top of the enemy's sprite.
    private void Follow()
    {
        if (mobRenderer != null)
        {
            Bounds b = mobRenderer.bounds;
            transform.position = new Vector3(b.center.x, b.max.y + lift + heightOffset, mob.transform.position.z);
        }
        else
        {
            transform.position = mob.transform.position + Vector3.up * (1f + heightOffset);
        }
    }

    private void OnDestroy()
    {
        if (mob != null && active.TryGetValue(mob, out StunIndicator s) && s == this)
            active.Remove(mob);
    }
}
