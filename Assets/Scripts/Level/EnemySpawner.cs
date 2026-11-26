using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One boss the spawner may choose from.</summary>
[Serializable]
public class BossEntry
{
    public MobBase prefab;

    [Tooltip("Relative chance of being picked. 0 = never picked. Once a boss has been picked, " +
             "it is treated as weight 0 for the rest of the run.")]
    [Min(0f)] public float weight = 1f;
}

/// <summary>One enemy type the spawner is allowed to use this stage.</summary>
[Serializable]
public class EnemyPoolEntry
{
    public MobBase prefab;

    [Tooltip("Relative chance of being picked (when affordable and when a spot is found).")]
    [Min(0.01f)] public float weight = 1f;

    [Tooltip("Only spawn in rooms at least this many rooms away from the start. Keeps tough mobs out of the early rooms.")]
    [Min(0)] public int minRoomDepth = 0;

    [Tooltip("Max of this enemy in a single room. 0 = unlimited.")]
    [Min(0)] public int maxPerRoom = 0;
}

/// <summary>
/// Fills the Normal rooms of a generated dungeon with enemies, after LevelGeneration has built it.
///
///  1. Splits a stage XP budget across the Normal rooms (by weight, optionally favouring deeper rooms).
///  2. For each room, repeatedly picks an affordable enemy from the pool and looks for a random position
///     that passes validation (no obstacles, no overlap with other planned enemies, min spacing,
///     away from the player and from doors). Nothing is instantiated until a position is accepted.
///  3. Unspent budget (rooms that were full or had nothing affordable) is handed to other rooms.
///  4. Spawned enemies are registered with each room's <see cref="RoomEncounter"/> (created if missing),
///     so they stay inactive until the player enters and the doors lock/unlock as usual.
///  5. If any bosses are listed, one is picked at random (by weight) and spawned in the boss room (at a child
///     named "BossSpawnPoint" if the room has one, otherwise the room centre), registered with that room's
///     RoomEncounter the same way. A boss that has been picked is not picked again for the rest of the run
///     (as long as this component lives on). The boss is separate from the XP budget and the enemy pool.
///
/// Put this on the same GameObject as LevelGeneration.
/// </summary>
[DefaultExecutionOrder(-90)] // Awake before LevelGeneration.Awake so we catch the first Generated event
[DisallowMultipleComponent]
public sealed class EnemySpawner : MonoBehaviour
{
    [SerializeField, Tooltip("If empty, taken from this GameObject.")]
    LevelGeneration generator;

    [Header("Stage XP budget")]
    [Tooltip("Total XP of all enemies(EXCLUSIVE of BOSS) spawned this stage. Enemies are chosen so their xpReward values add up to at most this.")]
    [SerializeField, Min(0)] int stageXpBudget = 300;

    [Tooltip("0 = every Normal room gets an equal share. Higher = rooms further from the start get a bigger share.")]
    [SerializeField, Range(0f, 3f)] float depthBias = 0.5f;

    [Tooltip("Every Normal room gets at least one enemy (the cheapest allowed), even if that means slightly exceeding the budget. " +
             "Any overspend is taken out of later rooms.")]
    [SerializeField] bool guaranteeOneEnemyPerRoom = true;

    [Header("Enemy pool")]
    [SerializeField] List<EnemyPoolEntry> pool = new List<EnemyPoolEntry>();

    [Tooltip("Cap per room. Can be overridden per room with RoomSpawnSettings.")]
    [SerializeField, Min(1)] int defaultMaxEnemiesPerRoom = 6;

    [Header("Boss")]
    [Tooltip("Boss candidates. Each stage one is picked at random (by weight) and then excluded for the rest of the run. " +
             "Each needs a MobBase-derived component. Not part of the XP budget or the enemy pool. Leave empty for no boss. " +
             "Add an empty child named 'BossSpawnPoint' to the boss room prefab to choose the exact position.")]
    [SerializeField] List<BossEntry> bosses = new List<BossEntry>();

    [Tooltip("When every boss has already been used, start over (never the same boss twice in a row). " +
             "If off, stages after that get no boss.")]
    [SerializeField] bool repeatBossesWhenExhausted = true;

