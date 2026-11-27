using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Small ambient light on a door frame that shows the door's state:
/// red while Locked (room in combat), cyan while Open. Fades between the two.
/// Put it on the Door root; it drives the Light2D on a child (created by the setup, "StateLight").
/// Locked doors also pulse gently so they read as "active / blocked".
/// </summary>
[DisallowMultipleComponent]
public class DoorStateLight : MonoBehaviour
{
    public Door door;
    public Light2D stateLight;

    [Header("Colours")]
    public Color lockedColor = new Color(1f, 0.22f, 0.18f, 1f);
    public Color openColor = new Color(0.3f, 0.9f, 1f, 1f);

    [Header("Intensity")]
    public float lockedIntensity = 0.9f;
    public float openIntensity = 0.5f;
    [Range(0f, 1f)] public float lockedPulse = 0.25f;
    public float pulseSpeed = 1.5f;

    [Tooltip("Seconds to fade between states.")]
    public float fadeTime = 0.35f;

    float blend; // 0 = open, 1 = locked

    void Awake()
    {
        if (door == null) door = GetComponent<Door>();
        if (stateLight == null) stateLight = GetComponentInChildren<Light2D>(true);
    }

    void OnEnable()
    {
        if (door != null) blend = door.State == DoorState.Locked ? 1f : 0f;
        Apply();
    }

    void Update()
    {
        if (door == null || stateLight == null) return;
        float target = door.State == DoorState.Locked ? 1f : 0f;
        blend = fadeTime > 0f ? Mathf.MoveTowards(blend, target, Time.deltaTime / fadeTime) : target;
        Apply();
    }

    void Apply()
    {
        if (stateLight == null) return;
        stateLight.color = Color.Lerp(openColor, lockedColor, blend);
        float pulse = 1f - lockedPulse * blend * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseSpeed * Mathf.PI * 2f));
        stateLight.intensity = Mathf.Lerp(openIntensity, lockedIntensity, blend) * pulse;
    }
}
