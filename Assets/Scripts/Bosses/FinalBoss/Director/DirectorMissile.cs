using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Director missile: flies on a curve from its launch point to a target spot, then blows up with an Explosion prefab.
/// A circle marks where it will land and fills up as it gets closer. The missile artwork should point right.
/// Spawned and launched by DirectorMissileAttack; the prefab only needs a SpriteRenderer and this script.
/// MakeBright() turns it into a light source for the dark phase 3 room: drawn unlit with a glow, carrying a light,
/// and its explosion flashes light too.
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
    private bool bright;
    private Color flashColor;
    private float flashIntensity, flashRadius;

    /// <summary>Called with where it blew up and the blast radius (e.g. to knock out wall lights).</summary>
    public event Action<Vector2, float> Exploded;

    /// <summary>
    /// Makes the missile glow at full brightness whatever the lighting and carry a light that shows the floor and
    /// other attacks around it. Its explosion is also drawn unlit and flashes a bigger light.
    /// </summary>
    public void MakeBright(Color glowColor, float glowSize, Color lightColor, float lightIntensity, float lightRadius,
                           float explosionLightIntensity, float explosionLightRadius)
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null)
        {
            DirectorFx.MakeUnlit(sr);
            if (glowColor.a > 0.001f) DirectorFx.MakeGlow(sr, glowColor, glowSize);
        }
        if (lightIntensity > 0f) DirectorFx.MakeLight(transform, transform.position, lightColor, lightIntensity, lightRadius);
        bright = true;
        flashColor = lightColor;
        flashIntensity = explosionLightIntensity;
        flashRadius = explosionLightRadius;
    }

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
        Explosion e = Explosion.Spawn(explosionPrefab, target, damage, explosionSize);
        if (bright)
        {
            foreach (SpriteRenderer sr in e.GetComponentsInChildren<SpriteRenderer>()) DirectorFx.MakeUnlit(sr);
            if (flashIntensity > 0f) LightFlash.Spawn(target, flashColor, flashIntensity, flashRadius, 0.6f);
        }
        Exploded?.Invoke(target, e.WorldRadius);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (marker != null) marker.Close();
        SfxPlayer.StopLoop(ref loop);
    }
}
