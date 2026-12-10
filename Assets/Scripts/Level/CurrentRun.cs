using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>A skill the player owns during a run, and its level.</summary>
[Serializable]
public struct RunSkillEntry
{
    public SkillData skill;
    public int level;
}

/// <summary>
/// Everything that belongs to one run: the chosen weapon, how many times it has looped,
/// and the player's progress (level, XP, skills, stat levels).
/// Plain serializable data so it can later be written to disk alongside SaveData.
/// </summary>
[Serializable]
public class RunState
{
    public WeaponData weapon;

    // ---- Loop
    /// <summary>0 on the first pass, 1 after the first loop, etc.</summary>
    public int loopCount;
    /// <summary>Multiplier applied to every mob's max health this loop (stage 1 = x1, per the design doc).</summary>
    public float mobHealthMultiplier = 1f;

    // ---- Player progress (only valid once captured at the end of a stage)
    public bool hasPlayerProgress;
    public int level = 1;
    public float currentXP;
    /// <summary>Player HP at the end of the previous stage (-1 = not captured, start at full).</summary>
    public int currentHealth = -1;
    public List<RunSkillEntry> skills = new();
    /// <summary>Indexed by (int)PlayerStatType.</summary>
    public int[] statLevels;

    // ---- Stats
    /// <summary>Kills, damage, loops and skill picks for this run (shown on end-of-run screens).</summary>
    public RunStats stats = new();

    // ---- UI
    /// <summary>Show the "DEPLOYMENT n -> n+1" banner over the player when the next MainMap starts.</summary>
    public bool showRoundBanner;
}

/// <summary>
/// The single owner of the current run's state. Static so it survives scene loads.
///
///   StartNew      - lobby weapon pick, and restart after death (fresh progress, same weapon, loop kept)
///   ResetLoops    - final boss beaten: loop count back to 0
///   CaptureFrom   - right before "Next Stage" loads, snapshots the player
///   AdvanceLoop   - "Next Stage" after a boss: loop count +1, mobs get tougher
///   End           - back to the lobby
///
/// Player components read <see cref="State"/> in Awake/Start. When there is no run, or no
/// progress has been captured yet, they use their Inspector defaults.
/// </summary>
public static class CurrentRun
{
    public static RunState State { get; private set; }
    public static bool Active => State != null;

    /// <summary>
    /// The current run's stats. Starts a run if there is none (e.g. playing MainMap directly), like CaptureFrom.
    /// </summary>
    public static RunStats Stats
    {
        get
        {
            if (State == null) State = NewState();
            return State.stats;
        }
    }

    /// <summary>
    /// Stats of the run that just ended (End, or replaced by StartNew), so screens shown after the run
    /// (release cutscene, lobby) can still read them. Null until a run has ended this session.
    /// </summary>
    public static RunStats LastRunStats { get; private set; }

    // ---- Stat recording (called by MobBase, PlayerHealth, SkillSelectionUI)

    public static void RecordEnemyKilled(bool isBoss)
    {
        if (isBoss) Stats.bossesKilled++;
        else Stats.mobsKilled++;
    }

    public static void RecordDamageDealt(int amount)
    {
        if (amount > 0) Stats.damageDealt += amount;
    }

    public static void RecordDamageTaken(int amount)
    {
        if (amount > 0) Stats.damageTaken += amount;
    }

    public static void RecordSkillTaken(SkillData skill, int newLevel)
    {
        if (skill != null) Stats.skillsTaken.Add(new SkillPick { skill = skill, level = newLevel });
    }

    /// <summary>Stops the run clock. <paramref name="won"/>: the Director was killed (false = the player died).</summary>
    public static void FinishRun(bool won)
    {
        RunStats stats = Stats;
        if (stats.finished) return;
        stats.finished = true;
        stats.won = won;
        Debug.Log($"[CurrentRun] Run {(won ? "won" : "lost")} in {stats.FormattedRunTime}.");
    }

    private static void ArchiveStats()
    {
        if (State != null)
        {
            LastRunStats = State.stats.Clone();
            Debug.Log($"[CurrentRun] Run ended. {LastRunStats}");
        }
    }

    // The loop count survives deaths, new runs and quitting (saved in SaveData): only beating the final boss
    // resets it (ResetLoops). Mob health does not: every new run starts at x1 and climbs with the loops cleared in that run.
    private static int KeptLoopCount
    {
        get => SaveManager.GetOrCreate().Data.loopCount;
        set
        {
            SaveManager save = SaveManager.GetOrCreate();
            if (save.Data.loopCount == value) return;
            save.Data.loopCount = value;
            save.SaveGame();
        }
    }

    private static RunState NewState(WeaponData weapon = null) => new RunState
    {
        weapon = weapon,
        loopCount = KeptLoopCount,
    };

    /// <summary>The run's weapon, or null if none was picked (e.g. playing MainMap directly).</summary>
    public static WeaponData Weapon => State?.weapon;