    [Header("Placement validation")]
    [Tooltip("Layers that block spawning: walls, decoration, props, doors, other solid things. " +
             "Needs non-trigger colliders. Do NOT include the floor layer if it has a collider.")]
    [SerializeField] LayerMask obstacleMask;

    [Tooltip("Extra space kept free around the enemy's collider.")]
    [SerializeField, Min(0f)] float obstaclePadding = 0.1f;

    [Tooltip("Minimum gap between two enemies' colliders.")]
    [SerializeField, Min(0f)] float minSpacing = 1f;

    [Tooltip("Don't spawn closer than this to the player.")]
    [SerializeField, Min(0f)] float playerClearance = 4f;

    [Tooltip("Don't spawn closer than this to a door (where the player comes in).")]
    [SerializeField, Min(0f)] float doorClearance = 3f;

    [Tooltip("Inset from the room edge for the random spawn rectangle (ignored if the room has a custom spawn area).")]
    [SerializeField, Min(0f)] float edgeMargin = 1.5f;

    [Tooltip("Random positions to try per enemy before giving up on it.")]
    [SerializeField, Min(1)] int attemptsPerEnemy = 30;

    [Header("Encounter trigger (only for rooms that don't already have a RoomEncounter)")]
    [Tooltip("The auto-created trigger is the room size minus this inset on every side.")]
    [SerializeField, Min(0f)] float triggerInset = 1.5f;

    [Header("Debug")]
    [SerializeField] bool logSummary = true;

    /// <summary>Set before the dungeon is generated to change the budget (e.g. from a stage manager).</summary>
    public int StageXpBudget { get => stageXpBudget; set => stageXpBudget = Mathf.Max(0, value); }

    /// <summary>Total xpReward of everything spawned by the last run.</summary>
    public int PlannedXp { get; private set; }

    /// <summary>The spawned boss (null if there's no boss prefab, or after the boss has died).</summary>
    public MobBase Boss { get; private set; }

    // ---------------------------------------------------------------- internals

    const string BossSpawnPointName = "BossSpawnPoint";

    // Boss history for this run. It lives as long as this component does, so if the spawner persists between
    // stages (DontDestroyOnLoad / same scene) a boss is never picked twice; if the scene reloads it starts fresh.
    readonly HashSet<MobBase> usedBosses = new HashSet<MobBase>();
    MobBase lastBoss;

    /// <summary>Forget which bosses have been used. Call this when a brand-new run starts.</summary>
    public void ResetBossHistory()
    {
        usedBosses.Clear();
        lastBoss = null;
    }

    struct Footprint { public Vector2 center; public Vector2 size; public float radius; }
    struct Spawn { public int entry; public Vector2 pos; }

    class RoomPlan
    {
        public GeneratedRoom room;
        public float weight;
        public int cap;
        public Rect area;
        public int[] counts;
        public readonly List<Spawn> spawns = new List<Spawn>();
    }

    System.Random rng;
    Footprint[] footprints;
    int[] costs;
    bool[] usable;
    ContactFilter2D filter;
    readonly Collider2D[] hitBuffer = new Collider2D[1];
    Transform player;

    void Awake()
    {
        if (generator == null) generator = GetComponent<LevelGeneration>();
        if (generator == null)
        {
            Debug.LogError("[Enemies] No LevelGeneration found. Put EnemySpawner on the same object or assign it.", this);
            return;
        }
        LevelGeneration.Generated += OnGenerated;
    }

    void OnDestroy() => LevelGeneration.Generated -= OnGenerated;

    void OnGenerated(LevelGeneration gen)
    {
        if (gen != generator || !Application.isPlaying) return;
        StopAllCoroutines();
        StartCoroutine(DistributeWhenPhysicsReady());
    }

    // The rooms were just created and moved this frame. Wait for the physics step so tilemap colliders
    // exist, then sync transforms so Physics2D queries see everything at its final position.
    IEnumerator DistributeWhenPhysicsReady()
    {
        yield return new WaitForFixedUpdate();
        Physics2D.SyncTransforms();
        Distribute();
    }

    // ---------------------------------------------------------------- main flow

