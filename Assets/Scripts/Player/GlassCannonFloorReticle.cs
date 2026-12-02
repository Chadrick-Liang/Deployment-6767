using UnityEngine;

/// <summary>
/// Glass Cannon: a slowly rotating target reticle on the player's floor glow while the skill is
/// learned. The reticle is a child of the floor glow, so it gets the same floor squash (it spins
/// flat on the floor) and follows the player. Its colour is taken from the floor glow every frame
/// (lightened a little so the ring reads), it uses the same material and sorting layer, and it
/// hides whenever the glow does (e.g. on death), so the two read as one effect.
/// </summary>
public class GlassCannonFloorReticle : MonoBehaviour
{
    [Header("Skill")]
    [SerializeField] private SkillData skill;
    [Tooltip("Found automatically if empty.")]
    [SerializeField] private PlayerSkillManager skillManager;

    [Header("Renderers")]
    [Tooltip("The player's floor glow the reticle sits on.")]
    [SerializeField] private SpriteRenderer floorGlow;
    [Tooltip("The reticle (target_round_b), a child of the floor glow.")]
    [SerializeField] private SpriteRenderer reticle;

    [Header("Look")]
    [Tooltip("Degrees per second (negative = clockwise).")]
    [SerializeField] private float rotationSpeed = -40f;
    [Tooltip("How much lighter than the glow the reticle is (0 = exact glow colour, 1 = white).")]
    [SerializeField, Range(0f, 1f)] private float lighten = 0.35f;
    [Tooltip("Reticle opacity relative to the glow's opacity.")]
    [SerializeField, Min(0f)] private float alphaScale = 1.8f;
    [Tooltip("Seconds to fade in/out when the skill is gained/lost.")]
    [SerializeField, Min(0f)] private float fadeTime = 0.35f;

    [Header("Audio")]
    [Tooltip("Glass Cannon: plays when the effect turns on (glass clink). Not on a stage load that restores the skill.")]
    [SerializeField] private AudioClip activateSound;
    [Tooltip("Mixer group for the activate sound (Player).")]
    [SerializeField] private UnityEngine.Audio.AudioMixerGroup audioOutput;

    private float visibility; // 0..1 fade
    private bool wasSkillActive;
    private bool checkedOnce;
    private bool clinkPending;

    private void Awake()
    {
        if (reticle != null) reticle.enabled = false;
    }

    private void Update()
    {
        if (reticle == null) return;

        bool skillActive = IsSkillActive();
        // Clink when the skill is gained during play (the first check only records the restored state).
        // Held while time is frozen (skill pick panel) so it plays as the reticle actually appears.
        if (checkedOnce && skillActive && !wasSkillActive)
            clinkPending = true;
        if (!skillActive)
            clinkPending = false;
        if (clinkPending && Time.timeScale > 0f)
        {
            clinkPending = false;
            SfxPlayer.Play(activateSound, transform.position, audioOutput);
        }
        wasSkillActive = skillActive;
        checkedOnce = true;

        bool active = skillActive && (floorGlow == null || (floorGlow.enabled && floorGlow.gameObject.activeInHierarchy));
        float target = active ? 1f : 0f;
        visibility = fadeTime > 0f
            ? Mathf.MoveTowards(visibility, target, Time.deltaTime / fadeTime)
            : target;

        // Death hides the glow instantly; hide the reticle with it.
        if (floorGlow != null && !floorGlow.enabled) visibility = 0f;

        reticle.enabled = visibility > 0.001f;
        if (!reticle.enabled) return;

        reticle.transform.Rotate(0f, 0f, rotationSpeed * Time.deltaTime, Space.Self);

        Color glowColor = floorGlow != null ? floorGlow.color : Color.white;
        Color c = Color.Lerp(glowColor, Color.white, lighten);
        c.a = Mathf.Clamp01(glowColor.a * alphaScale) * visibility;
        reticle.color = c;
    }

    private bool IsSkillActive()
    {
        if (skill == null) return false;
        if (skillManager == null)
        {
            skillManager = GetComponentInParent<PlayerSkillManager>();
            if (skillManager == null) skillManager = FindFirstObjectByType<PlayerSkillManager>();
            if (skillManager == null) return false;
        }
        return skillManager.GetSkillLevel(skill) > 0;
    }
}
