using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Boss entrance: the boss stays hidden while the alarm goes off and stomps rumble from below, a glowing
/// ring is welded into the floor (two mirrored copies of the arc "draw" animation), the floor plate drops away,
/// and the boss rises out of the hole. Then a name card appears and the fight starts.
/// The boss ends up standing at its spawn point (the hole sits just behind its feet).
/// Put it on the boss next to BossController; BossController runs it before the first attack.
/// The player can move during the intro but can't shoot (optional).
/// </summary>
public class BossIntroEmerge : MonoBehaviour, IBossIntro
{
    [Header("Build-up (boss still hidden)")]
    [SerializeField, Min(0f)] private float buildUpTime = 2f;
    [SerializeField, Min(0.1f)] private float stompInterval = 0.65f;
    [Range(0f, 1f)] [SerializeField] private float stompShake = 0.3f;

    [Header("Ring cut")]
    [Tooltip("Prefab that plays the arc 'draw' animation (Boss2/ArcAttack). Two mirrored copies make the full ring.")]
    [SerializeField] private GameObject arcPrefab;
    [Tooltip("When the arc's cut line is complete in the ArcAttackSFX clip (before it turns into flames). The animation is frozen here.")]
    [SerializeField, Min(0.1f)] private float arcDrawTime = 1.17f;
    [Tooltip("Optional. Sprite shown on each half once it's cut (e.g. the brightest FX_ArcTelegraph frame).")]
    [SerializeField] private Sprite finishedRingSprite;
    [Tooltip("The arc artwork's circle at scale 1 (measured from FX_ArcTelegraph): horizontal radius to the middle of its line.")]
    [SerializeField, Min(0.1f)] private float arcArtRadius = 1.81f;
    [Tooltip("The arc artwork's circle at scale 1: vertical radius (centre to the bottom of the line).")]
    [SerializeField, Min(0.1f)] private float arcArtDepth = 1.92f;
    [Tooltip("Where the artwork's circle centre sits relative to the sprite pivot at scale 1. The art is drawn ~0.3 above " +
             "its pivot, so without this the two mirrored halves don't share a centre and the ring looks broken.")]
    [SerializeField] private Vector2 arcArtCentre = new Vector2(-0.018f, 0.30f);
    [Tooltip("How far each half reaches past the middle into the other half, so their tapered ends overlap at the sides with no gap.")]
    [SerializeField, Min(0f)] private float halfOverlap = 0.15f;
    [Tooltip("Ring size relative to the hole edge (1 = the cut line sits exactly on the hole's edge).")]
    [SerializeField, Range(0.8f, 1.3f)] private float ringFit = 1f;
    [Tooltip("Pause with the finished ring glowing before the floor drops.")]
    [SerializeField, Min(0f)] private float ringHoldTime = 0.4f;

    [Header("Hole")]
    [SerializeField] private float holeRadius = 1.8f;
    [Tooltip("Height / width of the hole, for the top-down view (the teleporter platform is about 0.43).")]
    [Range(0.2f, 1f)] [SerializeField] private float holeAspect = 0.45f;
    [Tooltip("How far the hole centre sits behind the boss' feet, as a fraction of the radius.")]
    [Range(0f, 1f)] [SerializeField] private float lipFraction = 0.45f;
    [SerializeField, Min(0.05f)] private float holeOpenTime = 0.6f;
    [Tooltip("Unlit sprite material (Sprite-Unlit-Default) for the hole and its hot rim.")]
    [SerializeField] private Material unlitMaterial;
    [SerializeField] private Color holeColor = new Color(0.02f, 0.015f, 0.015f, 0.97f);
    [SerializeField] private Color plateColor = new Color(0.32f, 0.34f, 0.4f, 1f);
    [SerializeField] private Color rimHotColor = new Color(1f, 0.55f, 0.15f, 1f);
    [SerializeField] private Color rimCoolColor = new Color(0.55f, 0.12f, 0.03f, 0.45f);
    [SerializeField, Min(0.1f)] private float rimCoolTime = 2.5f;
    [Tooltip("Orange light glowing up from the hole (child Light2D on the boss; a freeform oval like the teleporter glow).")]
    [SerializeField] private Light2D holeGlow;
    [SerializeField] private float holeGlowIntensity = 2.5f;
    [Tooltip("Seconds after the fight starts before the hole fades away. 0 = it stays.")]
    [SerializeField, Min(0f)] private float holeLingerTime = 4f;