    void Distribute()
    {
        PlannedXp = 0;
        Boss = null;
        if (generator.Layout == null) return;

        if (obstacleMask.value == 0)
            Debug.LogWarning("[Enemies] Obstacle Mask is empty, so enemies can spawn inside walls and decoration.", this);

        GameObject p = GameObject.FindWithTag("Player");
        player = p != null ? p.transform : null;

        rng = new System.Random(generator.Layout.seed ^ 0x2545F491); // same seed = same enemy layout
        filter = new ContactFilter2D { useTriggers = false };
        filter.SetLayerMask(obstacleMask);

        SpawnNormalEnemies();
        SpawnBoss(); // independent of the budget/pool, so it still spawns if those are empty
    }

    // ---------------------------------------------------------------- normal rooms

    void SpawnNormalEnemies()
    {
        if (stageXpBudget <= 0) return;
        if (!PreparePool()) return;

        // ---- build a plan per Normal room ----
        int maxDepth = 1;
        foreach (GeneratedRoom r in generator.SpawnedRooms)
            if (r != null) maxDepth = Mathf.Max(maxDepth, r.node.depth);

        var plans = new List<RoomPlan>();
        foreach (GeneratedRoom room in generator.SpawnedRooms)
        {
            if (room == null || room.node.type != RoomType.Normal) continue;

            var settings = room.GetComponentInChildren<RoomSpawnSettings>(true);
            float weight = settings != null ? settings.budgetWeight : 1f;
            if (weight <= 0f) continue; // room opted out

            plans.Add(new RoomPlan
            {
                room = room,
                weight = weight * (1f + depthBias * room.node.depth / maxDepth),
                cap = settings != null && settings.maxEnemies > 0 ? settings.maxEnemies : defaultMaxEnemiesPerRoom,
                area = GetSpawnArea(room, settings),
                counts = new int[pool.Count],
            });
        }
        if (plans.Count == 0) return;

        plans.Sort((a, b) => a.room.node.depth.CompareTo(b.room.node.depth)); // leftovers flow outwards

        float totalWeight = 0f;
        foreach (RoomPlan plan in plans) totalWeight += plan.weight;

        // ---- pass 1: each room spends its share (plus whatever earlier rooms left unspent) ----
        float allowance = 0f;
        int spent = 0;
        foreach (RoomPlan plan in plans)
        {
            allowance += stageXpBudget * (plan.weight / totalWeight);

            while (plan.spawns.Count < plan.cap &&
                   TryPlace(plan, Eligible(plan, allowance - spent), false, out int gained))
                spent += gained;

            if (guaranteeOneEnemyPerRoom && plan.spawns.Count == 0 && plan.cap > 0 &&
                TryPlace(plan, Eligible(plan, float.MaxValue), true, out int forced))
                spent += forced;
        }

        // ---- pass 2: hand any leftover budget to rooms that still have space ----
        var order = new List<RoomPlan>(plans);
        for (int round = 0; round < 100 && stageXpBudget - spent > 0; round++)
        {
            Shuffle(order);
            bool progressed = false;
            foreach (RoomPlan plan in order)
            {
                if (plan.spawns.Count >= plan.cap) continue;
                if (TryPlace(plan, Eligible(plan, stageXpBudget - spent), false, out int extra))
                {
                    spent += extra;
                    progressed = true;
                }
            }
            if (!progressed) break;
        }

        // ---- instantiate: every position below has already passed validation ----
        int enemyCount = 0;
        foreach (RoomPlan plan in plans)
        {
            RoomEncounter encounter = plan.room.GetComponentInChildren<RoomEncounter>(true);
            if (encounter == null && plan.spawns.Count == 0) continue;
            if (encounter == null) encounter = CreateEncounter(plan.room);

            var mobs = new List<MobBase>(plan.spawns.Count);
            foreach (Spawn s in plan.spawns)
            {
                MobBase prefab = pool[s.entry].prefab;
                var pos = new Vector3(s.pos.x, s.pos.y, prefab.transform.position.z);
                mobs.Add(Instantiate(prefab, pos, prefab.transform.rotation, plan.room.transform));
            }

            // Registers them with the room and keeps them inactive until the player enters.
            // Also removes any enemies that were hand-placed in the room prefab.
            encounter.SetEnemies(mobs);
            enemyCount += mobs.Count;
        }

        PlannedXp = spent;
        if (spent > stageXpBudget)
            Debug.LogWarning($"[Enemies] Spent {spent} XP, over the budget of {stageXpBudget}. " +
                             "Turn off 'Guarantee One Enemy Per Room' or raise the budget.", this);
        if (logSummary)
            Debug.Log($"[Enemies] {enemyCount} enemies across {plans.Count} rooms, {spent}/{stageXpBudget} XP.", this);
    }

