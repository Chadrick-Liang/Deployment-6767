using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// Heat explosion around the boss, rising from its feet. Damage lands at Hit Time.
public class HeatBurstAttack : WelderAttack
{
    [Header("Prefab")]
    [Tooltip("REQUIRED. Pivot at the bottom of the explosion.")]
    [SerializeField] private GameObject burstPrefab;
    [Tooltip("0 = prefab removes itself.")]
    [SerializeField, Min(0f)] private float burstPrefabLifetime = 1.8f;

    [Header("Boss Animation")]
    [SerializeField] private string animationTrigger = "HeatBurst";

    [Header("Timing")]
    [SerializeField, Min(0f)] private float hitTime = 1f;
    [SerializeField, Min(0f)] private float recoveryTime = 0.7f;

    [Header("Burst")]
    [SerializeField] private float radius = 3f;
    [SerializeField] private int damage = 2;

    [Header("Heat Burst Audio")]
    [Tooltip("One clip for the whole attack, played as the heat starts building. The blast lands at Hit Time; the sound is cut when the attack ends (Hit Time + Recovery Time).")]
    [SerializeField] private AudioClip burstSound;
    [Tooltip("Seconds after the attack starts before the burst sound plays. It still stops when the attack ends.")]
    [SerializeField, Min(0f)] private float burstSoundDelay = 0f;

    protected override void Awake()
    {
        base.Awake();
        if (burstPrefab != null && burstPrefab.scene.IsValid())
            Debug.LogWarning($"HeatBurstAttack on '{name}': Burst Prefab is an object in the scene. Assign the prefab asset from the Project window instead.", this);
    }

    protected override IEnumerable<string> MissingPrefabs()
    {
        if (burstPrefab == null) yield return "Burst Prefab";
    }

    private HazardArea BurstArea(Vector2 feet) => HazardArea.Circle(feet + Vector2.up * radius, radius);

    protected override bool PlayerInRange() => PlayerTouches(BurstArea(Boss.Position));

    public override IEnumerator Execute()
    {
        Boss.Stop();
        Vector2 feet = Boss.Position;
        HazardArea area = BurstArea(feet);

        Boss.PlayAnim(animationTrigger);
        float start = Time.time;
        SpawnEffect(burstPrefab, feet, burstPrefabLifetime);
        StartCoroutine(PlayBurstSoundDelayed(hitTime + recoveryTime));

        yield return WaitUntilElapsed(start, hitTime);
        DealDamage(area, damage);

        yield return new WaitForSeconds(recoveryTime);
    }

    // Runs on this attack, so Cancel() can stop it before the sound plays.
    private IEnumerator PlayBurstSoundDelayed(float attackDuration)
    {
        if (burstSoundDelay > 0f)
            yield return new WaitForSeconds(burstSoundDelay);

        float remaining = attackDuration - burstSoundDelay;
        if (remaining > 0f)
            Boss.PlaySfxFor(burstSound, remaining);
    }

    protected override void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Vector2 feet = transform.position;
        Gizmos.DrawWireSphere(feet + Vector2.up * radius, radius);
    }
}
