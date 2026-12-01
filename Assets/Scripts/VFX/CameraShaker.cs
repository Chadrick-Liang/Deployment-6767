using UnityEngine;

/// <summary>
/// Screen shake that sits on top of RoomCamera. Call CameraShaker.Shake(0..1) from anywhere;
/// the component adds itself to the main camera the first time it's needed.
/// It runs after RoomCamera, so room transitions still move the camera normally.
/// </summary>
[DefaultExecutionOrder(1000)]
public class CameraShaker : MonoBehaviour
{
    [Tooltip("Largest offset in world units at full shake.")]
    [SerializeField] private float maxOffset = 0.35f;
    [Tooltip("How fast the shake wobbles.")]
    [SerializeField] private float frequency = 25f;
    [Tooltip("How much shake is lost per second.")]
    [SerializeField] private float decay = 1.8f;

    private static CameraShaker instance;

    private float trauma;
    private Vector3 lastOffset;
    private Vector3 lastWritten;
    private bool hasWritten;

    /// <summary>Adds shake (0 = none, 1 = strongest). Overlapping calls keep the strongest.</summary>
    public static void Shake(float amount)
    {
        if (amount <= 0f) return;
        if (instance == null)
        {
            Camera cam = Camera.main;
            if (cam == null) return;
            instance = cam.GetComponent<CameraShaker>();
            if (instance == null) instance = cam.gameObject.AddComponent<CameraShaker>();
        }
        instance.trauma = Mathf.Clamp01(Mathf.Max(instance.trauma, amount));
    }

    private void Awake() { instance = this; }

    private void OnDestroy() { if (instance == this) instance = null; }

    private void LateUpdate()
    {
        Vector3 pos = transform.position;
        // If nobody else moved the camera since last frame, remove our old offset; otherwise keep their new position.
        Vector3 basePos = hasWritten && pos == lastWritten ? pos - lastOffset : pos;

        Vector3 offset = Vector3.zero;
        if (trauma > 0f)
        {
            float strength = trauma * trauma * maxOffset;
            float t = Time.time * frequency;
            offset = new Vector3((Mathf.PerlinNoise(t, 0.31f) * 2f - 1f) * strength,
                                 (Mathf.PerlinNoise(0.73f, t) * 2f - 1f) * strength, 0f);
            trauma = Mathf.Max(0f, trauma - decay * Time.deltaTime);
        }

        transform.position = basePos + offset;
        lastOffset = offset;
        lastWritten = transform.position;
        hasWritten = true;
    }
}