    // ---------------------------------------------------------------- picking enemies

    bool PreparePool()
    {
        int n = pool.Count;
        footprints = new Footprint[n];
        costs = new int[n];
        usable = new bool[n];
        bool any = false;

        for (int i = 0; i < n; i++)
        {
            EnemyPoolEntry e = pool[i];
            if (e == null || e.prefab == null) continue;

            costs[i] = e.prefab.XpReward;
            if (costs[i] <= 0)
            {
                Debug.LogWarning($"[Enemies] {e.prefab.name} has 0 XP and is skipped (it would be free to spawn).", this);
                continue;
            }

            footprints[i] = BuildFootprint(e.prefab);
            usable[i] = true;
            any = true;
        }

        if (!any) Debug.LogWarning("[Enemies] The enemy pool has no usable entries.", this);
        return any;
    }

    // Pool entries this room may still use: depth OK, per-room cap OK, and affordable.
    List<int> Eligible(RoomPlan plan, float budgetLeft)
    {
        var list = new List<int>();
        for (int i = 0; i < pool.Count; i++)
        {
            if (!usable[i]) continue;
            EnemyPoolEntry e = pool[i];
            if (plan.room.node.depth < e.minRoomDepth) continue;
            if (e.maxPerRoom > 0 && plan.counts[i] >= e.maxPerRoom) continue;
            if (costs[i] > budgetLeft) continue;
            list.Add(i);
        }
        return list;
    }

    // Tries candidates one at a time (weighted random, or cheapest first); the first one that finds a valid spot wins.
    bool TryPlace(RoomPlan plan, List<int> candidates, bool cheapestFirst, out int cost)
    {
        cost = 0;
        while (candidates.Count > 0)
        {
            int k = cheapestFirst ? CheapestIndex(candidates) : WeightedIndex(candidates);
            int entry = candidates[k];

            if (TryFindPosition(plan, entry, out Vector2 pos))
            {
                plan.spawns.Add(new Spawn { entry = entry, pos = pos });
                plan.counts[entry]++;
                cost = costs[entry];
                return true;
            }
            candidates.RemoveAt(k); // couldn't fit this one, so try another (maybe smaller) enemy
        }
        return false;
    }

    int WeightedIndex(List<int> candidates)
    {
        float total = 0f;
        foreach (int i in candidates) total += pool[i].weight;

        float roll = (float)rng.NextDouble() * total;
        for (int k = 0; k < candidates.Count; k++)
        {
            roll -= pool[candidates[k]].weight;
            if (roll <= 0f) return k;
        }
        return candidates.Count - 1;
    }

    int CheapestIndex(List<int> candidates)
    {
        int best = 0;
        for (int k = 1; k < candidates.Count; k++)
            if (costs[candidates[k]] < costs[candidates[best]]) best = k;
        return best;
    }

    // ---------------------------------------------------------------- placing + validating

    Rect GetSpawnArea(GeneratedRoom room, RoomSpawnSettings settings)
    {
        if (settings != null && settings.spawnArea != null)
        {
            Bounds b = settings.spawnArea.bounds;
            return Rect.MinMaxRect(b.min.x, b.min.y, b.max.x, b.max.y);
        }

        Vector2 origin = room.transform.position; // room origin is its bottom-left corner
        Vector2 size = generator.roomSize;
        return Rect.MinMaxRect(origin.x + edgeMargin, origin.y + edgeMargin,
                               origin.x + size.x - edgeMargin, origin.y + size.y - edgeMargin);
    }

    bool TryFindPosition(RoomPlan plan, int entry, out Vector2 pos)
    {
        for (int attempt = 0; attempt < attemptsPerEnemy; attempt++)
        {
            var candidate = new Vector2(
                Mathf.Lerp(plan.area.xMin, plan.area.xMax, (float)rng.NextDouble()),
                Mathf.Lerp(plan.area.yMin, plan.area.yMax, (float)rng.NextDouble()));

            if (IsValid(plan, entry, candidate))
            {
                pos = candidate;
                return true;
            }
        }
        pos = default;
        return false;
    }

