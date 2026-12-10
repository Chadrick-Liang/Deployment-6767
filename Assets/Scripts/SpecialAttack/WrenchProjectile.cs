using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class WrenchProjectile : MonoBehaviour
{
    // Slowest the wrench gets at the far end of its throw, as a fraction of its speed.
    private const float MinTurnSpeedFraction = 0.3f;
    // Return flight that takes longer than this snaps back to the player (stuck, teleported, etc.).
    private const float MaxReturnTime = 4f;

    private float damage;
    private float speed;
    private float maxDistance;
    private float rotationSpeed;
    private Vector2 direction;
    private float travelledDistance;

    // Boomerang. No return target = the old behaviour (vanish at max distance).
    private Transform returnTarget;
    private float returnSpeedMultiplier = 1f;
    private bool hitsOnReturn = true;
    private float catchDistance = 0.4f;
    private bool returning;
    private float returnTimer;
    private float currentSpeed;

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
        System.Action onDestroyed,
        Transform boomerangTarget = null,
        float boomerangReturnSpeedMultiplier = 1f,
        bool boomerangHitsOnReturn = true,
        float boomerangCatchDistance = 0.4f)
    {
        direction = throwDirection.normalized;
        damage = projectileDamage;
        speed = projectileSpeed;
        maxDistance = travelDistance;
        rotationSpeed = spinSpeed;
        enemyLayers = targetLayers;
        onProjectileDestroyed = onDestroyed;

        returnTarget = boomerangTarget;
        returnSpeedMultiplier = Mathf.Max(0.1f, boomerangReturnSpeedMultiplier);
        hitsOnReturn = boomerangHitsOnReturn;
        catchDistance = Mathf.Max(0.05f, boomerangCatchDistance);

        // Face the throw direction.
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.Euler(0f, 0f, angle);
    }

    private void Update()
    {
        transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime);

        if (returning)
            UpdateReturn();
        else
            UpdateOutward();
    }

    private void UpdateOutward()
    {
        float movement;

        if (returnTarget != null)
        {
            // Ease out: full speed at the start, slowing towards the turn-around point.
            float t = Mathf.Clamp01(travelledDistance / maxDistance);
            currentSpeed = speed * Mathf.Lerp(1f, MinTurnSpeedFraction, t * t);
            movement = currentSpeed * Time.deltaTime;
        }
        else
        {
            movement = speed * Time.deltaTime;
        }

        transform.position += (Vector3)(direction * movement);
        travelledDistance += movement;

        if (travelledDistance < maxDistance)
            return;

        if (returnTarget == null)
        {
            DestroyProjectile();
            return;
        }

        returning = true;
        returnTimer = 0f;

        // Enemies hit on the way out can be hit again on the way back.
        if (hitsOnReturn)
            damagedEnemies.Clear();
    }

    private void UpdateReturn()
    {
        // Player died / weapon swapped / scene unloading: just go away.
        if (returnTarget == null)
        {
            DestroyProjectile();
            return;
        }

        returnTimer += Time.deltaTime;

        Vector2 toTarget = (Vector2)returnTarget.position - (Vector2)transform.position;
        float distance = toTarget.magnitude;

        if (distance <= catchDistance || returnTimer >= MaxReturnTime)
        {
            DestroyProjectile();
            return;
        }

        // Speed back up from the turn-around speed to the full return speed.
        float targetSpeed = speed * returnSpeedMultiplier;
        currentSpeed = Mathf.MoveTowards(currentSpeed, targetSpeed, targetSpeed * 3f * Time.deltaTime);

        float movement = Mathf.Min(currentSpeed * Time.deltaTime, distance);
        transform.position += (Vector3)(toTarget / distance * movement);

        // Close enough this frame counts as caught (avoids orbiting at high speed).
        if (distance - movement <= catchDistance)
            DestroyProjectile();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (returning && !hitsOnReturn)
            return;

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
        System.Action callback = onProjectileDestroyed;
        onProjectileDestroyed = null;   // only report once
        callback?.Invoke();
        Destroy(gameObject);
    }
}
