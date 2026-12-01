using System.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Extra visuals for the welder's laser (LineBurnAttack calls Play): a white-hot flare light at the eye
/// that builds up while charging and spikes when the beam fires, plus welding sparks.
/// No sounds of its own: LineBurnAttack's Laser Sound covers the whole attack.
/// </summary>
public class WelderLaserFx : MonoBehaviour
{
    [Header("References (children of the boss)")]
    [SerializeField] private Light2D flareLight;
    [SerializeField] private ParticleSystem sparks;

    [Header("Flare")]
    [SerializeField] private Color flareColor = new Color(1f, 0.85f, 0.6f);
    [SerializeField] private float chargeIntensity = 2.5f;
    [SerializeField] private float fireIntensity = 6f;
    [Range(0f, 1f)] [SerializeField] private float flicker = 0.35f;
    [SerializeField, Min(0.01f)] private float fadeOutTime = 0.35f;

    [Header("Sparks")]
    [SerializeField] private float chargeSparkRate = 60f;
    [SerializeField] private int fireSparkBurst = 45;

    private BossController boss;
    private Coroutine run;

    public ParticleSystem Sparks => sparks;

    private void Awake()
    {
        boss = GetComponent<BossController>();
        if (flareLight != null)
        {
            flareLight.color = flareColor;
            flareLight.intensity = 0f;
        }
    }

    /// <summary>Starts the flare and sparks at the eye. chargeTime = until the beam fires, beamTime = how long it stays out.</summary>
    public void Play(Vector2 eye, float chargeTime, float beamTime)
    {
        if (run != null) StopCoroutine(run);
        run = StartCoroutine(Run(eye, chargeTime, beamTime));
    }

    private IEnumerator Run(Vector2 eye, float chargeTime, float beamTime)
    {
        if (flareLight != null) flareLight.transform.position = eye;
        if (sparks != null)
        {
            sparks.transform.position = eye;
            var em = sparks.emission;
            em.rateOverTime = chargeSparkRate;
            sparks.Play();
        }

        for (float t = 0f; t < chargeTime; t += Time.deltaTime)
        {
            float k = t / Mathf.Max(0.01f, chargeTime);
            SetFlare(chargeIntensity * k * k);
            yield return null;
        }

        CameraShaker.Shake(0.3f);
        if (sparks != null)
        {
            sparks.Emit(fireSparkBurst);
            var em = sparks.emission;
            em.rateOverTime = chargeSparkRate * 0.5f;
        }

        for (float t = 0f; t < beamTime; t += Time.deltaTime)
        {
            SetFlare(fireIntensity * (1f - 0.35f * t / Mathf.Max(0.01f, beamTime)));
            yield return null;
        }

        if (sparks != null) sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        float from = flareLight != null ? flareLight.intensity : 0f;
        for (float t = 0f; t < fadeOutTime; t += Time.deltaTime)
        {
            if (flareLight != null) flareLight.intensity = Mathf.Lerp(from, 0f, t / fadeOutTime);
            yield return null;
        }
        if (flareLight != null) flareLight.intensity = 0f;
        run = null;
    }

    private void SetFlare(float intensity)
    {
        if (flareLight == null) return;
        float n = Mathf.PerlinNoise(Time.time * 18f, 0.37f);
        flareLight.intensity = intensity * (1f - flicker + flicker * 2f * n);
    }

    private void Update()
    {
        if (run != null && boss != null && boss.IsDead) Kill();
    }

    private void OnDisable() => Kill();

    private void Kill()
    {
        if (run != null) { StopCoroutine(run); run = null; }
        if (sparks != null) sparks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        if (flareLight != null) flareLight.intensity = 0f;
    }
}
