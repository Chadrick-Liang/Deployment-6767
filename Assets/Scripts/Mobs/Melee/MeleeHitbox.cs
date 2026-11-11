using System.Collections.Generic;
using UnityEngine;

// For the arm swing
[RequireComponent(typeof(Collider2D))]
public class MeleeHitbox : MonoBehaviour
{
    [Tooltip("Layers the swing can hit. Set to player layer")]
    [SerializeField] private LayerMask hitMask = ~0;

    private int damage;
    private Transform owner;
    private readonly HashSet<IDamageable> hitThisSwing = new HashSet<IDamageable>(); // to track if the swing is hitting once

    public void Init(int swingDamage, Transform swingOwner)
    {
        damage = swingDamage;
        owner = swingOwner;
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
            target.TakeDamage(damage);
    }
}
