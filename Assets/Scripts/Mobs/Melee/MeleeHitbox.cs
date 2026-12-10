using System.Collections.Generic;
using UnityEngine;

// Trigger hitbox for melee attacks. Hits each target once per activation.
[RequireComponent(typeof(Collider2D))]
public class MeleeHitbox : MonoBehaviour
{
    [Tooltip("Layers the swing can hit. Set to player layer")]
    [SerializeField] private LayerMask hitMask = ~0;

    private int damage;
    private Transform owner;
    private readonly HashSet<IDamageable> hitThisSwing = new HashSet<IDamageable>(); // targets already hit this swing

    /// <summary>Fired each time the swing damages a target.</summary>
    public event System.Action<IDamageable> Hit;

    public void Init(int swingDamage, Transform swingOwner)
    {
        damage = swingDamage;
        owner = swingOwner;
    }

    /// <summary>Same as Init, but also sets which layers can be hit.</summary>
    public void Init(int swingDamage, Transform swingOwner, LayerMask mask)
    {
        Init(swingDamage, swingOwner);
        hitMask = mask;
    }

    private void Awake()
    {
        GetComponent<Collider2D>().isTrigger = true;
    }

    private void OnEnable()
    {
        hitThisSwing.Clear();
    }

    private void OnTriggerEnter2D(Collider2D other) => TryHit(other);
    private void OnTriggerStay2D(Collider2D other) => TryHit(other);

    private void TryHit(Collider2D other)
    {
        if ((hitMask.value & (1 << other.gameObject.layer)) == 0) return;
        if (owner != null && other.transform.root == owner.root) return;

        IDamageable target = other.GetComponentInParent<IDamageable>();
        if (target != null && hitThisSwing.Add(target))
        {
            target.TakeDamage(damage);
            Hit?.Invoke(target);
        }
    }
}
