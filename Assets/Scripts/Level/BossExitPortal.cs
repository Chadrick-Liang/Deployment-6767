using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

/// <summary>
/// One teleporter platform. The BossRoomExit spawner creates two of these after the boss dies.
/// Flow: spawn-in animation  ->  player walks into range  ->  press E  ->  teleport animation  ->  load scene.
///
/// ANIMATIONS: each animation is optional and works by firing an Animator trigger whose name you type
/// in the Inspector. If a trigger name is left empty (or the Animator / parameter is missing) that
/// animation falls back to a simple code-driven placeholder, so the portal always works.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class BossExitPortal : MonoBehaviour
{
    // Shared across both portals so only one can be used.
    private static bool transitioning;

    [Header("References")]
    [SerializeField] private SpriteRenderer portalRenderer;
    [Tooltip("Child object shown while the player is in range (e.g. a world-space 'Press E' text).")]
    [SerializeField] private GameObject promptObject;
    [Tooltip("Optional. Text on the prompt object; filled in by the spawner.")]
    [SerializeField] private TMP_Text promptText;
    [SerializeField] private string playerTag = "Player";
    [Tooltip("2D point light under the portal. Takes the spawner's tint so the floor glows red/blue; the sprite itself stays untinted.")]
    [SerializeField] private Light2D floorGlow;

    // ------------------------------------------------------------------ SPAWN-IN
    [Header("Spawn-in animation")]
    [Tooltip("Animator on the portal (usually on the same object or the sprite child). " +
             "Needs a Trigger parameter matching 'Spawn Trigger'. Leave empty to use the placeholder flash.")]
    [SerializeField] private Animator portalAnimator;
    [Tooltip("Name of the Animator Trigger that plays the spawn-in animation. Empty = placeholder.")]
    [SerializeField] private string spawnTrigger = "Spawn";
    [Tooltip("Length of your spawn animation in seconds. The portal can't be used until this has passed. " +
             "(Also used as the length of the placeholder flash.)")]
    [SerializeField] private float spawnDuration = 0.8f;
    [Tooltip("Placeholder only: how many times the portal blinks while it scales up.")]
    [SerializeField] private int flashCount = 4;
    [Tooltip("Placeholder only.")]
    [SerializeField] private Color flashColor = Color.white;
    [Tooltip("Fires when the spawn-in starts. Hook up sounds / particles here.")]
    [SerializeField] private UnityEvent onSpawnStarted;

    // ------------------------------------------------------------------ TELEPORT
    [Header("Teleport animation")]
    [Tooltip("Trigger on the PORTAL's Animator played when the player presses E. Empty = placeholder pulse.")]
    [SerializeField] private string portalTeleportTrigger = "Teleport";
    [Tooltip("Trigger on the PLAYER's Animator (found automatically on the player or its children) played when " +
             "the player presses E. Empty = placeholder spin + shrink. The player's Animator Controller needs this Trigger parameter.")]
    [SerializeField] private string playerTeleportTrigger = "TeleportOut";
    [Tooltip("Pause between pressing E and the scene actually changing. Set this to the length of your teleport animation.")]
    [SerializeField] private float teleportDelay = 1.2f;
    [Tooltip("Placeholder only.")]
    [SerializeField] private float playerSpinSpeed = 720f;
    [Tooltip("Fires when the teleport starts (the moment E is pressed). Hook up sounds / particles here.")]
    [SerializeField] private UnityEvent onTeleportStarted;

    private string destinationScene;
    private bool continueRun;
    private float mobHealthMultiplierPerLoop = 1f;
    private Color baseColor = Color.white;
    private Vector3 baseScale;
    private float glowIntensity;

    private bool usesSpawnAnimation;
    private bool ready;
    private bool used;
    private bool playerInRange;
    private Transform playerRoot;

    // ------------------------------------------------------------ setup

    private void Awake()
    {
        transitioning = false;

        if (portalRenderer == null)
            portalRenderer = GetComponentInChildren<SpriteRenderer>();
        if (portalAnimator == null)
            portalAnimator = GetComponentInChildren<Animator>();
        if (floorGlow == null)
            floorGlow = GetComponentInChildren<Light2D>(true);
        if (floorGlow != null)
        {
            glowIntensity = floorGlow.intensity;
            floorGlow.intensity = 0f;   // fades in with the spawn
        }

        GetComponent<Collider2D>().isTrigger = true;

        baseScale = transform.localScale;
        usesSpawnAnimation = portalAnimator != null && !string.IsNullOrEmpty(spawnTrigger);

        // Keep the portal invisible until its spawn-in starts.
        if (usesSpawnAnimation)
        {
            if (portalRenderer != null) portalRenderer.enabled = false;   // your animation takes over from here
        }
        else
        {
            transform.localScale = Vector3.zero;                          // placeholder grows from nothing
        }

        if (promptObject != null)
            promptObject.SetActive(false);
    }

    /// <summary>
    /// Called by the spawner right after Instantiate. Empty scene name = next scene in Build Settings.
    /// continueRun = true: loop the run (player keeps level, XP, skills and stats; mob health is
    /// multiplied by mobHealthMultiplier). false: end the run (lobby).
    /// </summary>
    public void Init(string sceneName, Color tint, string label, bool continueRun = false, float mobHealthMultiplier = 1f)
    {
        destinationScene = sceneName;
        this.continueRun = continueRun;
        mobHealthMultiplierPerLoop = mobHealthMultiplier;
        // The sprite keeps its own colours; the tint goes into the floor glow instead.
        if (floorGlow != null)
            floorGlow.color = tint;
        if (promptText != null)
            promptText.text = label;
    }

    public void PlaySpawn()
    {
        StartCoroutine(SpawnRoutine());
    }

    // ------------------------------------------------------------ spawn-in

    private IEnumerator SpawnRoutine()
    {
        onSpawnStarted?.Invoke();

        // ---- Animator path
        if (usesSpawnAnimation)
        {
            if (portalRenderer != null) portalRenderer.enabled = true;

            if (TryFireTrigger(portalAnimator, spawnTrigger))
            {
                float a = 0f;
                while (a < spawnDuration)
                {
                    a += Time.deltaTime;
                    SetGlow(Mathf.Clamp01(a / spawnDuration));
                    yield return null;
                }
                FinishSpawn();
                yield break;
            }

            // Trigger missing on the controller: fall back to the placeholder below.
            transform.localScale = Vector3.zero;
        }

        // ---- Placeholder path: grow in while blinking
        float t = 0f;
        int blinkSteps = Mathf.Max(1, flashCount) * 2;

        while (t < spawnDuration)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / spawnDuration);

            transform.localScale = baseScale * Mathf.SmoothStep(0f, 1f, k);
            bool flashOn = Mathf.FloorToInt(k * blinkSteps) % 2 == 0;
            if (portalRenderer != null)
                portalRenderer.color = flashOn ? flashColor : baseColor;
            SetGlow(flashOn ? k * 1.5f : k);   // glow blinks and builds up

            yield return null;
        }

        transform.localScale = baseScale;
        if (portalRenderer != null)
            portalRenderer.color = baseColor;
        SetGlow(1f);

        FinishSpawn();
    }

    private void FinishSpawn()
    {
        ready = true;
        RefreshPrompt();
    }

    // ------------------------------------------------------------ interaction

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!TryGetPlayerRoot(other, out Transform root))
            return;

        playerInRange = true;
        playerRoot = root;
        RefreshPrompt();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!TryGetPlayerRoot(other, out _))
            return;

        playerInRange = false;
        RefreshPrompt();
    }

    private bool TryGetPlayerRoot(Collider2D other, out Transform root)
    {
        // Works whether the collider is on the player root or on a child.
        Rigidbody2D rb = other.attachedRigidbody;
        Transform candidate = rb != null ? rb.transform : other.transform;

        root = candidate;
        return other.CompareTag(playerTag) || candidate.CompareTag(playerTag);
    }

    private void RefreshPrompt()
    {
        if (promptObject != null)
            promptObject.SetActive(ready && playerInRange && !used);
    }

    private void Update()
    {
        if (!ready || used || transitioning || !playerInRange)
            return;

        if (PauseController.BlockGameplayInput)
            return;

        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            StartCoroutine(TeleportRoutine());
    }

    // ------------------------------------------------------------ teleport + scene change

    private IEnumerator TeleportRoutine()
    {
        Animator playerAnimator = null;
        Transform playerBodyTransform;
        Transform playerWeaponTransform = playerRoot.transform.Find("Weapon");
        GameObject playerBody;
        GameObject playerWeapon;

        if (playerWeaponTransform != null)
            {
                playerWeapon = playerWeaponTransform.gameObject;
                playerWeapon.SetActive(false);
            }
        used = true;
        transitioning = true;
        RefreshPrompt();
        onTeleportStarted?.Invoke();
        
        

        // Lock the player so they can't move, dash or shoot during the animation.
        if (playerRoot != null)
        {
            PlayerMovement movement = playerRoot.GetComponent<PlayerMovement>();
            if (movement != null) movement.enabled = false;   // its OnDisable also zeroes velocity

            PlayerHealth health = playerRoot.GetComponent<PlayerHealth>();
            if (health != null) health.SetInvulnerable(true);

            WeaponShoot weapon = playerRoot.GetComponentInChildren<WeaponShoot>();
            if (weapon != null) weapon.enabled = false;

            playerBodyTransform = playerRoot.transform.Find("Body");
            if (playerBodyTransform != null)
            {
                playerBody = playerBodyTransform.gameObject;
                playerAnimator = playerBody.GetComponent<Animator>();
            }
        }

        // Fire the Animator triggers. Anything that doesn't fire gets the placeholder instead.
        bool portalAnimated = TryFireTrigger(portalAnimator, portalTeleportTrigger);
        bool playerAnimated = TryFireTrigger(playerAnimator, playerTeleportTrigger);

        Vector3 startPos = playerRoot != null ? playerRoot.position : Vector3.zero;
        Vector3 startScale = playerRoot != null ? playerRoot.localScale : Vector3.one;
        Vector3 targetPos = transform.position;

        float t = 0f;
        while (t < teleportDelay)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / teleportDelay);

            if (playerRoot != null)
            {
                if (!playerAnimated)   // placeholder: spin + shrink
                {
                    playerRoot.localScale = Vector3.Lerp(startScale, Vector3.zero, k * k);
                    playerRoot.Rotate(0f, 0f, playerSpinSpeed * Time.deltaTime);
                }
            }

            if (!portalAnimated && portalRenderer != null)   // placeholder: pulse
                portalRenderer.color = Color.Lerp(baseColor, flashColor, Mathf.PingPong(t * 6f, 1f));
            SetGlow(1f + Mathf.PingPong(t * 6f, 1f) * (1f + k));   // glow pulses brighter as the teleport charges

            yield return null;
        }

        LoadDestination();
    }

    private void LoadDestination()
    {
        if (continueRun)
        {
            CurrentRun.CaptureFrom(playerRoot);
            CurrentRun.AdvanceLoop(mobHealthMultiplierPerLoop);
        }
        else
        {
            CurrentRun.End();
        }

        if (!string.IsNullOrEmpty(destinationScene))
        {
            SceneManager.LoadScene(destinationScene);
        }
        else
        {
            // No name given: fall back to the next scene in Build Settings.
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex + 1);
        }
    }

    // ------------------------------------------------------------ helpers

    /// <summary>Sets the floor glow to a multiple of its Inspector intensity.</summary>
    private void SetGlow(float multiplier)
    {
        if (floorGlow != null)
            floorGlow.intensity = glowIntensity * multiplier;
    }

    /// <summary>Fires the trigger if the Animator has a Trigger parameter with that name. Returns true if it fired.</summary>
    private bool TryFireTrigger(Animator target, string triggerName)
    {
        if (target == null || string.IsNullOrEmpty(triggerName) || target.runtimeAnimatorController == null)
            return false;

        foreach (AnimatorControllerParameter p in target.parameters)
        {
            if (p.type == AnimatorControllerParameterType.Trigger && p.name == triggerName)
            {
                target.ResetTrigger(triggerName);
                target.SetTrigger(triggerName);
                return true;
            }
        }

        Debug.LogWarning($"[BossExitPortal] '{target.name}' has no Trigger parameter named '{triggerName}'. Using the placeholder instead.", this);
        return false;
    }
}