    [Header("Rise")]
    [SerializeField, Min(0.1f)] private float riseTime = 1.4f;
    [Range(0f, 1f)] [SerializeField] private float riseShake = 0.25f;
    [Range(0f, 1f)] [SerializeField] private float landShake = 0.7f;
    [Tooltip("Optional. Sparks sprayed around the lip while rising and on landing (e.g. the boss' LaserSparks).")]
    [SerializeField] private ParticleSystem debrisParticles;
    [SerializeField] private int landingBurst = 70;

    [Header("Boss name")]
    [Tooltip("Object with the boss' name text (starts disabled). It's switched on after the landing and off again after Name Show Time.")]
    [SerializeField] private GameObject nameText;
    [SerializeField, Min(0f)] private float nameShowTime = 3f;
    [Tooltip("The fight starts this long after the name appears.")]
    [SerializeField, Min(0f)] private float fightStartDelay = 1.2f;

    [Header("Intro Audio")]
    [Tooltip("Heavy footsteps from below while the boss is hidden (plays every stomp, cut at the next one).")]
    [SerializeField] private AudioClip stompSound;
    [Tooltip("Welding the ring into the floor, played once as the cut starts and cut when the ring is complete (2 x Arc Draw Time).")]
    [SerializeField] private AudioClip cutSound;

    private BossController boss;
    private readonly List<Renderer> hiddenRenderers = new List<Renderer>();
    private readonly List<GameObject> spawned = new List<GameObject>();
    private WeaponShoot blockedWeapon;
    private bool hidden;

    private void Awake()
    {
        boss = GetComponent<BossController>();
        if (holeGlow != null) holeGlow.intensity = 0f;
        if (nameText != null) nameText.SetActive(false);
    }

    // Runs before the player arrives: the boss waits underground, invisible and untouchable.
    private void Start() => Hide();

    private void OnDisable() => UnblockShooting();

    private void OnDestroy()
    {
        UnblockShooting();
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
    }

    private void Hide()
    {
        if (hidden || boss == null) return;
        hidden = true;
        hiddenRenderers.Clear();
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || !r.enabled) continue;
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

