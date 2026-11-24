using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Draws a half-circle arc below the boss that bursts into flames.
public class ArcAttack : WelderAttack
{
    [Header("Prefab")]
    [Tooltip("REQUIRED prefab asset. Pivot at arc centre, pointing down.")]
    [SerializeField] private GameObject arcPrefab;
    [SerializeField] private string extinguishTrigger = "Extinguish";
    [Tooltip("Extinguish clip length.")]
    [SerializeField, Min(0f)] private float extinguishTime = 0.72f;

    [Header("Boss Animation")]
    [SerializeField] private string animationTrigger = "ArcAttack";

    [Header("Timing")]
    [Tooltip("When the arc ignites (after spawn).")]
    [SerializeField, Min(0f)] private float fireStartTime = 1.48f;
    [SerializeField, Min(0f)] private float fireDuration = 4f;
    [Tooltip("Pause after ignition before the boss moves.")]
    [SerializeField, Min(0f)] private float recoveryTime = 0.7f;

    [Header("Arc")]
    [SerializeField] private float radius = 3f;
    [Tooltip("Arc centre offset from body centre (X mirrors when flipped).")]
    [SerializeField] private Vector2 originOffset = Vector2.zero;

    [Header("Fire Damage")]
    [SerializeField] private int fireDamage = 1;
    [SerializeField] private float tickInterval = 0.4f;

    [Header("Arc Audio")]
    [Tooltip("Plays as the boss starts drawing the arc (welder crackle).")]
    [SerializeField] private AudioClip drawSound;
    [Tooltip("Plays when the arc bursts into flames.")]
    [SerializeField] private AudioClip igniteSound;
    [Tooltip("Loop while the arc burns.")]
    [SerializeField] private AudioClip burnLoopSound;
    [Tooltip("Plays when the fire goes out.")]
    [SerializeField] private AudioClip extinguishSound;

    protected override void Awake()
    {
        base.Awake();
        if (arcPrefab != null && arcPrefab.scene.IsValid())
            Debug.LogWarning($"ArcAttack on '{name}': Arc Prefab is an object in the scene. Assign the prefab asset from the Project window instead.", this);
    }

    protected override IEnumerable<string> MissingPrefabs()
    {
        if (arcPrefab == null) yield return "Arc Prefab";
    }

    private HazardArea ArcArea(Vector2 center, bool flipped)
    {
        Vector2 origin = center + new Vector2(flipped ? -originOffset.x : originOffset.x, originOffset.y);
        return HazardArea.Arc(origin, Vector2.down, radius);
    }

    protected override bool PlayerInRange() => PlayerTouches(ArcArea(Boss.Center, Boss.SpriteFlipped));

    public override IEnumerator Execute()
    {
        Boss.Stop();
        Boss.FacePlayer();

        bool flipped = Boss.SpriteFlipped;
        HazardArea arc = ArcArea(Boss.Center, flipped);
        Vector2 origin = arc.origin;

        Boss.PlayAnim(animationTrigger);
        float start = Time.time;
        Boss.PlaySfx(drawSound);
        GameObject fx = SpawnEffect(arcPrefab, origin, 0f);
        if (flipped)
        {
            Vector3 s = fx.transform.localScale;
            fx.transform.localScale = new Vector3(-s.x, s.y, s.z);
        }

        StartCoroutine(BurnThenExtinguish(fx, arc, start));   // burns on its own

        yield return WaitUntilElapsed(start, fireStartTime);
        yield return new WaitForSeconds(recoveryTime);
    }

    private IEnumerator BurnThenExtinguish(GameObject fx, HazardArea arc, float start)
    {
        yield return WaitUntilElapsed(start, fireStartTime);
        FireZone zone = SpawnFire(arc, fireDamage, tickInterval, fireDuration, null, true);
        Boss.PlaySfx(igniteSound);
        SfxPlayer.StartLoop(burnLoopSound, zone.transform, Boss.AudioOutput);   // dies with the fire

        yield return WaitUntilElapsed(start, fireStartTime + fireDuration);
        if (fx == null) yield break;
        Boss.PlaySfx(extinguishSound);

        Animator anim = fx.GetComponentInChildren<Animator>();
        if (anim != null && HasTrigger(anim, extinguishTrigger))
        {
            anim.SetTrigger(extinguishTrigger);
            Destroy(fx, extinguishTime);
        }
        else
        {
            Destroy(fx);
        }
    }

    private static bool HasTrigger(Animator anim, string trigger)
    {
        foreach (AnimatorControllerParameter p in anim.parameters)
            if (p.type == AnimatorControllerParameterType.Trigger && p.name == trigger) return true;
        return false;
    }

    protected override void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        ArcArea(GizmoCenter, false).DrawGizmo();
    }
}
