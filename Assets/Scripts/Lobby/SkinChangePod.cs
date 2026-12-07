using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lobby pod where the player changes their colour variant. Stand in its trigger and press E to switch to the next
/// unlocked colour (wraps around). The player recolours instantly and the choice is saved.
/// Variants are unlocked by beating the final boss (see PlayerColorVariants / FinalBossVictory).
///
/// Setup (same as the weapon switch): put this on the pod with a trigger Collider2D, and a child named
/// "Instructions" (or assign Prompt Text) that is shown while the player is in range. If the prompt (or
/// Variant Label) has a TextMeshPro text, it shows the current colour, e.g. "[E] Colour: Crimson (2/4)".
/// </summary>
public class SkinChangePod : MonoBehaviour
{
    [Tooltip("'[E] to ...' prompt shown while the player is in range. If left empty, a child named 'Instructions' is used.")]
    public GameObject promptText;

    [Tooltip("Text that shows the current colour. If empty, the TextMeshPro text inside Prompt Text is used.")]
    public TMP_Text variantLabel;

    [Tooltip("{0} = colour name, {1} = its number, {2} = how many are unlocked.")]
    public string labelFormat = "[E] Colour: {0}  ({1}/{2})";
    [Tooltip("Shown instead while only the starting colour is owned.")]
    public string noneUnlockedText = "Locked";

    [Header("Optional")]
    [Tooltip("Tinted with the selected variant's armor colour (e.g. a light or screen on the pod).")]
    public SpriteRenderer previewTint;
    public AudioSource changeSound;

    private bool playerInRange;

    void Start()
    {
        if (promptText == null)
        {
            Transform t = transform.Find("Instructions");
            if (t != null) promptText = t.gameObject;
            else Debug.LogWarning($"[{GetType().Name}] No prompt assigned on '{name}'.", this);
        }
        if (variantLabel == null && promptText != null)
            variantLabel = promptText.GetComponentInChildren<TMP_Text>(true);

        if (promptText != null) promptText.SetActive(false);
        Refresh();
    }

    void Update()
    {
        if (!playerInRange || PauseController.BlockGameplayInput || Keyboard.current == null) return;
        if (!Keyboard.current.eKey.wasPressedThisFrame) return;
        if (PlayerColorVariants.Unlocked().Count <= 1) return;

        PlayerColorVariants.Cycle(1);
        if (changeSound != null) changeSound.Play();
        Refresh();
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        playerInRange = true;
        Refresh();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        if (!other.CompareTag("Player")) return;
        playerInRange = false;
        Refresh();
    }

    private void Refresh()
    {
        if (promptText != null) promptText.SetActive(playerInRange);

        var unlocked = PlayerColorVariants.Unlocked();
        PlayerColorVariants.Variant selected = PlayerColorVariants.Selected;

        if (variantLabel != null)
        {
            variantLabel.text = unlocked.Count <= 1
                ? noneUnlockedText
                : string.Format(labelFormat, selected.displayName, unlocked.IndexOf(selected) + 1, unlocked.Count);
        }

        if (previewTint != null)
            previewTint.color = selected.armor.recolor ? selected.armor.color : Color.white;
    }

    // ---- testing (right-click the component header in the Inspector, in play mode)

    [ContextMenu("Debug: Unlock Random Colour")]
    private void DebugUnlockRandom()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[SkinChangePod] Enter play mode first."); return; }
        var v = PlayerColorVariants.UnlockRandom();
        Debug.Log(v != null ? $"[SkinChangePod] Unlocked {v.displayName}." : "[SkinChangePod] All colours already unlocked.", this);
        Refresh();
    }

    [ContextMenu("Debug: Unlock All Colours")]
    private void DebugUnlockAll()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[SkinChangePod] Enter play mode first."); return; }
        PlayerColorVariants.UnlockAll();
        Refresh();
    }

    [ContextMenu("Debug: Reset Colour Unlocks")]
    private void DebugReset()
    {
        if (!Application.isPlaying) { Debug.LogWarning("[SkinChangePod] Enter play mode first."); return; }
        PlayerColorVariants.ResetUnlocks();
        Refresh();
    }
}
