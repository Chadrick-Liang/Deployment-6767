using System.Collections;
using UnityEngine;

/// <summary>
/// Spawns the two exit teleporters (lobby / next stage) after the boss dies.
///
/// Lives on the SAME GameObject as LevelGeneration, EnemySpawner and DungeonManager, so nothing needs to be
/// added to the (runtime-generated) boss room. It finds the boss room through the generator's layout,
/// waits for the boss to finish dying and despawn, then spawns the portals in the middle of that room.
///
/// Portal position: a child of the boss room named "PortalSpawnPoint" if it has one (same idea as the
/// "BossSpawnPoint" EnemySpawner uses), otherwise the room centre.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(LevelGeneration))]
public sealed class BossRoomExit : MonoBehaviour
{
    const string PortalSpawnPointName = "PortalSpawnPoint";

    [Header("Portals")]
    [Tooltip("The portal prefab (has BossExitPortal on it). The same prefab is used for both, tinted differently.")]
    [SerializeField] private BossExitPortal portalPrefab;
    [Tooltip("Distance between the two portals (they sit left and right of the centre).")]
    [SerializeField] private float portalSpacing = 3f;

    [Header("Destinations")]
    [SerializeField] private string lobbySceneName = "Lobby";
    [Tooltip("Leave empty to load the next scene in Build Settings.")]
    [SerializeField] private string nextStageSceneName = "";
    [SerializeField] private string lobbyLabel = "[E] Return to Lobby";
    [SerializeField] private string nextStageLabel = "[E] Next Stage";
    [SerializeField] private Color lobbyTint = new Color(1f, 0.005f, 0f);
    [SerializeField] private Color nextStageTint = new Color(0.4f, 0.7f, 1f);

    [Header("Final boss")]
    [Tooltip("Every memory in the game. When the player has collected all of them, the Next Stage portal " +
             "goes to the final boss instead. Leave empty to never send them there.")]
    [SerializeField] private MemoryDatabase memoryDatabase;
    [Tooltip("Memories needed to unlock the final boss. 0 = all of them.")]
    [SerializeField, Min(0)] private int memoriesRequired = 0;
    [SerializeField] private string finalBossSceneName = "FinalBoss";
    [SerializeField] private string finalBossLabel = "[E] Final Stage";
    [SerializeField] private Color finalBossTint = new Color(0.75f, 0.3f, 1f);

    [Header("Looping")]
    [Tooltip("Each time the player takes Next Stage, mob max health is multiplied by this (compounding: 1.5 -> 1.5x, 2.25x, 3.375x...).")]
    [SerializeField, Min(0f)] private float mobHealthMultiplierPerLoop = 1.5f;

    [Header("Timing")]
    [Tooltip("After the boss object has been destroyed, wait this long before the portals appear.")]
    [SerializeField] private float extraDelayAfterBossGone = 0.4f;
    [Tooltip("Safety net: spawn anyway after this many seconds even if the boss was never destroyed.")]
    [SerializeField] private float maxWaitForBoss = 8f;

    private LevelGeneration generator;
    private bool spawned;

    private void Awake()
    {
        generator = GetComponent<LevelGeneration>();
    }

    private void OnEnable()
    {
        BossController.BossDied += HandleBossDied;
        LevelGeneration.Generated += HandleGenerated;
    }

    private void OnDisable()
    {
        BossController.BossDied -= HandleBossDied;
        LevelGeneration.Generated -= HandleGenerated;
    }

    // A new dungeon was generated: allow the portals to spawn again.
    private void HandleGenerated(LevelGeneration gen)
    {
        if (gen != generator) return;
        StopAllCoroutines();
        spawned = false;
    }

    private void HandleBossDied(BossController boss)
    {
        if (spawned) return;
        spawned = true;
        StartCoroutine(SpawnRoutine(boss));
    }

    private IEnumerator SpawnRoutine(BossController boss)
    {
        // BossController destroys itself after its Death Destroy Delay, so "boss == null" means
        // the death animation has finished and the boss has despawned.
        float waited = 0f;
        while (boss != null && waited < maxWaitForBoss)
        {
            waited += Time.deltaTime;
            yield return null;
        }

        yield return new WaitForSeconds(extraDelayAfterBossGone);

        GeneratedRoom room = GetBossRoom();
        if (room == null)
        {
            Debug.LogWarning("[BossExit] Boss died but no boss room was found in the layout.", this);
            yield break;
        }

        Vector3 centre = GetPortalCentre(room);
        Vector3 offset = Vector3.right * (portalSpacing * 0.5f);

        SpawnPortal(room, centre - offset, lobbySceneName, lobbyTint, lobbyLabel, continueRun: false);

        if (FinalBossUnlocked())
        {
            // All memories found: Next Stage leads to the final boss. The player keeps their progress;
            // mob health isn't raised again (the final bosses use their own health).
            SpawnPortal(room, centre + offset, finalBossSceneName, finalBossTint, finalBossLabel, continueRun: true,
                        mobHealthMultiplier: 1f);
        }
        else
        {
            SpawnPortal(room, centre + offset, nextStageSceneName, nextStageTint, nextStageLabel, continueRun: true,
                        mobHealthMultiplier: mobHealthMultiplierPerLoop);
        }
    }

    /// <summary>True when the player has collected enough memories (all of them by default) for the final boss.</summary>
    private bool FinalBossUnlocked()
    {
        if (memoryDatabase == null || memoryDatabase.Count == 0 || string.IsNullOrEmpty(finalBossSceneName))
            return false;

        int needed = memoriesRequired > 0 ? Mathf.Min(memoriesRequired, memoryDatabase.Count) : memoryDatabase.Count;
        int have = MemoryCollection.CountCollected(memoryDatabase);
        Debug.Log($"[BossExit] Memories {have}/{memoryDatabase.Count} (final boss needs {needed}).", this);
        return have >= needed;
    }

    private GeneratedRoom GetBossRoom()
    {
        RoomNode bossNode = generator.Layout != null ? generator.Layout.boss : null;
        return bossNode != null ? generator.GetRoom(bossNode.gridPos) : null;
    }

    private Vector3 GetPortalCentre(GeneratedRoom room)
    {
        Transform point = room.transform.Find(PortalSpawnPointName);
        if (point != null) return point.position;

        // Room centre (same maths as DungeonManager.RoomCentre).
        Vector3 centre = generator.GridToWorld(room.node.gridPos) + (Vector3)(generator.roomSize * 0.5f);
        centre.z = 0f;
        return centre;
    }

    private void SpawnPortal(GeneratedRoom room, Vector3 position, string scene, Color tint, string label, bool continueRun,
                             float mobHealthMultiplier = 1f)
    {
        if (portalPrefab == null)
        {
            Debug.LogError("[BossExit] No portal prefab assigned.", this);
            return;
        }

        // Parented to the boss room so it is cleaned up if the dungeon is regenerated.
        BossExitPortal portal = Instantiate(portalPrefab, position, Quaternion.identity, room.transform);
        portal.Init(scene, tint, label, continueRun, mobHealthMultiplier);
        portal.PlaySpawn();
    }

    private void OnDrawGizmosSelected()
    {
        LevelGeneration gen = generator != null ? generator : GetComponent<LevelGeneration>();
        if (gen == null || gen.Layout == null || gen.Layout.boss == null) return;

        Vector3 centre = gen.GridToWorld(gen.Layout.boss.gridPos) + (Vector3)(gen.roomSize * 0.5f);
        Vector3 offset = Vector3.right * (portalSpacing * 0.5f);
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(centre - offset, 0.8f);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(centre + offset, 0.8f);
    }
}