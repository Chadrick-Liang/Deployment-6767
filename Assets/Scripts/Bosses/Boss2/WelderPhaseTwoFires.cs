using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Phase 2 start: the boss spews fireballs that land as fire patches lasting until it dies.
[RequireComponent(typeof(BossController))]
public class WelderPhaseTwoFires : MonoBehaviour, IPhaseAction
{
    [Tooltip("Spews fire when the boss enters this phase.")]
    [SerializeField, Min(2)] private int triggerPhase = 2;

    [Header("Boss Animation")]
    [SerializeField] private string spewTrigger = "Spew";
    [Tooltip("When the first fireball leaves.")]
    [SerializeField, Min(0f)] private float firstFireballTime = 0.3f;
    [Tooltip("How long the boss stands still spewing.")]
    [SerializeField, Min(0f)] private float spewDuration = 1.5f;

    [Header("Arena")]
    [Tooltip("Landing area (boss room trigger). Empty = fallback box.")]
    [SerializeField] private Collider2D arena;
    [SerializeField] private Vector2 fallbackArenaSize = new Vector2(16f, 10f);
    [SerializeField] private float edgeMargin = 1f;
    [Tooltip("Layers to avoid landing on (walls).")]
    [SerializeField] private LayerMask blockingLayers = 0;

    [Header("Prefabs")]
    [Tooltip("REQUIRED. Fire patch left on landing.")]
    [SerializeField] private GameObject firePrefab;
    [Tooltip("Optional flying visual. Empty = uses Fire Prefab.")]
    [SerializeField] private GameObject fireballPrefab;

    [Header("Fireballs")]
    [SerializeField, Min(1)] private int fireCount = 8;
    [Tooltip("How many land near the player.")]
    [SerializeField, Min(0)] private int aimedAtPlayer = 2;
    [SerializeField] private float playerScatter = 3f;
    [Tooltip("Delay between fireballs (0 = all at once).")]
    [SerializeField, Min(0f)] private float spewInterval = 0.15f;
    [SerializeField, Min(0.1f)] private float fireballSpeed = 4f;
    [SerializeField, Min(0.05f)] private float minTravelTime = 0.5f;
    [SerializeField, Min(0f)] private float arcHeight = 1.5f;
    [SerializeField] private bool damageInFlight = false;
    [SerializeField] private int flightDamage = 1;
    [SerializeField] private float flightRadius = 0.3f;

    [Header("Landing Spots")]
    [SerializeField] private float minDistanceFromBoss = 2f;
    [SerializeField] private float minDistanceFromPlayer = 1.5f;
    [SerializeField] private float minSpacing = 1.5f;

    [Header("Fire Patch")]
    [SerializeField] private float fireRadius = 0.5f;
    [SerializeField] private int fireTickDamage = 1;
    [SerializeField] private float fireTickInterval = 0.5f;

    [Header("Phase 2 Audio")]
    [Tooltip("The boss spewing fire.")]
    [SerializeField] private AudioClip spewSound;
    [Tooltip("Each fireball leaving the boss.")]
    [SerializeField] private AudioClip fireballLaunchSound;
    [Tooltip("Each fireball landing and catching fire.")]
    [SerializeField] private AudioClip fireballLandSound;
    [Tooltip("Fire crackle loop that lasts until the boss dies (the arena is burning).")]
    [SerializeField] private AudioClip arenaFireLoopSound;

    private BossController boss;
    private AudioSource arenaFireLoop;
    private Vector2 startPosition;
    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly List<Vector2> spots = new List<Vector2>();

    void Awake()
    {
        boss = GetComponent<BossController>();
        startPosition = (Vector2)transform.position + boss.BodyCenterOffset;

        if (firePrefab == null)
            Debug.LogError($"WelderPhaseTwoFires on '{name}': 'Fire Prefab' is not assigned. No phase 2 fires will spawn.", this);
        if (arena == null)
            Debug.LogWarning($"WelderPhaseTwoFires on '{name}': 'Arena' is empty, so fires only land in a {fallbackArenaSize.x}x{fallbackArenaSize.y} " +
                             "box around the boss' start. Drag in the BossRoomEncounter trigger to use the whole room.", this);
    }

    void OnEnable()  { boss.OnDied.AddListener(ClearAll); }
    void OnDisable() { boss.OnDied.RemoveListener(ClearAll); }

    /// <summary>Run by BossController during the phase change.</summary>
    public IEnumerator Run(int newPhase)
    {
        if (newPhase != triggerPhase || firePrefab == null) yield break;

        boss.Stop();
        boss.PlayAnim(spewTrigger);
        boss.PlaySfx(spewSound);
        if (arenaFireLoop == null) arenaFireLoop = boss.StartLoopSfx(arenaFireLoopSound);
        float start = Time.time;

        while (Time.time - start < firstFireballTime) yield return null;

        spots.Clear();
        List<Vector2> targets = PickTargets();

        for (int i = 0; i < targets.Count; i++)
        {
            StartCoroutine(Fly(boss.Center, targets[i]));
            if (spewInterval > 0f && i < targets.Count - 1) yield return new WaitForSeconds(spewInterval);
        }

        while (Time.time - start < spewDuration) yield return null;
    }

