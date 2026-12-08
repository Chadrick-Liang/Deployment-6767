using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// Plays random taunt lines during the final boss fight.
///
/// Taunting starts only once the fight has begun (FinalBossEncounter.onFightStarted, which fires after the
/// intro animation has finished) and stops when the fight is won. Lines never overlap: the gap is counted
/// from the end of the previous line. Every line plays once before any line repeats, and the same line
/// never plays twice in a row.
///
/// The timer runs on game time, so it waits while the game is paused or the skill picker is open.
///
/// Setup: put this next to FinalBossEncounter (or assign it), drag the voice clips into Taunts and set
/// Output to the GameMixer's Voice group.
/// </summary>
public class FinalBossTaunts : MonoBehaviour
{
    [Header("References")]
    [Tooltip("The fight to follow. Empty = the FinalBossEncounter on this object, or the first one in the scene.")]
    [SerializeField] private FinalBossEncounter encounter;

    [Header("Lines")]
    [Tooltip("Taunt voice clips. Empty slots are ignored.")]
    [SerializeField] private AudioClip[] taunts;
    [Tooltip("Mixer group the lines play through (GameMixer > Voice).")]
    [SerializeField] private AudioMixerGroup output;

    [Header("Timing")]
    [Tooltip("Seconds after the intro ends before the first taunt.")]
    [SerializeField, Min(0f)] private float firstTauntDelay = 4f;
    [Tooltip("Shortest gap between the end of one line and the start of the next.")]
    [SerializeField, Min(0f)] private float minGap = 10f;
    [Tooltip("Longest gap between the end of one line and the start of the next.")]
    [SerializeField, Min(0f)] private float maxGap = 20f;
    [Tooltip("Chance (0-1) that a taunt actually plays when its turn comes; lower = less predictable.")]
    [SerializeField, Range(0f, 1f)] private float playChance = 1f;

    [Header("On Victory")]
    [Tooltip("Fade-out time for a line that is still playing when the fight is won.")]
    [SerializeField, Min(0f)] private float cutFadeOnVictory = 0.3f;

    private readonly List<AudioClip> bag = new List<AudioClip>();
    private AudioClip lastPlayed;
    private AudioSource current;
    private Coroutine loop;

    private void Awake()
    {
        if (encounter == null) encounter = GetComponent<FinalBossEncounter>();
        if (encounter == null) encounter = FindFirstObjectByType<FinalBossEncounter>();
    }

    private void OnEnable()
    {
        if (encounter == null)
        {
            Debug.LogWarning("[FinalBossTaunts] No FinalBossEncounter found, so no taunts will play.", this);
            return;
        }

        encounter.onFightStarted.AddListener(StartTaunting);
        encounter.onFightCompleted.AddListener(StopTaunting);

        // Enabled after the intro already finished: start straight away.
        if (encounter.CurrentPhase > 0 && !encounter.Completed) StartTaunting();
    }

    private void OnDisable()
    {
        if (encounter != null)
        {
            encounter.onFightStarted.RemoveListener(StartTaunting);
            encounter.onFightCompleted.RemoveListener(StopTaunting);
        }
        StopTaunting();
    }

    /// <summary>Starts the taunt loop (called when the fight begins). Safe to call twice.</summary>
    public void StartTaunting()
    {
        if (loop != null || !HasAnyClip()) return;
        loop = StartCoroutine(TauntLoop());
    }

    /// <summary>Stops the loop and fades out a line that is still playing (called when the fight is won).</summary>
    public void StopTaunting()
    {
        if (loop != null)
        {
            StopCoroutine(loop);
            loop = null;
        }

        if (current != null) SfxPlayer.Cut(current, Mathf.Max(0.01f, cutFadeOnVictory));
        current = null;
    }

    private IEnumerator TauntLoop()
    {
        yield return new WaitForSeconds(firstTauntDelay);

        while (encounter == null || !encounter.Completed)
        {
            // Hold the line while the game is frozen (pause menu, skill picker) or loading the next scene.
            while (Time.timeScale <= 0f || PauseController.IsPaused || SkillSelectionUI.IsSelecting || SceneTransition.IsLoading)
                yield return null;

            if (Random.value <= playChance)
            {
                AudioClip clip = NextClip();
                if (clip == null) break;

                current = SfxPlayer.Play(clip, transform.position, output);
                lastPlayed = clip;

                // Wait for the line to finish (game time, so a pause mid-line doesn't start the gap early).
                yield return new WaitForSeconds(clip.length);
                current = null;
            }

            float lo = Mathf.Min(minGap, maxGap), hi = Mathf.Max(minGap, maxGap);
            yield return new WaitForSeconds(Random.Range(lo, hi));
        }

        loop = null;
    }

    /// <summary>Shuffle bag: every line once before any repeats, and never the same line twice in a row.</summary>
    private AudioClip NextClip()
    {
        if (bag.Count == 0)
        {
            foreach (AudioClip c in taunts)
                if (c != null) bag.Add(c);
            if (bag.Count == 0) return null;
        }

        int index = Random.Range(0, bag.Count);
        if (bag.Count > 1 && bag[index] == lastPlayed)
            index = (index + 1 + Random.Range(0, bag.Count - 1)) % bag.Count;

        AudioClip pick = bag[index];
        bag.RemoveAt(index);
        return pick;
    }

    private bool HasAnyClip()
    {
        if (taunts == null) return false;
        foreach (AudioClip c in taunts)
            if (c != null) return true;
        return false;
    }
}
