using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Tracking laser (Director): a warning line follows the player while he charges, then the laser fires and keeps
/// slowly turning after the player, damaging every tick. Outrun its turn speed to dodge it.
/// Animator bools: "LaserCharging" during the warning, "Laser" while firing (each stays true until that part ends).
/// </summary>
public class DirectorLaserAttack : BossAttack
{
    [Header("Laser")]
    [Tooltip("Where the laser comes out (eye / cannon). Empty = the boss' centre.")]
    [SerializeField] private Transform laserOrigin;
    [SerializeField, Min(0f)] private float chargeTime = 1.2f;
    [SerializeField, Min(0.1f)] private float beamDuration = 3f;
    [Tooltip("Width of the damage strip (its length is the laser sprite's length in front of its pivot).")]
    [SerializeField, Min(0.1f)] private float beamWidth = 0.8f;
    [SerializeField, Min(0)] private int damagePerTick = 1;
    [SerializeField, Min(0.05f)] private float tickInterval = 0.25f;
    [Tooltip("Degrees per second the warning line turns to follow the player.")]
    [SerializeField] private float chargeTurnSpeed = 180f;
    [Tooltip("Degrees per second the laser turns to follow the player while firing.")]
    [SerializeField] private float beamTurnSpeed = 35f;
    [SerializeField] private Color telegraphColor = new Color(1f, 0.2f, 0.2f, 0.5f);
    [SerializeField, Min(0f)] private float recoveryTime = 0.6f;

    [Header("Visuals")]
    [Tooltip("Looped at the origin while charging.")]
    [SerializeField] private Sprite[] chargeFrames;
    [SerializeField, Min(0.05f)] private float chargeVisualSize = 2f;
    [Tooltip("Laser frames (pointing right), shown at their imported size with the pivot on Laser Origin. Required.")]
    [SerializeField] private Sprite[] beamFrames;
    [SerializeField] private float fps = 16f;
    [Tooltip("The charge and laser are drawn at full brightness (readable in the dark phase 3 room).")]
    [SerializeField] private bool drawUnlit = true;
    [Tooltip("Red light at the laser's origin while charging / firing (0 = none).")]
    [SerializeField, Min(0f)] private float originLightIntensity = 1.5f;
    [SerializeField, Min(0f)] private float originLightRadius = 3.5f;
    [SerializeField] private Color originLightColor = new Color(1f, 0.2f, 0.25f, 1f);

    [Header("Animation / Audio")]
    [SerializeField] private string chargingBool = "LaserCharging";
    [SerializeField] private string firingBool = "Laser";
    [SerializeField] private AudioClip chargeSound;
    [SerializeField] private AudioClip fireSound;
    [SerializeField] private AudioClip beamLoopSound;

    private SpriteRenderer bossSprite;
    private ShapeTelegraph line;
    private SpriteFx charge, laser;
    private AudioSource loop;
    private Light2D originLight;

    private Vector2 Origin => laserOrigin != null ? (Vector2)laserOrigin.position : Boss.Center;

    // How far the laser art reaches in front of its pivot.
    private float BeamLength => beamFrames[0].bounds.max.x;

    protected override void Reset()
    {
        base.Reset();
        cooldown = 5f;
    }

    protected override void Awake()
    {
        base.Awake();
        bossSprite = GetComponentInChildren<SpriteRenderer>();
    }

