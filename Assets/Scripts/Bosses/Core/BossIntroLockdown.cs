using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// "Lockdown" boss entrance (about the same length as the welder's). The boss is hidden until the player walks in. Then:
///   1. the room plunges into darkness at once (room lights, nearby door lights and the map's global lights;
///      the player keeps its own light so it stays visible),
///   2. a long pause in the dark,
///   3. only the reactor core sputters to life: a sharp white-hot point with a halo,
///   4. light spreads out from the core and fills the room while the room lights fade up in the alarm colour;
///      the boss is revealed as the light reaches it,
///   5. the boss name appears and the fight starts.
/// The player can move during the intro but can't shoot (optional). Needs BossArenaAlarm (set its Fade Time to
/// match Fill Time); ReactorCoreFx is optional.
/// </summary>
public class BossIntroLockdown : MonoBehaviour, IBossIntro
{
    [Header("Timing")]
    [Tooltip("Pause in darkness before the core starts.")]
    [SerializeField, Min(0f)] private float blackoutHoldTime = 2.5f;
    [Tooltip("The core sputters on over this long.")]
    [SerializeField, Min(0.1f)] private float coreIgniteTime = 1.4f;
    [Tooltip("Pause with only the core glowing.")]
    [SerializeField, Min(0f)] private float corePauseTime = 0.6f;
    [Tooltip("Light spreads from the core to fill the room over this long (match BossArenaAlarm's Fade Time).")]
    [SerializeField, Min(0.1f)] private float fillTime = 2.8f;

    [Header("Fill light")]
    [Tooltip("Point light on the boss that grows from the core outwards.")]
    [SerializeField] private Light2D fillLight;
    [SerializeField] private float fillRadius = 14f;
    [SerializeField] private float fillIntensity = 1.3f;

    [Header("Boss name")]
    [Tooltip("Object with the boss' name text (starts disabled). Switched on when the room is lit, off after Name Show Time.")]
    [SerializeField] private GameObject nameText;
    [SerializeField, Min(0f)] private float nameShowTime = 3f;
    [Tooltip("The fight starts this long after the room is fully lit.")]
    [SerializeField, Min(0f)] private float fightStartDelay = 0.8f;

    [Header("Player")]
    [Tooltip("The player can still move, but can't shoot until the fight starts.")]
    [SerializeField] private bool blockShooting = true;

    [Header("Intro Audio")]
    [Tooltip("The power cutting out. Cut when the core starts.")]
    [SerializeField] private AudioClip powerDownSound;
    [Tooltip("The reactor core igniting. Cut when the light starts filling the room. (The lights-on sound is the Alarm Sound on BossArenaAlarm.)")]
    [SerializeField] private AudioClip coreOnSound;

    private BossController boss;
    private ReactorCoreFx core;
    private WeaponShoot blockedWeapon;
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<Behaviour> darkenedLights = new List<Behaviour>();
    private bool hidden;

    private void Awake()
    {
        boss = GetComponent<BossController>();
        core = GetComponent<ReactorCoreFx>();
        if (nameText != null) nameText.SetActive(false);
        if (fillLight != null) fillLight.intensity = 0f;
    }

    // Hidden (and core off) until the player arrives.
    private void Start()
    {
        if (core != null) { core.SetCoreLevel(0f); core.SetCoreSpriteLevel(0f); }
        Hide();
    }

    private void OnDisable()
    {
        UnblockShooting();
        RestoreLights();
    }