    private List<Vector2> PickTargets()
    {
        Rect area = PlayableArea();
        var targets = new List<Vector2>();

        // Near the player.
        int aimed = Mathf.Min(aimedAtPlayer, fireCount);
        for (int i = 0; i < aimed; i++)
            for (int attempt = 0; attempt < 20; attempt++)
            {
                float dist = Random.Range(minDistanceFromPlayer, Mathf.Max(minDistanceFromPlayer, playerScatter));
                Vector2 p = boss.PlayerPosition + Random.insideUnitCircle.normalized * dist;
                if (area.Contains(p) && TryAccept(p)) { targets.Add(p); break; }
            }

        // Rest spread over the arena, one per random grid cell.
        int scattered = fireCount - aimed;
        if (scattered > 0)
        {
            int cols = Mathf.Max(1, Mathf.CeilToInt(Mathf.Sqrt(scattered * 2f * area.width / Mathf.Max(area.height, 0.01f))));
            int rows = Mathf.Max(1, Mathf.CeilToInt(scattered * 2f / cols));
            Vector2 cell = new Vector2(area.width / cols, area.height / rows);

            var cells = new List<Vector2Int>();
            for (int x = 0; x < cols; x++)
                for (int y = 0; y < rows; y++)
                    cells.Add(new Vector2Int(x, y));
            Shuffle(cells);

            int placed = 0;
            foreach (Vector2Int c in cells)
            {
                if (placed >= scattered) break;
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    Vector2 p = area.min + new Vector2((c.x + Random.value) * cell.x, (c.y + Random.value) * cell.y);
                    if (TryAccept(p)) { targets.Add(p); placed++; break; }
                }
            }
        }

        Shuffle(targets);
        return targets;
    }

    /// <summary>Accepts a spot clear of the boss, player, walls and other patches.</summary>
    private bool TryAccept(Vector2 p)
    {
        if (Vector2.Distance(p, boss.Center) < minDistanceFromBoss) return false;
        if (Vector2.Distance(p, boss.PlayerPosition) < minDistanceFromPlayer) return false;
        if (blockingLayers.value != 0 && Physics2D.OverlapCircle(p, fireRadius, blockingLayers) != null) return false;
        foreach (Vector2 other in spots)
            if (Vector2.Distance(p, other) < minSpacing) return false;

        spots.Add(p);
        return true;
    }

    private Rect PlayableArea()
    {
        Bounds b = arena != null ? arena.bounds : new Bounds(startPosition, fallbackArenaSize);
        Vector2 min = (Vector2)b.min + Vector2.one * edgeMargin;
        Vector2 max = (Vector2)b.max - Vector2.one * edgeMargin;
        return Rect.MinMaxRect(min.x, min.y, Mathf.Max(min.x, max.x), Mathf.Max(min.y, max.y));
    }

    private static void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    /// <summary>Lobs a fireball, then leaves a fire patch.</summary>
    private IEnumerator Fly(Vector2 from, Vector2 to)
    {
        GameObject ball = Instantiate(fireballPrefab != null ? fireballPrefab : firePrefab, from, Quaternion.identity);
        Track(ball);
        boss.PlaySfx(fireballLaunchSound);
        var hit = new HashSet<IDamageable>();
        float travelTime = Mathf.Max(minTravelTime, Vector2.Distance(from, to) / fireballSpeed);

        for (float t = 0f; t < travelTime; t += Time.deltaTime)
        {
            float u = t / travelTime;
            Vector2 pos = Vector2.Lerp(from, to, u) + Vector2.up * (arcHeight * 4f * u * (1f - u));
            if (ball != null) ball.transform.position = pos;

            if (damageInFlight)
                HazardArea.Circle(pos, flightRadius).DealDamage(boss.DamageLayers, flightDamage, hit);

            yield return null;
        }

        if (ball != null) Destroy(ball);

        FireZone zone = FireZone.Spawn(HazardArea.Circle(to, fireRadius), fireTickDamage, fireTickInterval,
                                       0f, boss.DamageLayers, firePrefab, null, true);
        Track(zone.gameObject);
        boss.PlaySfx(fireballLandSound);
    }

    private void Track(GameObject go)
    {
        spawned.RemoveAll(g => g == null);
        spawned.Add(go);
    }

    /// <summary>Boss died: clear all fire.</summary>
    private void ClearAll()
    {
        StopAllCoroutines();
        SfxPlayer.StopLoop(ref arenaFireLoop);
        foreach (GameObject go in spawned) if (go != null) Destroy(go);
        spawned.Clear();
    }

    void OnDrawGizmosSelected()
    {
        BossController b0 = GetComponent<BossController>();
        Vector3 center = transform.position + (Vector3)(b0 != null ? b0.BodyCenterOffset : Vector2.zero);

        Bounds b = arena != null ? arena.bounds
                 : new Bounds(Application.isPlaying ? (Vector3)startPosition : center, fallbackArenaSize);
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.8f);
        Gizmos.DrawWireCube(b.center, b.size);
        Gizmos.DrawWireCube(b.center, b.size - Vector3.one * edgeMargin * 2f);
        Gizmos.DrawWireSphere(center, minDistanceFromBoss);
    }
}
