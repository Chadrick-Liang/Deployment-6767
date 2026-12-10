using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>One skill pick from the level-up panel, in the order the player took them.</summary>
[Serializable]
public struct SkillPick
{
    public SkillData skill;
    /// <summary>The level the skill reached with this pick (1 = newly learned).</summary>
    public int level;
}

/// <summary>
/// Tallies for one run (lives in <see cref="RunState"/>, so it carries across stages and resets on a new run).
/// Written through the CurrentRun.Record* methods; read via CurrentRun.Stats, or CurrentRun.LastRunStats
/// once the run has ended (game over screen, release cutscene...).
/// </summary>
[Serializable]
public class RunStats
{
    public int mobsKilled;
    /// <summary>Every BossController killed (regular bosses, and each of the final boss's hands and the Director).</summary>
    public int bossesKilled;
    /// <summary>HP actually removed from enemies (overkill not counted).</summary>
    public int damageDealt;
    /// <summary>HP the player actually lost, after defense and Glass Cannon (overkill not counted).</summary>
    public int damageTaken;
    /// <summary>Loops cleared back to back in this run (the saved deployment loop count is CurrentRun.LoopCount).</summary>
    public int loopsCleared;
    /// <summary>Every skill pick, in order. A skill taken to level 3 appears three times.</summary>
    public List<SkillPick> skillsTaken = new();

    /// <summary>Seconds played in MainMap / FinalBoss, not counting pauses (RunTimer).</summary>
    public float runTime;
    /// <summary>Set when the player dies or the Director is killed; the clock stops.</summary>
    public bool finished;
    /// <summary>True if the run finished by killing the Director (false = died or still going).</summary>
    public bool won;

    /// <summary>Run time as "m:ss.ff", or "h:mm:ss" past an hour.</summary>
    public string FormattedRunTime
    {
        get
        {
            TimeSpan t = TimeSpan.FromSeconds(runTime);
            return t.TotalHours >= 1
                ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
                : $"{t.Minutes}:{t.Seconds:00}.{t.Milliseconds / 10:00}";
        }
    }

    public int EnemiesKilled => mobsKilled + bossesKilled;
    public int SkillPickCount => skillsTaken.Count;

    /// <summary>Each skill taken this run and the highest level it reached.</summary>
    public Dictionary<SkillData, int> SkillLevels()
    {
        Dictionary<SkillData, int> levels = new();
        foreach (SkillPick pick in skillsTaken)
        {
            if (pick.skill == null) continue;
            levels[pick.skill] = levels.TryGetValue(pick.skill, out int lvl) ? Mathf.Max(lvl, pick.level) : pick.level;
        }
        return levels;
    }

    public RunStats Clone()
    {
        RunStats copy = (RunStats)MemberwiseClone();
        copy.skillsTaken = new List<SkillPick>(skillsTaken);
        return copy;
    }

    public override string ToString() =>
        $"Kills {EnemiesKilled} ({mobsKilled} mobs, {bossesKilled} bosses), damage dealt {damageDealt}, " +
        $"damage taken {damageTaken}, loops {loopsCleared}, skill picks {SkillPickCount}, time {FormattedRunTime}";
}
