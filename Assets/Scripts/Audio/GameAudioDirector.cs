using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Serialization;

/// <summary>
/// Scene-wide audio, driven by the AudioMixer.
///   - The music track changes with the game state (exploring / fighting mobs / boss / game over), crossfaded.
///   - The mixer snapshot changes with it (Explore / Combat / Boss / GameOver). Group levels, the Duck Volume
///     on the Background group and the SFX send level are set per snapshot in the Audio Mixer window;
///     this script only switches between snapshots.
///   - Room sounds (doors lock/unlock, boss seal, room cleared) play once per room, not once per door.
/// Listens to the OnCombatStarted / OnRoomCleared room events and to the player's death.
/// </summary>
public class GameAudioDirector : MonoBehaviour
{
    public enum MusicState { Explore, Combat, Boss, GameOver }

    [Header("Room Events")]
    [SerializeField] private RoomEvent combatStarted;
    [SerializeField] private RoomEvent roomCleared;

    [Header("Mixer Snapshots")]
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private string exploreSnapshot = "Explore";
    [Tooltip("Fighting normal enemies.")]
    [SerializeField] private string combatSnapshot = "Combat";
    [SerializeField] private string bossSnapshot = "Boss";
    [SerializeField] private string gameOverSnapshot = "GameOver";
    [Tooltip("Seconds to blend from one snapshot to the next.")]
    [SerializeField, Min(0f)] private float snapshotTransitionTime = 1.5f;

    [Header("Mixer Groups")]
    [Tooltip("Mixer group for the exploration and game over tracks (Idle Music).")]
    [SerializeField] private AudioMixerGroup musicOutput;
    [Tooltip("Mixer group for the mob and boss combat tracks (Battle Music). Empty = same as Music Output.")]
    [SerializeField] private AudioMixerGroup battleMusicOutput;
    [SerializeField] private AudioMixerGroup ambientOutput;
    [SerializeField] private AudioMixerGroup environmentOutput;

    [Header("Music")]
    [Tooltip("Background track while exploring.")]
    [SerializeField] private AudioClip explorationMusic;
    [Tooltip("Volume of the exploration track (0-1). Lets a loud track (e.g. the lobby's) sit at the same level as the others " +
             "so footsteps and other sounds aren't buried. 1 = as imported.")]
    [SerializeField, Range(0f, 1f)] private float explorationMusicVolume = 1f;
    [Tooltip("Track while fighting normal enemies. Empty = keep the exploration track (the Combat snapshot still applies).")]
    [FormerlySerializedAs("combatMusic")]
    [SerializeField] private AudioClip mobCombatMusic;
    [Tooltip("Track during boss fights. Empty = keep the current track (the Boss snapshot still applies).")]
    [SerializeField] private AudioClip bossMusic;
    [Tooltip("One-shot sting when a boss is defeated.")]
    [SerializeField] private AudioClip bossVictorySting;
    [Tooltip("Plays when the player dies. Empty = keep the current track (the GameOver snapshot still applies).")]
    [SerializeField] private AudioClip gameOverMusic;
    [Tooltip("Seconds for the old track to fade out (then it pauses and resumes from there next time). Keep short for a hard cut.")]
    [SerializeField, Min(0f)] private float fadeOutTime = 0.2f;
    [Tooltip("Seconds for the new track to fade in.")]
    [SerializeField, Min(0f)] private float fadeInTime = 0.4f;

    [Header("Ambience")]
    [Tooltip("Loops that play together ONLY while exploring (Ambient group). They pause during fights and continue where they left off. " +
             "For random one-off sounds while exploring, use the Ambient Sound Emitter on this object.")]
    [SerializeField] private AudioClip[] explorationAmbience;
    [Tooltip("Extra ambience loop layered in while fighting the boss (rumbling machinery, fire...).")]
    [SerializeField] private AudioClip bossRoomAmbience;

    [Header("Room Sounds")]
    [Tooltip("Optional extra layer when the boss arena locks (the door's own Lock Sound already plays).")]
    [SerializeField] private AudioClip bossDoorSealSound;
    [Tooltip("Doors unlock when a room is cleared.")]
    [SerializeField] private AudioClip doorsUnlockSound;
    [Tooltip("Jingle when a normal room is cleared.")]
    [SerializeField] private AudioClip roomClearedSound;

    public MusicState State { get; private set; } = MusicState.Explore;

