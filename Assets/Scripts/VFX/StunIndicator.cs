using UnityEngine;

/// <summary>
/// Looping "stunned" animation (e.g. circling birds) shown above an enemy's sprite. Follows the
/// enemy and removes itself after its duration, when hidden, or when the enemy dies.
/// </summary>
public class StunIndicator : MonoBehaviour
{
    private MobBase mob;
    private SpriteRenderer mobRenderer;
    private float heightOffset;
    private float endTime;
    private float lift; // centre of the frame above the point where the drawing starts

    /// <param name="contentBottom">Fraction of the frame height (from the bottom) where the drawing starts.</param>
    public static StunIndicator Show(MobBase mob, RuntimeAnimatorController animation, float widthOfEnemy,
        float contentBottom, float heightOffset, float duration)
    {
        if (mob == null || animation == null) return null;

        GameObject go = new GameObject("Stunned (" + mob.name + ")");
        StunIndicator s = go.AddComponent<StunIndicator>();
        s.mob = mob;
        s.mobRenderer = mob.GetComponentInChildren<SpriteRenderer>();
        s.heightOffset = heightOffset;
        s.endTime = Time.time + duration;

        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        Animator anim = go.AddComponent<Animator>();
        anim.runtimeAnimatorController = animation;
        anim.Update(0f); // show the first frame immediately

        if (s.mobRenderer != null)
        {
            sr.sortingLayerID = s.mobRenderer.sortingLayerID;
            sr.sortingOrder = s.mobRenderer.sortingOrder + 20;

            // Scale to a fraction of the enemy's width (measured once, so it doesn't jitter).
            float frameWidth = sr.sprite != null ? sr.sprite.bounds.size.x : 1f;
            float scale = s.mobRenderer.bounds.size.x * widthOfEnemy / Mathf.Max(0.01f, frameWidth);
            go.transform.localScale = Vector3.one * scale;
            float frameHeight = (sr.sprite != null ? sr.sprite.bounds.size.y : 1f) * scale;
            s.lift = frameHeight * (0.5f - contentBottom);
        }

        s.Follow();
        return s;
    }

    public void Hide()
    {
        if (this != null) Destroy(gameObject);
    }

    private void LateUpdate()
    {
        if (mob == null || mob.IsDead || Time.time >= endTime)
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
}