    public IEnumerator Play(BossController b)
    {
        boss = b;
        Hide();

        Transform room = transform.parent;
        float lip = holeRadius * holeAspect * lipFraction;
        Vector2 centre = boss.Position + new Vector2(0f, lip);
        if (room != null)   // emerge in the middle of the room (centre of its RoomEncounter area)
        {
            RoomEncounter encounter = room.GetComponentInChildren<RoomEncounter>(true);
            BoxCollider2D area = encounter != null ? encounter.GetComponent<BoxCollider2D>() : null;
            if (area != null) centre = area.bounds.center;
        }
        Vector2 feet = centre - new Vector2(0f, lip);   // where the boss ends up standing
        MoveBoss(feet);

        BossArenaAlarm alarm = GetComponent<BossArenaAlarm>();
        if (alarm != null) alarm.Begin();
        BlockShooting();   // the player can still move, but can't shoot until the fight starts

        // 1. Build-up: stomps from below.
        for (float t = 0f; t < buildUpTime; t += stompInterval)
        {
            boss.PlaySfxFor(stompSound, stompInterval);
            CameraShaker.Shake(stompShake);
            yield return new WaitForSeconds(stompInterval);
        }

        // 2. Weld the ring: bottom half right-to-left, then the top half (rotated 180) left-to-right.
        var arcs = new List<SpriteRenderer>();
        boss.PlaySfxFor(cutSound, arcDrawTime * 2f);
        yield return DrawHalf(centre, 1f, arcs, room);
        yield return DrawHalf(centre, -1f, arcs, room);
        yield return new WaitForSeconds(ringHoldTime);

        // 3. The floor plate drops away.
        CameraShaker.Shake(0.4f);
        GameObject holeRoot = Track(new GameObject("BossHole"));
        holeRoot.transform.SetParent(room, true);
        holeRoot.transform.position = centre;
        float d = holeRadius * 2f;
        SpriteRenderer hole = NewSprite("Hole", holeRoot.transform, ProceduralSprites.Disc, d, holeColor, 3, true);
        SpriteRenderer plate = NewSprite("Plate", holeRoot.transform, ProceduralSprites.Disc, d, plateColor, 4, false);
        SpriteRenderer rim = NewSprite("Rim", holeRoot.transform, ProceduralSprites.Ring, d * 1.06f, rimHotColor, 5, true);
        Vector3 plateScale = plate.transform.localScale;
        if (holeGlow != null) holeGlow.transform.position = centre;

        for (float t = 0f; t < holeOpenTime; t += Time.deltaTime)
        {
            float k = t / holeOpenTime;
            SetAlpha(hole, holeColor.a * k);
            SetAlpha(rim, rimHotColor.a * k);
            plate.transform.localScale = plateScale * Mathf.Lerp(1f, 0.55f, k * k);
            plate.color = Color.Lerp(plateColor, Color.black, k) * new Color(1f, 1f, 1f, 1f - k * k);
            foreach (SpriteRenderer a in arcs) if (a != null) SetAlpha(a, 1f - k);
            if (holeGlow != null) holeGlow.intensity = holeGlowIntensity * k;
            yield return null;
        }
        Destroy(plate.gameObject);
        foreach (SpriteRenderer a in arcs) if (a != null) Destroy(a.gameObject);

        // 4. Rise out of the hole. A mask hides everything below the front lip.
        boss.FacePlayer();
        SpriteRenderer body = boss.MainSprite;
        float height = body != null ? body.bounds.size.y : 2.5f;
        float startY = feet.y - height - 0.1f;

        GameObject maskGo = Track(new GameObject("BossRiseMask"));
        maskGo.transform.position = new Vector3(centre.x, feet.y + 6f, 0f);
        maskGo.transform.localScale = new Vector3(holeRadius * 2.4f, 12f, 1f);
        var mask = maskGo.AddComponent<SpriteMask>();
        mask.sprite = ProceduralSprites.Square;

        var masked = new List<SpriteRenderer>();
        foreach (Renderer r in hiddenRenderers)
            if (r is SpriteRenderer sr) { sr.maskInteraction = SpriteMaskInteraction.VisibleInsideMask; masked.Add(sr); }
        Show();

        float nextShake = 0f;
        for (float t = 0f; t < riseTime; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / riseTime, 2.5f);
            float jitter = (1f - k) * 0.04f * Mathf.Sin(t * 70f);
            MoveBoss(new Vector2(feet.x + jitter, Mathf.Lerp(startY, feet.y, k)));
            if (t >= nextShake) { CameraShaker.Shake(riseShake); nextShake = t + 0.15f; }
            if (debrisParticles != null && Random.value < 0.5f) EmitAtLip(centre, 2);
            yield return null;
        }
        MoveBoss(feet);

        foreach (SpriteRenderer sr in masked) if (sr != null) sr.maskInteraction = SpriteMaskInteraction.None;
        Destroy(maskGo);

        // Landing.
        boss.SetBodyColliders(true);
        CameraShaker.Shake(landShake);
        if (debrisParticles != null) EmitAtLip(centre, landingBurst);
        StartCoroutine(CoolRim(rim, hole, holeRoot));

        // 5. Boss name, then the fight.
        if (nameText != null) StartCoroutine(ShowName());
        yield return new WaitForSeconds(fightStartDelay);