    private readonly Dictionary<AudioClip, AudioSource> tracks = new Dictionary<AudioClip, AudioSource>();
    private readonly Dictionary<AudioSource, Coroutine> fades = new Dictionary<AudioSource, Coroutine>();
    private AudioSource currentTrack;
    private readonly List<AudioSource> ambienceLoops = new List<AudioSource>();
    private AudioMixerGroup BattleOutput => battleMusicOutput != null ? battleMusicOutput : musicOutput;
    private AudioSource bossAmbience;
    private Coroutine afterStingRoutine;
    private PlayerHealth playerHealth;

    private void OnEnable()
    {
        if (combatStarted != null) combatStarted.Register(OnCombatStarted);
        if (roomCleared != null) roomCleared.Register(OnRoomCleared);
    }

    private void OnDisable()
    {
        if (combatStarted != null) combatStarted.Unregister(OnCombatStarted);
        if (roomCleared != null) roomCleared.Unregister(OnRoomCleared);
        if (playerHealth != null) playerHealth.OnDied.RemoveListener(OnPlayerDied);
    }

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) playerHealth = p.GetComponentInParent<PlayerHealth>();
        if (playerHealth != null) playerHealth.OnDied.AddListener(OnPlayerDied);

        SetState(MusicState.Explore, 0f);
    }

    // ------------------------------------------------------------ room events

    private void OnCombatStarted(RoomController room)
    {
        if (room != null && room.Type == RoomType.Boss)
        {
            PlaySfx(bossDoorSealSound);
            if (bossAmbience == null)
                bossAmbience = SfxPlayer.StartLoop(bossRoomAmbience, transform, ambientOutput);
            SetState(MusicState.Boss);
        }
        else
        {
            SetState(MusicState.Combat);
        }
    }

    private void OnRoomCleared(RoomController room)
    {
        PlaySfx(doorsUnlockSound);

        if (room != null && room.Type == RoomType.Boss)
        {
            SfxPlayer.StopLoop(ref bossAmbience);

            // Mixer goes back to Explore right away; the music pauses for the sting, then the exploration track returns.
            State = MusicState.Explore;
            SetExplorationAmbience(true);
            TransitionToSnapshot(exploreSnapshot, snapshotTransitionTime);
            PlayMusic(null);
            SfxPlayer.Play(bossVictorySting, transform.position, musicOutput);

            if (afterStingRoutine != null) StopCoroutine(afterStingRoutine);
            afterStingRoutine = StartCoroutine(PlayMusicAfter(explorationMusic, bossVictorySting != null ? bossVictorySting.length : 0f));
        }
        else
        {
            PlaySfx(roomClearedSound);
            SetState(MusicState.Explore);
        }
    }

    private void OnPlayerDied()
    {
        SfxPlayer.StopLoop(ref bossAmbience);
        SetState(MusicState.GameOver);
    }

    // ------------------------------------------------------------ state

    /// <summary>Switches the mixer snapshot and the music track for a game state.</summary>
    public void SetState(MusicState state) => SetState(state, snapshotTransitionTime);

    private void SetState(MusicState state, float transitionTime)
    {
        State = state;
        SetExplorationAmbience(state == MusicState.Explore);
        if (afterStingRoutine != null) { StopCoroutine(afterStingRoutine); afterStingRoutine = null; }

        switch (state)
        {
            case MusicState.Explore:
                TransitionToSnapshot(exploreSnapshot, transitionTime);
                PlayMusic(explorationMusic);
                break;
            case MusicState.Combat:
                TransitionToSnapshot(combatSnapshot, transitionTime);
                if (mobCombatMusic != null) PlayMusic(mobCombatMusic, BattleOutput);
                else PlayMusic(explorationMusic);
                break;
            case MusicState.Boss:
                TransitionToSnapshot(bossSnapshot, transitionTime);
                if (bossMusic != null) PlayMusic(bossMusic, BattleOutput);
                break;
            case MusicState.GameOver:
                TransitionToSnapshot(gameOverSnapshot, transitionTime);
                if (gameOverMusic != null) PlayMusic(gameOverMusic);
                break;
        }
    }

    private void TransitionToSnapshot(string snapshotName, float time)
    {
        if (mixer == null || string.IsNullOrEmpty(snapshotName)) return;

        AudioMixerSnapshot snapshot = mixer.FindSnapshot(snapshotName);
        if (snapshot == null)
        {
            Debug.LogWarning($"GameAudioDirector: no snapshot named '{snapshotName}' in mixer '{mixer.name}'.", this);
            return;
        }
        snapshot.TransitionTo(time);

        // SFX volume is player-controlled (exposed param), so the snapshot can't lower it;
        // AudioVolumeSettings applies the Game Over SFX drop instead.
        var volume = GetComponent<AudioVolumeSettings>();
        if (volume != null) volume.SetGameOverDuck(snapshotName == gameOverSnapshot, time);
    }

    // ------------------------------------------------------------ helpers

    private void PlaySfx(AudioClip clip)
    {
        SfxPlayer.Play(clip, transform.position, environmentOutput);
    }

    private IEnumerator PlayMusicAfter(AudioClip clip, float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        afterStingRoutine = null;
        if (State == MusicState.Explore) PlayMusic(clip);
    }

    // ------------------------------------------------------------ music tracks

    /// <summary>
    /// Switches to a track. Every other track fades out quickly and PAUSES, so coming back to it later
    /// continues where it left off instead of restarting. Null pauses all music.
    /// </summary>
    public void PlayMusic(AudioClip clip) => PlayMusic(clip, musicOutput);

    /// <summary>Same as PlayMusic, routed to a specific mixer group.</summary>
    public void PlayMusic(AudioClip clip, AudioMixerGroup output)
    {
        AudioSource next = clip != null ? GetTrack(clip, output) : null;

        foreach (AudioSource src in tracks.Values)
            if (src != next && (src.isPlaying || fades.ContainsKey(src)))
                StartFade(src, 0f, fadeOutTime, true);

        if (next != null)
        {
            if (!next.isPlaying)
            {
                next.volume = 0f;
                if (next.time > 0f) next.UnPause();   // resume where it was paused
                else next.Play();                     // first time: start from the beginning
            }
            StartFade(next, clip == explorationMusic ? explorationMusicVolume : 1f, fadeInTime, false);
        }

        currentTrack = next;
    }

    // One looping source per clip, created on first use, routed to the Music group.
    private AudioSource GetTrack(AudioClip clip, AudioMixerGroup output)
    {
        if (tracks.TryGetValue(clip, out AudioSource src) && src != null)
        {
            src.outputAudioMixerGroup = output;
            return src;
        }

        GameObject go = new GameObject("Music " + clip.name);
        go.transform.SetParent(transform, false);
        src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.loop = true;
        src.playOnAwake = false;
        src.spatialBlend = 0f;
        src.volume = 0f;
        src.ignoreListenerPause = true;   // music keeps playing (dimmed) in the pause menu
        src.outputAudioMixerGroup = output;
        tracks[clip] = src;
        return src;
    }

    // ------------------------------------------------------------ exploration ambience

    /// <summary>Fades the exploration ambience loops in (resuming where they paused) or out (pausing).</summary>
    private void SetExplorationAmbience(bool on)
    {
        if (explorationAmbience == null) return;

        if (on && ambienceLoops.Count == 0)
        {
            foreach (AudioClip clip in explorationAmbience)
            {
                if (clip == null) continue;
                GameObject go = new GameObject("Ambience " + clip.name);
                go.transform.SetParent(transform, false);
                AudioSource src = go.AddComponent<AudioSource>();
                src.clip = clip;
                src.loop = true;
                src.playOnAwake = false;
                src.spatialBlend = 0f;
                src.volume = 0f;
                src.ignoreListenerPause = true;   // background ambience keeps playing in the pause menu
                src.outputAudioMixerGroup = ambientOutput;
                ambienceLoops.Add(src);
            }
        }

        foreach (AudioSource src in ambienceLoops)
        {
            if (src == null) continue;
            if (on)
            {
                if (!src.isPlaying)
                {
                    src.volume = 0f;
                    if (src.time > 0f) src.UnPause();
                    else src.Play();
                }
                StartFade(src, 1f, fadeInTime, false);
            }
            else if (src.isPlaying || fades.ContainsKey(src))
            {
                StartFade(src, 0f, fadeOutTime, true);
            }
        }
    }

    private void StartFade(AudioSource src, float target, float time, bool pauseAtEnd)
    {
        if (fades.TryGetValue(src, out Coroutine running) && running != null) StopCoroutine(running);
        fades[src] = StartCoroutine(Fade(src, target, time, pauseAtEnd));
    }

    // Fades are only for switching tracks (0 <-> 1); loudness itself is the Music mixer group / snapshot.
    // Unscaled time, so it still works while the game is paused on Game Over.
    private IEnumerator Fade(AudioSource src, float target, float time, bool pauseAtEnd)
    {
        float start = src.volume;
        for (float t = 0f; t < time; t += Time.unscaledDeltaTime)
        {
            src.volume = Mathf.Lerp(start, target, t / time);
            yield return null;
        }
        src.volume = target;
        if (pauseAtEnd) src.Pause();
        fades.Remove(src);
    }
}
