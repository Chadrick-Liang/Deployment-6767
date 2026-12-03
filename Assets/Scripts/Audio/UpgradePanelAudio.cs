using LobbyUpgrades;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.UI;

/// <summary>
/// Lobby upgrade panel sounds, in the same style as <see cref="PauseMenuAudio"/>.
/// - Open / close: when the panel is shown / hidden.
/// - Clicks: every Button under the panel (Upgrade, Done) plus the upgrade pads, which are built at runtime.
/// - Purchased: extra sound (coins) when an upgrade is actually bought.
/// - Denied: optional sound when Upgrade is pressed but the tier can't be bought.
/// Sounds go through SfxPlayer, so they aren't cut off when the panel is hidden.
/// Put this on the UpgradePanel object (next to UpgradeTreePanel).
/// </summary>
[RequireComponent(typeof(UpgradeTreePanel))]
public class UpgradePanelAudio : MonoBehaviour
{
    [Tooltip("Mixer group the sounds play through (UI).")]
    [SerializeField] private AudioMixerGroup output;

    [Header("Clips")]
    [SerializeField] private AudioClip panelOpenSound;
    [Tooltip("Optional. Leave empty for no sound when the panel closes.")]
    [SerializeField] private AudioClip panelCloseSound;
    [Tooltip("Buttons (Upgrade, Done) and selecting an upgrade pad.")]
    [SerializeField] private AudioClip buttonClickSound;
    [Tooltip("Played on top of the click when an upgrade is bought.")]
    [SerializeField] private AudioClip purchaseSound;
    [Tooltip("Optional. Upgrade pressed on a locked / owned tier or without enough RAM.")]
    [SerializeField] private AudioClip deniedSound;

    [Header("Volume")]
    [SerializeField, Range(0f, 1f)] private float openVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float clickVolume = 1f;
    [SerializeField, Range(0f, 1f)] private float purchaseVolume = 1f;

    private UpgradeTreePanel panel;
    private UpgradeManager manager;

    private void Awake()
    {
        panel = GetComponent<UpgradeTreePanel>();
        manager = panel.Manager;

        // Static buttons (Upgrade, Done). The pads are built later, so they use NodeSelected instead.
        foreach (var button in GetComponentsInChildren<Button>(true))
            if (button.GetComponent<UpgradeNodeView>() == null)
                button.onClick.AddListener(PlayClick);
    }

    private void OnEnable()
    {
        panel.NodeSelected += PlayClick;
        panel.PurchaseDenied += OnDenied;
        if (manager != null) manager.Purchased += OnPurchased;

        // Not when the scene loads with the panel active (it's hidden straight away).
        if (Time.timeSinceLevelLoad > 0f) Play(panelOpenSound, openVolume);
    }

    private void OnDisable()
    {
        panel.NodeSelected -= PlayClick;
        panel.PurchaseDenied -= OnDenied;
        if (manager != null) manager.Purchased -= OnPurchased;

        if (Time.timeSinceLevelLoad > 0f && gameObject.scene.isLoaded) Play(panelCloseSound, openVolume);
    }

    private void OnPurchased(UpgradeDefinition def, int tier) => Play(purchaseSound, purchaseVolume);

    private void OnDenied() => Play(deniedSound, clickVolume);

    public void PlayClick() => Play(buttonClickSound, clickVolume);

    private void Play(AudioClip clip, float volume)
    {
        if (clip == null) return;
        AudioSource src = SfxPlayer.Play(clip, Vector3.zero, output);
        if (src != null) src.volume = volume;
    }
}