    public override IEnumerator Execute()
    {
        // 1. Charge: the warning line follows the player.
        Vector2 dir = (PlayerPos - Origin).normalized;
        Boss.SetAnimBool(chargingBool, true);
        Boss.PlaySfx(chargeSound);
        line = ShapeTelegraph.For(HazardArea.Box(Origin, dir, BeamLength, beamWidth), telegraphColor);
        charge = Spawn(chargeFrames, Origin, 0f, Vector2.one * chargeVisualSize);

        float t = 0f;
        while (t < chargeTime)
        {
            t += Time.deltaTime;
            dir = Follow(dir, chargeTurnSpeed);
            line.Place(Origin, dir);
            line.SetProgress(t / chargeTime);
            if (charge != null) charge.transform.position = Origin;
            SetOriginLight(Mathf.Lerp(0.3f, 1f, t / chargeTime) * (0.85f + 0.15f * Random.value));
            yield return null;
        }
        StopCharge();
        Boss.SetAnimBool(chargingBool, false);

        // 2. Fire: the laser keeps turning after the player.
        Boss.SetAnimBool(firingBool, true);
        Boss.PlaySfx(fireSound);
        loop = Boss.StartLoopSfx(beamLoopSound);
        laser = Spawn(beamFrames, Origin, 0f, beamFrames[0].bounds.size);   // imported size

        float tick = 0f;
        t = 0f;
        while (t < beamDuration)
        {
            t += Time.deltaTime;
            dir = Follow(dir, beamTurnSpeed);
            PlaceLaser(Origin, dir);
            SetOriginLight(0.9f + 0.2f * Random.value);

            tick -= Time.deltaTime;
            if (tick <= 0f)
            {
                tick += tickInterval;
                HazardArea.Box(Origin, dir, BeamLength, beamWidth)
                          .DealDamage(Boss.DamageLayers, damagePerTick, new HashSet<IDamageable>(), NotifyHit);
            }
            yield return null;
        }
        StopLaser(0.15f);
        SetOriginLight(0f);
        Boss.SetAnimBool(firingBool, false);

        yield return new WaitForSeconds(recoveryTime);
    }

    private Vector2 Follow(Vector2 dir, float turnSpeed)
    {
        Vector2 to = PlayerPos - Origin;
        float a = Mathf.MoveTowardsAngle(Angle(dir), Angle(to), turnSpeed * Time.deltaTime) * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
    }

    private static float Angle(Vector2 v) => Mathf.Atan2(v.y, v.x) * Mathf.Rad2Deg;

    // The sprite's pivot sits on the origin and the laser turns around it.
    private void PlaceLaser(Vector2 origin, Vector2 dir)
    {
        if (laser == null) return;
        laser.transform.SetPositionAndRotation(origin, Quaternion.Euler(0f, 0f, Angle(dir)));
    }

    // 'size' = world size of one frame. Drawn just above the boss.
    private SpriteFx Spawn(Sprite[] frames, Vector2 pos, float angle, Vector2 size)
    {
        if (frames == null || frames.Length == 0) return null;
        Vector2 frame = frames[0].bounds.size;
        SpriteFx fx = SpriteFx.Spawn(frames, pos, angle, new Vector2(size.x / frame.x, size.y / frame.y), fps, true, 0f,
                                     bossSprite.sortingLayerName, bossSprite.sortingOrder + 5);
        if (fx != null && drawUnlit) DirectorFx.MakeUnlit(fx.Renderer);
        return fx;
    }

    // 0..1 of Origin Light Intensity (0 switches it off).
    private void SetOriginLight(float level)
    {
        if (originLightIntensity <= 0f) return;
        if (originLight == null)
        {
            if (level <= 0f) return;
            originLight = DirectorFx.MakeLight(null, Origin, originLightColor, 0f, originLightRadius);
            originLight.gameObject.name = "DirectorLaserLight";
        }
        originLight.transform.position = Origin;
        originLight.enabled = level > 0.001f;
        originLight.intensity = originLightIntensity * level;
    }

    private void OnDestroy()
    {
        if (originLight != null) Destroy(originLight.gameObject);
    }

    private void StopCharge()
    {
        if (line != null) line.Close();
        line = null;
        if (charge != null) charge.Stop();
        charge = null;
    }

    private void StopLaser(float fade)
    {
        if (laser != null) laser.Stop(fade);
        laser = null;
        Boss.StopLoopSfx(ref loop);
    }

    public override void Cancel()
    {
        base.Cancel();
        StopCharge();
        StopLaser(0f);
        SetOriginLight(0f);
        Boss.SetAnimBool(chargingBool, false);
        Boss.SetAnimBool(firingBool, false);
    }
}