    bool IsValid(RoomPlan plan, int entry, Vector2 pos)
    {
        Footprint fp = footprints[entry];
        Vector2 center = pos + fp.center;

        // 1. Not too close to the player
        if (player != null && Vector2.Distance(center, player.position) < playerClearance) return false;

        // 2. Not too close to a door
        foreach (Door door in plan.room.doors)
            if (door != null && Vector2.Distance(center, door.transform.position) < doorClearance) return false;

        // 3. Minimum spacing from enemies already planned in this room.
        //    (Planned enemies aren't instantiated yet, so physics can't see them. We check them ourselves.)
        foreach (Spawn other in plan.spawns)
        {
            Footprint ofp = footprints[other.entry];
            float dist = Vector2.Distance(center, other.pos + ofp.center);
            if (dist < fp.radius + ofp.radius + minSpacing) return false;
        }

        // 4. The enemy's collider footprint must not overlap walls, decoration or anything else on the obstacle mask
        return !OverlapsObstacle(center, fp);
    }

    // True if a box the size of the footprint, centred on 'center', touches anything on the obstacle mask.
    bool OverlapsObstacle(Vector2 center, Footprint fp)
    {
        Vector2 size = fp.size + Vector2.one * (obstaclePadding * 2f);
        return Physics2D.OverlapBox(center, size, 0f, filter, hitBuffer) > 0;
    }

    // Reads the prefab's solid colliders (without instantiating it) and merges them into one box.
    static Footprint BuildFootprint(MobBase prefab)
    {
        Transform root = prefab.transform;
        bool any = false;
        Vector2 min = Vector2.zero, max = Vector2.zero;

        foreach (Collider2D col in prefab.GetComponentsInChildren<Collider2D>(true))
        {
            if (col.isTrigger) continue; // detection ranges and the like shouldn't block placement

            Vector3 scale = col.transform.lossyScale;
            scale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), 1f);

            Vector2 size;
            switch (col)
            {
                case BoxCollider2D box: size = Vector2.Scale(box.size, scale); break;
                case CapsuleCollider2D cap: size = Vector2.Scale(cap.size, scale); break;
                case CircleCollider2D circle:
                    float d = circle.radius * 2f * Mathf.Max(scale.x, scale.y);
                    size = new Vector2(d, d);
                    break;
                default:
                    Debug.LogWarning($"[Enemies] {prefab.name}: {col.GetType().Name} isn't measured exactly, using a 1x1 footprint. " +
                                     "Use a Box, Circle or Capsule collider for accurate spawning.", prefab);
                    size = Vector2.one;
                    break;
            }

            Vector2 center = col.transform.TransformPoint(col.offset) - root.position;
            Vector2 lo = center - size * 0.5f, hi = center + size * 0.5f;

