using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Runs the final boss fight as three phases, one after another:
///
///   Phase 1  every pod powers up, opens and releases one clone      -> ends when every pod has spawned and all clones are dead
///   Phase 2  the phase 2 bosses (the two hands) are switched on     -> ends when all of them are dead
///   Phase 3  the phase 3 boss (the Director) is switched on         -> ends when it is dead -> fight complete
///
/// Put it on an empty object in the FinalBoss scene. Phase 2 and 3 bosses are hidden when the scene starts
/// and only appear when their phase begins; the Director instead stays visible, retracts when the fight starts
/// and descends when phase 3 begins. Leave a phase's list empty to skip it while testing.
/// </summary>
public class FinalBossEncounter : MonoBehaviour
{
    [Header("Start")]
    [Tooltip("Start the fight automatically when the scene loads. Off = call StartFight() yourself.")]
    [SerializeField] private bool startOnSceneLoad = true;
    [Tooltip("Pause after the scene loads before phase 1 begins.")]
    [SerializeField, Min(0f)] private float startDelay = 1.5f;
    [Tooltip("Pause between one phase ending and the next starting.")]
    [SerializeField, Min(0f)] private float delayBetweenPhases = 2f;
    [Tooltip("After the last boss dies, wait up to this many seconds for its death sequence (the Director's Die " +
             "animation and rise off screen) to finish before the fight completes.")]
    [SerializeField, Min(0f)] private float maxDeathSequenceWait = 10f;
    [Tooltip("Optional entrance played before phase 1 (it retracts the Director itself). Empty = no intro.")]
    [SerializeField] private FinalBossIntro intro;
    [Tooltip("Optional scene to load after the fight is successfully completed. Empty = stay in this scene.")]
    [SerializeField] private string nextSceneName = "";
    [Tooltip("This arena's room (Boss type). Its combat starts as the intro begins (like Boss 1/2 when the doors lock) and it is "+
             "cleared when the fight is won, which drives the boss music, boss ambience, seal sound and victory sting (GameAudio). "+
             "Empty = no room events.")]
    [SerializeField] private RoomController room;

    [Header("Phase 1 - Pods")]
    [Tooltip("Every pod in the arena. Each releases one clone (its own timing is set on the pod).")]
    [SerializeField] private List<SpawnPod> pods = new List<SpawnPod>();
    [Tooltip("The Director's ping (eye beam). Each pod is pinged before it powers up. Empty = pods just start.")]
    [SerializeField] private DirectorPodPing podPing;
    [Tooltip("Pause between waking one pod and pinging the next, so they don't open in sync.")]
    [SerializeField, Min(0f)] private float podStagger = 1.2f;
    [Tooltip("Pause after the last clone dies before the pods vent and power down.")]
    [SerializeField, Min(0f)] private float ventDelay = 0.5f;

    [Header("Phase 1 - Last clone")]
    [Tooltip("When only one clone is left (and every pod has opened), it turns this colour and gets faster.")]
    [SerializeField] private Color lastCloneTint = new Color(1f, 0.25f, 0.25f, 1f);
    [SerializeField, Min(0.1f)] private float lastCloneSpeed = 1.35f;
    [Tooltip("Attack cooldown multiplier for the last clone (lower = attacks more often).")]
    [SerializeField, Min(0.1f)] private float lastCloneCooldown = 0.7f;

    [Header("Phase 2 - Hands")]
    [Tooltip("Bosses that fight together in phase 2 (the two hands). All must die to end the phase.")]
    [SerializeField] private List<MobBase> phase2Bosses = new List<MobBase>();

    [Header("Phase 3 - Director")]
    [Tooltip("Boss(es) for the last phase. All must die to win.")]
    [SerializeField] private List<MobBase> phase3Bosses = new List<MobBase>();

    [Header("Events")]
    public UnityEvent onFightStarted = new UnityEvent();
    [Tooltip("Invoked with the phase number (1, 2, 3) when that phase begins.")]
    public UnityEvent<int> onPhaseStarted = new UnityEvent<int>();
    [Tooltip("Invoked with the phase number when that phase is cleared.")]
    public UnityEvent<int> onPhaseCleared = new UnityEvent<int>();
    [Tooltip("Invoked when the last boss dies. Hook up the exit / portal / cutscene here.")]
    public UnityEvent onFightCompleted = new UnityEvent();

    /// <summary>0 before the fight, then 1-3, then 4 once it's won.</summary>
    public int CurrentPhase { get; private set; }
    public bool Completed { get; private set; }

    private bool started;
    private bool lastCloneEnraged;

    // ---------------------------------------------------------------- setup

    private void Awake()
    {
        // Later bosses wait off-screen (inactive) until their phase.
        HideBosses(phase2Bosses);
        HideBosses(phase3Bosses);
    }

    private void Start()
    {
        if (startOnSceneLoad) StartFight();
    }

    /// <summary>Starts the fight (once).</summary>
    public void StartFight()
    {
        if (started) return;
        started = true;
        StartCoroutine(RunFight());
    }

    // ---------------------------------------------------------------- the fight

