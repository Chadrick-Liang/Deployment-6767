using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Director missile: flies on a curve from its launch point to a target spot, then blows up with an Explosion prefab.
/// A circle marks where it will land and fills up as it gets closer. The missile artwork should point right.
/// Spawned and launched by DirectorMissileAttack; the prefab only needs a SpriteRenderer and this script.
/// </summary>
public class DirectorMissile : MonoBehaviour
{
    private Vector2 start, bend, target;
    private float flightTime, age;
    private Explosion explosionPrefab;
    private int damage;
    private float explosionSize;
    private Telegraph marker;
    private AudioSource loop;
    private bool launched;

    /// <summary>
    /// launchDirection / launchDistance shape the curve: it heads out that way first, then turns down onto the target.
    /// </summary>
    public void Launch(Vector2 launchDirection, float launchDistance, Vector2 targetPos, float time,
                       Explosion explosion, int explosionDamage, float size, Color markerColor,
                       AudioClip flightLoop, AudioMixerGroup output)
    {
        start = transform.position;
        bend = start + launchDirection.normalized * launchDistance;
        target = targetPos;
        flightTime = Mathf.Max(0.05f, time);
        explosionPrefab = explosion;
        damage = explosionDamage;
        explosionSize = size;

        marker = Telegraph.Spawn(target, explosion.WorldRadiusAtSize(size), markerColor);
        loop = SfxPlayer.StartLoop(flightLoop, transform, output);
        launched = true;
        Place(0f);
    }

    private void Update()
    {
        if (!launched) return;

        age += Time.deltaTime;
        float k = Mathf.Clamp01(age / flightTime);
        Place(k);
        marker.SetProgress(k);

        if (k >= 1f) Explode();
    }

    // Point and heading along the curve start -> bend -> target.
    private void Place(float k)
    {
        float u = 1f - k;
        transform.position = u * u * start + 2f * u * k * bend + k * k * target;
        Vector2 heading = 2f * u * (bend - start) + 2f * k * (target - bend);
        if (heading.sqrMagnitude > 0.0001f) transform.right = heading;
    }

    private void Explode()
    {
        launched = false;
        Explosion.Spawn(explosionPrefab, target, damage, explosionSize);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (marker != null) marker.Close();
        SfxPlayer.StopLoop(ref loop);
    }
}