    public static int LoopCount => State?.loopCount ?? 0;
    public static float MobHealthMultiplier => State?.mobHealthMultiplier ?? 1f;

    /// <summary>Player progress carried over from the previous stage, or null on a fresh run.</summary>
    public static RunState PlayerProgress =>
        State != null && State.hasPlayerProgress ? State : null;

    /// <summary>Begins a fresh run. Pass null to keep the current run's weapon (restart).</summary>
    public static void StartNew(WeaponData weapon = null)
    {
        WeaponData keepWeapon = weapon != null ? weapon : Weapon;
        ArchiveStats();
        State = NewState(keepWeapon);   // keeps the loop count (see ResetLoops)
        MemoryCollection.ResetAll();   // memories only count within one run
        Debug.Log($"[CurrentRun] New run ({(keepWeapon != null ? keepWeapon.name : "default weapon")}), loop {State.loopCount}.");
    }

    /// <summary>Snapshots the progress of the player rooted at <paramref name="playerRoot"/>.</summary>
    public static void CaptureFrom(Transform playerRoot)
    {
        if (State == null)
            State = NewState();   // started straight in MainMap without the lobby

        if (playerRoot == null)
            return;

        PlayerExperience experience = playerRoot.GetComponentInChildren<PlayerExperience>();
        if (experience != null)
        {
            State.level = experience.Level;
            State.currentXP = experience.CurrentXP;
        }

        PlayerHealth health = playerRoot.GetComponentInChildren<PlayerHealth>();
        State.currentHealth = health != null ? health.Current : -1;

        State.skills.Clear();
        PlayerSkillManager skillManager = playerRoot.GetComponentInChildren<PlayerSkillManager>();
        if (skillManager != null)
        {
            foreach (KeyValuePair<SkillData, int> pair in skillManager.SkillLevels)
                State.skills.Add(new RunSkillEntry { skill = pair.Key, level = pair.Value });
        }

        PlayerStats playerStats = playerRoot.GetComponentInChildren<PlayerStats>();
        if (playerStats != null)
        {
            Array statTypes = Enum.GetValues(typeof(PlayerStatType));
            State.statLevels = new int[statTypes.Length];
            foreach (PlayerStatType stat in statTypes)
                State.statLevels[(int)stat] = playerStats.GetBaseLevel(stat);   // lobby upgrades are re-added each stage
        }
        else
        {
            State.statLevels = null;
        }

        State.hasPlayerProgress = true;
        Debug.Log($"[CurrentRun] Saved level {State.level}, {State.currentHealth} HP, {State.skills.Count} skill(s).");
    }

    /// <summary>Call when the player loops back after a boss. 1.5 = each loop adds +50% of base mob health (x1, x1.5, x2...).</summary>
    public static void AdvanceLoop(float mobHealthMultiplierPerLoop)
    {
        if (State == null)
            State = NewState();

        State.loopCount++;
        State.stats.loopsCleared++;
        // Linear per stage, as in the design doc: with 1.5 per loop, stage 1 = x1, stage 2 = x1.5,
        // stage 3 = x2 (each loop adds the same step instead of compounding 1.5, 2.25, 3.4...).
        // Counted from this run's start (x1 after a death), not from the kept loop count.
        float step = Mathf.Max(0f, mobHealthMultiplierPerLoop - 1f);
        State.mobHealthMultiplier += step;

        KeptLoopCount = State.loopCount;   // saved to disk
        Debug.Log($"[CurrentRun] Loop {State.loopCount}: mob health x{State.mobHealthMultiplier:0.##}");
    }

    /// <summary>Asks the next MainMap to show the round banner above the player (RoundBanner).</summary>
    public static void QueueRoundBanner()
    {
        if (State != null) State.showRoundBanner = true;
    }

    /// <summary>True once after QueueRoundBanner; clears the request.</summary>
    public static bool ConsumeRoundBanner()
    {
        if (State == null || !State.showRoundBanner) return false;
        State.showRoundBanner = false;
        return true;
    }

    /// <summary>Scales a base health value by the current loop multiplier (at least 1).</summary>
    public static int ScaleMobHealth(int baseHealth) =>
        Mathf.Max(1, Mathf.RoundToInt(baseHealth * MobHealthMultiplier));

    /// <summary>Ends the run (back to the lobby). The loop count is kept; see ResetLoops.</summary>
    public static void End()
    {
        ArchiveStats();
        State = null;
    }

    /// <summary>Back to loop 0 (first pass, normal mob health). Only beating the final boss does this.</summary>
    public static void ResetLoops()
    {
        KeptLoopCount = 0;   // saved to disk
        if (State != null)
        {
            State.loopCount = 0;
            State.mobHealthMultiplier = 1f;
        }
        Debug.Log("[CurrentRun] Loop count reset (final boss beaten).");
    }

    // Statics survive between Play sessions when domain reload is off; start each Play fresh.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay()
    {
        State = null;   // the loop count lives in the save file, so it is not reset here
        LastRunStats = null;
    }
}