    private IEnumerator RunFight()
    {
        yield return new WaitForSeconds(startDelay);
        if (room != null) room.BeginCombat(false);   // no doors in this arena: just raises the combat event

        if (intro != null && intro.isActiveAndEnabled)
        {
            yield return intro.Play();   // ends with the Director retracted
        }
        else
        {
            // The Director pulls up out of the way until phase 3.
            foreach (MobBase boss in phase3Bosses)
                if (boss is DirectorBoss director) director.Retract();
        }
        onFightStarted.Invoke();

        yield return RunPhase(1, Phase1Pods());
        yield return RunPhase(2, PhaseBosses(phase2Bosses));
        yield return RunPhase(3, PhaseBosses(phase3Bosses));

        // Dead isn't gone: let the Director finish his Die animation and rise away (he destroys himself after).
        yield return WaitUntilRemoved(phase3Bosses, maxDeathSequenceWait);

        // Killing the Director usually levels the player up: finish the skill pick before the victory sequence.
        while (SkillSelectionUI.IsSelecting)
            yield return null;

        if (intro != null) intro.EndBlackout();   // the room's ambient light comes back

        CurrentPhase = 4;
        Completed = true;
        Debug.Log("[FinalBoss] Fight complete.", this);
        if (room != null) room.CompleteCombat(false);
        onFightCompleted.Invoke();

        if (!string.IsNullOrWhiteSpace(nextSceneName) && Application.CanStreamedLevelBeLoaded(nextSceneName))
        {
            SceneTransition.Load(nextSceneName);
        }
        else if (!string.IsNullOrWhiteSpace(nextSceneName))
        {
            Debug.LogWarning($"Final boss completed, but scene '{nextSceneName}' is not in Build Settings.", this);
        }
    }

    private IEnumerator RunPhase(int number, IEnumerator phase)
    {
        if (number > 1)
        {
            if (intro != null && intro.isActiveAndEnabled && intro.HasTransition(number))
                yield return intro.PhaseTransition(number);   // its own build-up replaces the plain pause
            else
                yield return new WaitForSeconds(delayBetweenPhases);
        }

        CurrentPhase = number;
        Debug.Log($"[FinalBoss] Phase {number} started.", this);
        onPhaseStarted.Invoke(number);

        yield return phase;

        Debug.Log($"[FinalBoss] Phase {number} cleared.", this);
        onPhaseCleared.Invoke(number);
    }

    // ---------------------------------------------------------------- phase 1: pods

    private IEnumerator Phase1Pods()
    {
        // The Director wakes the pods one after another.
        for (int i = 0; i < pods.Count; i++)
        {
            SpawnPod pod = pods[i];
            if (pod == null) continue;
            if (podPing != null && podPing.isActiveAndEnabled)
            {
                yield return podPing.Ping(pod);
                pod.BeginImmediately();
            }
            else pod.Begin();
            if (i < pods.Count - 1 && podStagger > 0f) yield return new WaitForSeconds(podStagger);
        }

        while (!PodsCleared())
        {
            if (!lastCloneEnraged) TryEnrageLastClone();
            yield return null;
        }

        // Every clone is down: the pods vent and power off.
        if (ventDelay > 0f) yield return new WaitForSeconds(ventDelay);
        var venting = new List<Coroutine>();
        foreach (SpawnPod pod in pods)
            if (pod != null) venting.Add(pod.StartCoroutine(pod.VentAndPowerDown()));
        foreach (Coroutine c in venting) yield return c;
    }

    /// <summary>Once every pod has released its clone and only one is still alive, that one enrages.</summary>
    private void TryEnrageLastClone()
    {
        PlayerCloneMob last = null;
        int alive = 0, released = 0;
        foreach (SpawnPod pod in pods)
        {
            if (pod == null) continue;
            if (!pod.HasSpawned) { if (pod.Running) return; continue; }
            released++;
            if (IsAlive(pod.SpawnedMob)) { alive++; last = pod.SpawnedMob as PlayerCloneMob; }
        }
        if (released < 2 || alive != 1 || last == null) return;

        lastCloneEnraged = true;
        last.Enrage(lastCloneTint, lastCloneSpeed, lastCloneCooldown);
        CameraShaker.Shake(0.2f);
    }

    /// <summary>Every pod has released its clone (or can't any more) and every clone is dead.</summary>
    private bool PodsCleared()
    {
        foreach (SpawnPod pod in pods)
        {
            if (pod == null) continue;
            if (!pod.HasSpawned)
            {
                if (pod.Running) return false;   // still powering up / opening
                continue;                        // stopped or misconfigured: don't block the fight on it
            }
            if (IsAlive(pod.SpawnedMob)) return false;
        }
        return true;
    }

    // ---------------------------------------------------------------- phases 2 and 3: bosses

    /// <summary>Switches the bosses on and waits until all of them are dead. Skipped if the list is empty.</summary>
    private IEnumerator PhaseBosses(List<MobBase> bosses)
    {
        foreach (MobBase boss in bosses)
        {
            if (boss == null) continue;
            boss.gameObject.SetActive(true);
            boss.ToggleAI = true;
        }

        while (AnyAlive(bosses)) yield return null;
    }

    private static void HideBosses(List<MobBase> bosses)
    {
        foreach (MobBase boss in bosses)
        {
            if (boss == null) continue;
            boss.ToggleAI = false;
            if (boss is DirectorBoss) continue;   // stays in the scene; it retracts and descends with its own animations
            boss.gameObject.SetActive(false);
        }
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Waits until every boss in the list has been destroyed, or <paramref name="timeout"/> seconds pass.</summary>
    private static IEnumerator WaitUntilRemoved(List<MobBase> bosses, float timeout)
    {
        float waited = 0f;
        while (waited < timeout && AnyRemaining(bosses))
        {
            waited += Time.deltaTime;
            yield return null;
        }
    }

    private static bool AnyRemaining(List<MobBase> mobs)
    {
        foreach (MobBase m in mobs)
            if (m != null && m.gameObject.activeInHierarchy) return true;   // destroyed objects compare equal to null
        return false;
    }

    private static bool AnyAlive(List<MobBase> mobs)
    {
        foreach (MobBase m in mobs)
            if (IsAlive(m)) return true;
        return false;
    }

    // Destroyed (null) or dead both count as gone.
    private static bool IsAlive(MobBase mob) => mob != null && !mob.IsDead;
}
