using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class WrenchProjectile : MonoBehaviour
{
    private float damage;
    private float speed;
    private float maxDistance;
    private float rotationSpeed;
    private Vector2 direction;
    private float travelledDistance;

    private System.Action onProjectileDestroyed;

    private LayerMask enemyLayers;
    private HashSet<GameObject> damagedEnemies = new();

    public void Initialize(
        Vector2 throwDirection,
        int projectileDamage,
        float projectileSpeed,
        float travelDistance,
        float spinSpeed,
        LayerMask targetLayers,
        System.Action onDestroyed)
    {
        direction = throwDirection.normalized;
        damage = projectileDamage;
        speed = projectileSpeed;
        maxDistance = travelDistance;
        rotationSpeed = spinSpeed;
        enemyLayers = targetLayers;
        onProjectileDestroyed = onDestroyed;

        // Face the throw direction.
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void Update()
    {
        float movement = speed * Time.deltaTime;

        transform.position += (Vector3)(direction * movement);
        travelledDistance += movement;

        transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);

        if (travelledDistance >= maxDistance)
        {
            DestroyProjectile();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (((1 << other.gameObject.layer) & enemyLayers.value) == 0)
            return;

        // Find the enemy's damageable component.
        IDamageable target = other.GetComponentInParent<IDamageable>();

        if (target == null)
            return;

        GameObject enemyObject = other.transform.root.gameObject;

        if (damagedEnemies.Contains(enemyObject))
            return;

        damagedEnemies.Add(enemyObject);

        target.TakeDamage(Mathf.RoundToInt(damage));
    }

    private void DestroyProjectile()
    {
        onProjectileDestroyed?.Invoke();
        Destroy(gameObject);
    }
}