            if (!any) { min = lo; max = hi; any = true; }
            else { min = Vector2.Min(min, lo); max = Vector2.Max(max, hi); }
        }

        if (!any)
        {
            Debug.LogWarning($"[Enemies] {prefab.name} has no solid collider, using a 1x1 footprint.", prefab);
            min = -Vector2.one * 0.5f;
            max = Vector2.one * 0.5f;
        }

        Vector2 sz = max - min;
        return new Footprint { center = (min + max) * 0.5f, size = sz, radius = sz.magnitude * 0.5f };
    }

    // ---------------------------------------------------------------- boss

    void SpawnBoss()
    {
        if (bosses.Count == 0) return;

        RoomNode bossNode = generator.Layout.boss;
        GeneratedRoom room = bossNode != null ? generator.GetRoom(bossNode.gridPos) : null;
        if (room == null)
        {
            // Checked before picking, so a stage without a boss room doesn't use up a boss.
            Debug.LogWarning("[Enemies] Bosses are assigned, but the layout has no boss room.", this);
            return;
        }

        BossEntry chosen = PickBoss();
        if (chosen == null)
        {
            Debug.LogWarning("[Enemies] No boss available (all used, or none have a prefab and a weight above 0).", this);
            return;
        }

        MobBase bossPrefab = chosen.prefab;
        usedBosses.Add(bossPrefab); // its effective weight is now 0 for the rest of the run
        lastBoss = bossPrefab;

        // A hand-placed spawn point wins. Otherwise use the room centre, or the nearest free spot if that's blocked.
        Transform point = room.transform.Find(BossSpawnPointName);
        Vector3 pos = point != null ? point.position : (Vector3)FindBossPosition(room, bossPrefab);
        pos.z = bossPrefab.transform.position.z;

        MobBase boss = Instantiate(bossPrefab, pos, bossPrefab.transform.rotation, room.transform);
        boss.name = bossPrefab.name;
        Boss = boss;

        // Same hand-off as normal rooms: inactive until the player enters, doors lock, doors reopen when it dies.
        // This also removes anything hand-placed in the boss room's encounter.
        GetOrCreateEncounter(room).SetEnemies(new[] { boss });

        if (logSummary)
            Debug.Log($"[Enemies] Boss '{boss.name}' placed in {room.name}.", this);
    }

    // Room centre if it's clear, otherwise a random clear spot inside the room, otherwise the centre anyway (with a warning).
    // Weighted random among bosses not used yet this run. If they've all been used, optionally start a new cycle.
    BossEntry PickBoss()
    {
        BossEntry choice = PickUnusedBoss();

        if (choice == null && repeatBossesWhenExhausted && UsableBossCount() > 0)
        {
            usedBosses.Clear();
            // Don't fight the same boss twice in a row when there's another to choose from.
            if (lastBoss != null && UsableBossCount() > 1) usedBosses.Add(lastBoss);
            choice = PickUnusedBoss();
        }
        return choice;
    }

    BossEntry PickUnusedBoss()
    {
        float total = 0f;
        foreach (BossEntry b in bosses)
            if (IsBossAvailable(b)) total += b.weight;
        if (total <= 0f) return null;

        float roll = (float)rng.NextDouble() * total;
        BossEntry last = null;
        foreach (BossEntry b in bosses)
        {
            if (!IsBossAvailable(b)) continue;
            last = b;
            roll -= b.weight;
            if (roll <= 0f) return b;
        }
        return last;
    }

    bool IsBossUsable(BossEntry b) => b != null && b.prefab != null && b.weight > 0f;

    bool IsBossAvailable(BossEntry b) => IsBossUsable(b) && !usedBosses.Contains(b.prefab);

    int UsableBossCount()
    {
        int n = 0;
        foreach (BossEntry b in bosses)
            if (IsBossUsable(b)) n++;
        return n;
    }

    Vector2 FindBossPosition(GeneratedRoom room, MobBase bossPrefab)
    {
        Footprint fp = BuildFootprint(bossPrefab);
        Vector2 centre = (Vector2)room.transform.position + generator.roomSize * 0.5f;
        if (!OverlapsObstacle(centre + fp.center, fp)) return centre;

        Rect area = GetSpawnArea(room, null);
        for (int attempt = 0; attempt < attemptsPerEnemy; attempt++)
        {
            var candidate = new Vector2(
                Mathf.Lerp(area.xMin, area.xMax, (float)rng.NextDouble()),
                Mathf.Lerp(area.yMin, area.yMax, (float)rng.NextDouble()));
            if (!OverlapsObstacle(candidate + fp.center, fp)) return candidate;
        }

        Debug.LogWarning("[Enemies] No clear spot found for the boss. Spawning at the room centre. " +
                         $"Add a child named '{BossSpawnPointName}' to the boss room prefab to place it by hand.", this);
        return centre;
    }

    // ---------------------------------------------------------------- encounters

    RoomEncounter GetOrCreateEncounter(GeneratedRoom room)
    {
        RoomEncounter encounter = room.GetComponentInChildren<RoomEncounter>(true);
        return encounter != null ? encounter : CreateEncounter(room);
    }

    RoomEncounter CreateEncounter(GeneratedRoom room)
    {
        var go = new GameObject("Enemy Encounter");
        go.transform.SetParent(room.transform, false);
        go.transform.position = room.transform.position + (Vector3)(generator.roomSize * 0.5f);

        var box = go.AddComponent<BoxCollider2D>(); // RoomEncounter requires one
        box.isTrigger = true;
        box.size = new Vector2(Mathf.Max(1f, generator.roomSize.x - triggerInset * 2f),
                               Mathf.Max(1f, generator.roomSize.y - triggerInset * 2f));

        // Awake finds the room's RoomController in the parents.
        return go.AddComponent<RoomEncounter>();
    }

    void Shuffle<T>(IList<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }
}