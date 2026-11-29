using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pause menu > Memories tab.
/// Slots are filled from a <see cref="MemoryDatabase"/> in order.
///   - Collected + selected (active): activeSprite   (Panel A_3), details shown on the right.
///   - Collected, not selected:       inactiveSprite (Panel E_1).
///   - Not collected:                 lockedSprite   (Panel B_1), shows "?" instead of the picture, can't be clicked.
/// </summary>
public class MemoriesPanelUI : MonoBehaviour
{
    [Serializable]
    public class Slot
    {
        public Button button;
        [Tooltip("Slot background whose sprite is swapped.")]
        public Image background;
        [Tooltip("Thumbnail of the memory's picture.")]
        public Image picture;
        [Tooltip("The '?' shown while not collected.")]
        public GameObject unknownMark;
    }

    [SerializeField] private MemoryDatabase database;
    [SerializeField] private Slot[] slots;

    [Header("Details")]
    [SerializeField] private TMP_Text headerText;
    [SerializeField] private TMP_Text descriptionText;
    [SerializeField] private Image detailPicture;
    [Tooltip("Optional: description scroll view, reset to the top when the selection changes.")]
    [SerializeField] private ScrollRect descriptionScroll;
    [SerializeField] private TMP_Text countText;
    [Tooltip("{0} = collected, {1} = total")]
    [SerializeField] private string countFormat = "{0}/{1}";
    [SerializeField] private string emptyHeader = "???";
    [SerializeField] private string emptyDescription = "";

    [Header("Slot sprites")]
    [SerializeField] private Sprite activeSprite;    // Panel A_3
    [SerializeField] private Sprite inactiveSprite;  // Panel E_1
    [SerializeField] private Sprite lockedSprite;    // Panel B_1

    /// <summary>Index of the active (selected) slot, -1 if none.</summary>
    public int ActiveIndex { get; private set; } = -1;
    public MemoryData ActiveMemory => database != null ? database.Get(ActiveIndex) : null;
    public bool IsActive(int index) => index == ActiveIndex;

    private void Awake()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            if (slots[i].button != null)
                slots[i].button.onClick.AddListener(() => Select(index));
        }
    }

    private void OnEnable()
    {
        MemoryCollection.Changed += Refresh;
        // Keep the previous selection if still valid, otherwise pick the first collected memory.
        if (!IsSelectable(ActiveIndex)) ActiveIndex = FirstSelectable();
        Refresh();
        ResetDescriptionScroll();
    }

    private void OnDisable() => MemoryCollection.Changed -= Refresh;

    public void Select(int index)
    {
        if (!IsSelectable(index)) return;
        bool changed = index != ActiveIndex;
        ActiveIndex = index;
        Refresh();
        if (changed) ResetDescriptionScroll();
    }

    public void Refresh()
    {
        if (!IsSelectable(ActiveIndex)) ActiveIndex = FirstSelectable();

        for (int i = 0; i < slots.Length; i++)
        {
            Slot s = slots[i];
            MemoryData m = database != null ? database.Get(i) : null;
            bool collected = MemoryCollection.IsCollected(m);

            if (s.background != null)
                s.background.sprite = !collected ? lockedSprite : (i == ActiveIndex ? activeSprite : inactiveSprite);

            if (s.picture != null)
            {
                s.picture.sprite = collected ? m.picture : null;
                s.picture.enabled = collected && m.picture != null;
            }

            if (s.unknownMark != null) s.unknownMark.SetActive(!collected);
            if (s.button != null) s.button.interactable = collected;
        }

        MemoryData active = ActiveMemory;
        if (headerText != null) headerText.text = active != null ? active.header : emptyHeader;
        if (descriptionText != null) descriptionText.text = active != null ? active.description : emptyDescription;
        if (detailPicture != null)
        {
            detailPicture.sprite = active != null ? active.picture : null;
            detailPicture.enabled = active != null && active.picture != null;
        }

        if (countText != null && database != null)
            countText.text = string.Format(countFormat, MemoryCollection.CountCollected(database), database.Count);
    }

    private void ResetDescriptionScroll()
    {
        if (descriptionScroll == null) return;
        Canvas.ForceUpdateCanvases();
        descriptionScroll.verticalNormalizedPosition = 1f;
    }

    private bool IsSelectable(int index) =>
        database != null && index >= 0 && index < slots.Length && MemoryCollection.IsCollected(database.Get(index));

    private int FirstSelectable()
    {
        for (int i = 0; i < slots.Length; i++) if (IsSelectable(i)) return i;
        return -1;
    }
}