    public IEnumerator Play(BossController b)
    {
        boss = b;
        Hide();
        boss.FacePlayer();
        if (blockShooting) BlockShooting();

        // 1. Darkness, instantly.
        BossArenaAlarm alarm = GetComponent<BossArenaAlarm>();
        if (alarm != null) alarm.BlackoutNow();
        DarkenDoorLights();
        boss.PlaySfxFor(powerDownSound, blackoutHoldTime);

        // 2. Hold in the dark.
        yield return new WaitForSeconds(blackoutHoldTime);

        // 3. Only the core sputters to life (the body stays hidden).
        boss.PlaySfxFor(coreOnSound, coreIgniteTime + corePauseTime);
        for (float t = 0f; t < coreIgniteTime; t += Time.deltaTime)
        {
            float k = t / coreIgniteTime;
            float level = k < 0.55f
                ? (Random.value < 0.45f ? Random.Range(0.3f, 0.8f) : 0f)   // sputtering
                : Mathf.Lerp(0.7f, 1f, (k - 0.55f) / 0.45f);               // catches and holds
            if (core != null) core.SetCoreSpriteLevel(level);
            yield return null;
        }
        if (core != null) core.SetCoreSpriteLevel(1f);
        yield return new WaitForSeconds(corePauseTime);

        // 4. Light spreads from the core and fills the room; the room lights fade up in the alarm colour.
        Show();
        if (alarm != null) alarm.Begin();
        RestoreLights();
        Vector3 corePos = fillLight != null ? fillLight.transform.position : transform.position;
        for (float t = 0f; t < fillTime; t += Time.deltaTime)
        {
            float k = t / fillTime;
            float ease = k * k * (3f - 2f * k);
            if (fillLight != null)
            {
                fillLight.transform.position = corePos;
                fillLight.pointLightOuterRadius = Mathf.Lerp(0.4f, fillRadius, ease);
                fillLight.intensity = fillIntensity * Mathf.Sin(k * Mathf.PI);   // swells, then hands over to the room lights
            }
            if (core != null) { core.SetCoreLevel(Mathf.Clamp01(k * 2f)); core.SetCoreSpriteLevel(1f - ease); }
            yield return null;
        }
        if (fillLight != null) fillLight.intensity = 0f;
        if (core != null) { core.SetCoreLevel(1f); core.SetCoreSpriteLevel(0f); }
        boss.SetBodyColliders(true);

        // 5. Name, then the fight.
        if (nameText != null) StartCoroutine(ShowName());
        yield return new WaitForSeconds(fightStartDelay);
        UnblockShooting();
    }

    private void Hide()
    {
        if (hidden || boss == null) return;
        hidden = true;
        hiddenRenderers.Clear();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if ((core != null && core.IsCoreRenderer(r)) || r is ParticleSystemRenderer || !r.enabled) continue;
            r.enabled = false;
            hiddenRenderers.Add(r);
        }
        boss.SetBodyColliders(false);
        boss.Invulnerable = true;
    }

    private void Show()
    {
        foreach (Renderer r in hiddenRenderers) if (r != null) r.enabled = true;
        hiddenRenderers.Clear();
        hidden = false;
    }

    // Door lights (in and around the room) aren't part of the alarm, so switch them off here.
    private void DarkenDoorLights()
    {
        darkenedLights.Clear();
        Bounds area = new Bounds(transform.position, Vector3.one * 20f);
        RoomEncounter encounter = transform.parent != null ? transform.parent.GetComponentInChildren<RoomEncounter>(true) : null;
        BoxCollider2D box = encounter != null ? encounter.GetComponent<BoxCollider2D>() : null;
        if (box != null) { area = box.bounds; area.Expand(new Vector3(3f, 3f, 100f)); }
        foreach (DoorStateLight door in FindObjectsByType<DoorStateLight>(FindObjectsSortMode.None))
        {
            if (!area.Contains(new Vector3(door.transform.position.x, door.transform.position.y, area.center.z))) continue;
            foreach (Light2D l in door.GetComponentsInChildren<Light2D>())
                if (l.enabled) { l.enabled = false; darkenedLights.Add(l); }
        }
    }

    private void RestoreLights()
    {
        foreach (Behaviour l in darkenedLights) if (l != null) l.enabled = true;
        darkenedLights.Clear();
    }

    private IEnumerator ShowName()
    {
        nameText.SetActive(true);
        yield return new WaitForSeconds(nameShowTime);
        if (nameText != null) nameText.SetActive(false);
    }

    private void BlockShooting()
    {
        if (boss == null || boss.Player == null) return;
        WeaponShoot w = boss.Player.GetComponentInChildren<WeaponShoot>();
        if (w != null && w.enabled) { w.enabled = false; blockedWeapon = w; }
    }

    private void UnblockShooting()
    {
        if (blockedWeapon != null) blockedWeapon.enabled = true;
        blockedWeapon = null;
    }
}