        UnblockShooting();
    }

    private IEnumerator ShowName()
    {
        nameText.SetActive(true);
        yield return new WaitForSeconds(nameShowTime);
        if (nameText != null) nameText.SetActive(false);
    }

    private IEnumerator DrawHalf(Vector2 centre, float sign, List<SpriteRenderer> arcs, Transform room)
    {
        if (arcPrefab == null) yield break;
        // Scaled so the cut line traces the hole's edge (same width and flattening as the hole). Each half is
        // a bit taller than half the hole and pushed towards the other by the same amount, so its far edge
        // still lands on the rim while its ends overlap the other half's at the sides.
        float sx = holeRadius * ringFit / arcArtRadius;
        float sy = (holeRadius * holeAspect * ringFit + halfOverlap) / arcArtDepth;
        Vector2 artCentre = new Vector2(sign * sx * arcArtCentre.x, sign * sy * arcArtCentre.y);
        Vector2 pos = centre - artCentre + new Vector2(0f, sign * halfOverlap);
        GameObject arc = Track(Instantiate(arcPrefab, pos, Quaternion.identity, room));
        arc.transform.localScale = new Vector3(sign * sx, sign * sy, 1f);
        SpriteRenderer sr = arc.GetComponentInChildren<SpriteRenderer>();
        if (sr != null) arcs.Add(sr);

        Animator anim = arc.GetComponentInChildren<Animator>();
        yield return new WaitForSeconds(arcDrawTime);
        if (anim != null) anim.enabled = false;   // hold the finished cut line (skip the flames)
        if (sr != null && finishedRingSprite != null) sr.sprite = finishedRingSprite;
    }

    private IEnumerator CoolRim(SpriteRenderer rim, SpriteRenderer hole, GameObject root)
    {
        for (float t = 0f; t < rimCoolTime; t += Time.deltaTime)
        {
            float k = t / rimCoolTime;
            if (rim != null) rim.color = Color.Lerp(rimHotColor, rimCoolColor, k);
            if (holeGlow != null) holeGlow.intensity = holeGlowIntensity * Mathf.Lerp(1f, 0.35f, k);
            yield return null;
        }

        if (holeLingerTime <= 0f) yield break;
        yield return new WaitForSeconds(holeLingerTime);

        const float fade = 1.2f;
        float rimA = rim != null ? rim.color.a : 0f, holeA = hole != null ? hole.color.a : 0f;
        float glowFrom = holeGlow != null ? holeGlow.intensity : 0f;
        for (float t = 0f; t < fade; t += Time.deltaTime)
        {
            float k = 1f - t / fade;
            SetAlpha(rim, rimA * k);
            SetAlpha(hole, holeA * k);
            if (holeGlow != null) holeGlow.intensity = glowFrom * k;
            yield return null;
        }
        if (holeGlow != null) holeGlow.intensity = 0f;
        if (root != null) Destroy(root);
    }

    private void MoveBoss(Vector2 pos)
    {
        transform.position = new Vector3(pos.x, pos.y, transform.position.z);
        boss.Teleport(pos);
    }

    private void EmitAtLip(Vector2 centre, int count)
    {
        var p = new ParticleSystem.EmitParams { applyShapeToPosition = true };
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(Mathf.PI * 1.05f, Mathf.PI * 1.95f);   // front half of the rim
            p.position = centre + new Vector2(Mathf.Cos(a) * holeRadius, Mathf.Sin(a) * holeRadius * holeAspect);
            debrisParticles.Emit(p, 1);
        }
    }

    private SpriteRenderer NewSprite(string name, Transform parent, Sprite sprite, float size, Color color, int order, bool unlit)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localScale = new Vector3(size, size * holeAspect, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = new Color(color.r, color.g, color.b, unlit ? 0f : color.a);
        if (unlit && unlitMaterial != null) sr.sharedMaterial = unlitMaterial;
        sr.sortingLayerName = "Default";
        sr.sortingOrder = order;
        return sr;
    }

    private static void SetAlpha(SpriteRenderer sr, float a)
    {
        if (sr == null) return;
        Color c = sr.color;
        c.a = a;
        sr.color = c;
    }

    private GameObject Track(GameObject go)
    {
        spawned.Add(go);
        return go;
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
